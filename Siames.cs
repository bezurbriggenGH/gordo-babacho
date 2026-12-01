using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public enum St { Sit, Walk, Chase, Climb, Air, Drag, Sleep, Pet, Eat }

// Comportamiento y fisica, independiente de la ventana.
public class Cat
{
    public const float HH = 60, HW = 98; // medio alto / medio largo
    public St State = St.Air;
    public float X, Y, VX, VY, Angle, Phase, Scale = 1, Time;
    public int Dir = 1;
    public float Timer = 1, Cooldown, LookX, LookY, HeartTimer, SayTimer;
    public string Say = "";
    public bool Calm;             // no perseguir el mouse
    public RectangleF B;
    public const string Name = "Gordo Babacho";
    public readonly Anim A = new Anim();
    bool wasOver;
    public bool Quiet;            // modo dormir: va a la esquina y no se mueve hasta que lo despierten
    public void SetQuiet(bool q)
    {
        Quiet = q; wantClimb = false; idleSleep = false;
        if (!q && OnFloor) { Set(St.Sit, 3); Cooldown = 3; Speak("Miau...", 1.2f); }
    }
    float climbTo, petAmount, chaseTime, climbGrip;
    bool climbForCursor, idleSleep;
    PointF last;
    readonly Random R;

    public Cat(RectangleF bounds, int seed)
    {
        B = bounds; R = new Random(seed);
        X = B.Left + B.Width / 2; Y = B.Top + 120;
    }

    float Rnd(float a, float b) { return a + (float)R.NextDouble() * (b - a); }
    static float Clamp(float v, float a, float b) { return v < a ? a : (v > b ? b : v); }
    public float FloorY { get { return B.Bottom - HH * Scale; } }
    float MinX { get { return B.Left + HW * Scale; } }
    float MaxX { get { return B.Right - HW * Scale; } }
    public bool OnFloor { get { return State != St.Air && State != St.Drag && State != St.Climb; } }

    public void Speak(string s, float t) { Say = s; SayTimer = t; }
    public void Set(St s, float t) { State = s; Timer = t; }

    public void Grab() { State = St.Drag; petAmount = 0; Speak("¡Miau!", 1); }
    public void Throw(float vx, float vy)
    {
        VX = Clamp(vx, -2200, 2200); VY = Clamp(vy, -2200, 2200);
        Set(St.Air, 0); Cooldown = 4;
    }
    public void Feed()
    {
        if (OnFloor) { Set(St.Eat, 5); Speak("¡Comida!", 1.5f); }
        else if (State == St.Climb) { Jump(-Dir * 150, 0); Speak("¿¿Comida??", 1.5f); }
    }
    void Jump(float vx, float vy) { VX = vx; VY = vy; if (vx != 0) Dir = vx > 0 ? 1 : -1; Set(St.Air, 0); }

    void Decide()
    {
        double r = R.NextDouble();
        if (r < .38) { Dir = R.Next(2) * 2 - 1; Set(St.Walk, Rnd(2, 7)); }
        else if (r < .58) { StartClimb(R.Next(2) * 2 - 1, Rnd(B.Top + HW * Scale, B.Top + B.Height * .75f), false); }
        else if (r < .68) Set(St.Sleep, Rnd(15, 40));
        else { Set(St.Sit, Rnd(3, 9)); if (R.NextDouble() < .25) Speak("Prrr...", 2); }
    }
    void StartClimb(int dir, float to, bool forCursor)
    {
        Dir = dir; climbTo = to; climbForCursor = forCursor; climbGrip = Rnd(6, 16);
        wantClimb = true; Set(St.Walk, 30);
    }
    bool wantClimb;

    public void Step(float dt, PointF cur, bool over, float idle)
    {
        Time += dt;
        if (Cooldown > 0) Cooldown -= dt;
        if (SayTimer > 0) SayTimer -= dt;
        if (HeartTimer > 0) HeartTimer -= dt;
        // al pasar el cursor dice su nombre
        if (over && (!wasOver || SayTimer <= 0)) Speak(Name, .6f);
        else if (over && Say == Name) SayTimer = .6f;
        wasOver = over;
        bool inside = B.Contains(cur);
        float moved = Math.Abs(cur.X - last.X) + Math.Abs(cur.Y - last.Y);
        last = cur;
        float dx = cur.X - X, dy = cur.Y - Y;
        float d = (float)Math.Sqrt(dx * dx + dy * dy) + .01f;
        LookX = dx / d; LookY = dy / d;

        // caricias
        if (Quiet) petAmount = 0;
        else if (over && moved > 0 && moved < 400) petAmount += moved;
        petAmount = Math.Max(0, petAmount - dt * 60);
        if (OnFloor && State != St.Eat && petAmount > 160)
        {
            if (State != St.Pet) Speak("Prrrrr", 2);
            Set(St.Pet, 1.6f); HeartTimer = 1.6f; petAmount = Math.Min(petAmount, 220);
            wantClimb = false;
        }

        // dormir por inactividad
        if (!Quiet && idle > 60 && OnFloor && State != St.Sleep && State != St.Eat)
        { Set(St.Sleep, 1e9f); idleSleep = true; wantClimb = false; }
        if (idleSleep && State == St.Sleep && idle < 2) { idleSleep = false; Set(St.Sit, 2); Speak("Miau...", 1.2f); }

        // perseguir el mouse
        if (Quiet)
        {
            wantClimb = false;
            if (State == St.Climb) Jump(-Dir * 90, 0);
            else if (OnFloor && State != St.Eat && State != St.Sleep)
            {
                int side = X > B.Left + B.Width / 2 ? 1 : -1;
                if (side > 0 ? X >= MaxX - 8 : X <= MinX + 8) { Dir = -side; HeartTimer = 0; Set(St.Sleep, 1e9f); }
                else { Dir = side; Set(St.Walk, 30); }
            }
            else if (State == St.Sleep) Timer = 1e9f;
        }
        bool canChase = !Quiet && (State == St.Sit || State == St.Walk || (State == St.Sleep && !idleSleep)) && !Calm;
        if (canChase && !wantClimb && inside && !over && Cooldown <= 0 && moved > 3)
        {
            if (cur.Y < Y - 750 * Scale && (cur.X < B.Left + 260 || cur.X > B.Right - 260))
            { StartClimb(cur.X > X ? 1 : -1, Math.Max(cur.Y, B.Top + HW * Scale), true); Speak("!", .8f); }
            else { Set(St.Chase, 0); chaseTime = Rnd(5, 9); Speak("!", .8f); }
        }

        float target = 0;
        switch (State)
        {
            case St.Sit:
            case St.Pet:
            case St.Sleep:
                Timer -= dt; if (Timer <= 0) { if (State == St.Sit) Decide(); else Set(St.Sit, Rnd(2, 4)); }
                break;
            case St.Eat:
                Timer -= dt; if (Timer <= 0) { Set(St.Pet, 2.5f); HeartTimer = 2.5f; Cooldown = 8; Speak("Burp.", 1.5f); }
                break;
            case St.Walk:
                Phase += dt * 7;
                X += Dir * 85 * Scale * dt;
                Timer -= dt;
                if ((Dir > 0 && X >= MaxX) || (Dir < 0 && X <= MinX))
                {
                    if (wantClimb) { wantClimb = false; Set(St.Climb, 0); }
                    else Dir = -Dir;
                }
                else if (Timer <= 0) { wantClimb = false; Set(St.Sit, Rnd(2, 6)); }
                break;
            case St.Chase:
                Phase += dt * 16; chaseTime -= dt;
                if (!inside || chaseTime <= 0) { Cooldown = Rnd(6, 14); Set(St.Sit, 3); if (inside) Speak("Uf...", 1.5f); break; }
                if (Math.Abs(dx) > 25) { Dir = dx > 0 ? 1 : -1; X += Dir * 330 * Scale * dt; }
                if (Math.Abs(dx) < 130 * Scale)
                {
                    if (dy < -80 * Scale)
                    {
                        // salto: un gordo solo llega hasta cierta altura
                        float h = Math.Min(-dy, 750 * Scale);
                        float v = (float)Math.Sqrt(2 * 1900 * h);
                        Cooldown = Rnd(3, 7); Jump(dx / (v / 1900), -v);
                    }
                    else { Cooldown = Rnd(4, 9); Set(St.Sit, 3); Speak("¡Te atrapé!", 1.5f); }
                }
                break;
            case St.Climb:
                target = -90 * Dir;
                float wx = Dir > 0 ? B.Right - HH * Scale : B.Left + HH * Scale;
                X += (wx - X) * Math.Min(1, dt * 8);
                Phase += dt * 6; climbGrip -= dt;
                if (Y > climbTo) Y -= 110 * Scale * dt;
                if (climbGrip <= 0) { Speak("¡Aaah!", 1); Jump(-Dir * 90, 0); Cooldown = 4; }
                else if (Y <= climbTo)
                {
                    float jx = climbForCursor && inside ? Clamp(dx * 1.6f, -700, 700) : -Dir * Rnd(200, 520);
                    Cooldown = 4; Jump(jx, -320);
                }
                break;
            case St.Air:
                VY += 1900 * dt; X += VX * dt; Y += VY * dt; Phase += dt * 20;
                float l = B.Left + HH * Scale, r = B.Right - HH * Scale, t = B.Top + HH * Scale;
                if (X < l) { X = l; VX = Math.Abs(VX) * .55f; }
                if (X > r) { X = r; VX = -Math.Abs(VX) * .55f; }
                if (Y < t) { Y = t; VY = Math.Abs(VY) * .4f; }
                if (Y >= FloorY)
                {
                    Y = FloorY;
                    if (VY > 550) { VY = -VY * .32f; VX *= .7f; }
                    else { VY = 0; VX = 0; Set(St.Sit, Rnd(1.5f, 4)); }
                }
                break;
            case St.Drag:
                target = Clamp(VX / 40, -30, 30);
                break;
        }
        Angle += (target - Angle) * Math.Min(1, dt * 9);
        Y = Clamp(Y, B.Top + HH * Scale, FloorY);
        if (OnFloor)
        {
            Y = FloorY;
            float cx = Clamp(X, MinX, MaxX);
            X += (cx - X) * Math.Min(1, dt * 10);
        }
        X = Clamp(X, B.Left + HH * Scale, B.Right - HH * Scale);
        A.Update(this, dt);
    }
}

public class PetForm : Form
{
    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct SZ { public int W, H; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BF { public byte Op, Flags, Alpha, Fmt; }
    [StructLayout(LayoutKind.Sequential)] struct LII { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT p, ref SZ s, IntPtr src, ref PT sp, int key, ref BF b, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LII l);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);

    readonly Cat cat;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    Bitmap bmp;
    bool down, dragging, over;
    Point downAt; PointF grabOff; float lastT; int frame;

    public static Rectangle PickScreen()
    {
        Screen best = Screen.PrimaryScreen; int score = -1;
        foreach (var s in Screen.AllScreens)
        {
            int v = (s.Bounds.Height > s.Bounds.Width ? 2 : 0) + (s.Primary ? 0 : 1);
            if (v > score) { score = v; best = s; }
        }
        return best.WorkingArea;
    }

    public PetForm()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; Text = "Siames";
        cat = new Cat(PickScreen(), Environment.TickCount);
        Resize2(1);
        BuildMenu();
        tray.Icon = MakeIcon(); tray.Text = Cat.Name; tray.ContextMenuStrip = menu; tray.Visible = true;
        FormClosed += delegate { tray.Visible = false; tray.Dispose(); };
        timer.Interval = 30; timer.Tick += Tick; timer.Start();
    }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x80 | 0x8 | 0x8000000; return p; }
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    void Resize2(float s)
    {
        cat.Scale = s;
        if (bmp != null) bmp.Dispose();
        int n = (int)(300 * s); bmp = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
    }
    static Icon MakeIcon()
    {
        using (var b = new Bitmap(32, 32))
        {
            using (var g = Graphics.FromImage(b))
            {
                var c = new Cat(new RectangleF(0, 0, 500, 500), 1); c.Scale = .2f; for (int i = 0; i < 40; i++) { c.State = St.Sit; c.A.Update(c, .03f); }
                Art.Draw(g, c, 16, 17);
            }
            return Icon.FromHandle(b.GetHicon());
        }
    }
    // La ventana nunca toma el foco, asi que el menu no se entera de los clics afuera: se vigila aca.
    readonly System.Windows.Forms.Timer menuWatch = new System.Windows.Forms.Timer();
    readonly System.Diagnostics.Stopwatch menuAway = new System.Diagnostics.Stopwatch();
    bool menuArmed, fakePress;

    static bool Pressed(int k) { return GetAsyncKeyState(k) != 0; }
    static bool InMenu(ToolStripDropDown d, Point p)
    {
        if (d.Bounds.Contains(p)) return true;
        foreach (ToolStripItem i in d.Items)
        {
            var m = i as ToolStripMenuItem;
            if (m != null && m.HasDropDownItems && m.DropDown.Visible && InMenu(m.DropDown, p)) return true;
        }
        return false;
    }
    void WatchMenu()
    {
        if (!menu.Visible) { menuWatch.Stop(); return; }
        bool press = Pressed(1) | Pressed(2) | Pressed(4), esc = Pressed(27);
        if (!menuArmed) { menuArmed = !press && !esc; return; } // ignora el clic que lo abrio
        press |= fakePress;
        if (InMenu(menu, Cursor.Position)) { menuAway.Reset(); if (esc) menu.Close(); return; }
        if (!menuAway.IsRunning) menuAway.Restart();
        if (press || esc || menuAway.ElapsedMilliseconds > 3000) menu.Close();
    }
    // prueba con el menu real, abierto lejos del cursor: cierre por tiempo y por clic afuera
    public void MenuTest(string f)
    {
        timer.Stop(); string o = "";
        var b = cat.B; Point p = new Point((int)b.Left + 400, (int)b.Top + (Cursor.Position.Y > b.Top + 900 ? 200 : 1300));
        foreach (bool click in new[] { false, true, false })
        {
            fakePress = false; menu.Show(p);
            bool opened = menu.Visible;
            var w = System.Diagnostics.Stopwatch.StartNew(); bool at1 = false; long closed = -1;
            while (w.ElapsedMilliseconds < 7000)
            {
                Application.DoEvents(); Thread.Sleep(5);
                if (w.ElapsedMilliseconds < 1000) at1 = menu.Visible;
                else if (click) fakePress = true;
                if (!menu.Visible) { closed = w.ElapsedMilliseconds; break; }
            }
            o += (click ? "clic" : "tiempo") + " abierto=" + opened + " sigueAl1s=" + at1 + " cerroMs=" + closed + "\r\n";
            if (menu.Visible) menu.Close();
        }
        System.IO.File.WriteAllText(f, o);
        Close();
    }

    void BuildMenu()
    {
        menu.Items.Add("Darle de comer", null, delegate { cat.Feed(); });
        var calm = new ToolStripMenuItem("No perseguir el mouse"); calm.CheckOnClick = true;
        calm.CheckedChanged += delegate { cat.Calm = calm.Checked; };
        menu.Items.Add(calm);
        var sleep = new ToolStripMenuItem("Dormir"); sleep.CheckOnClick = true;
        sleep.CheckedChanged += delegate { cat.SetQuiet(sleep.Checked); };
        menu.Items.Insert(0, sleep);
        tray.DoubleClick += delegate { sleep.Checked = !sleep.Checked; };
        var size = new ToolStripMenuItem("Tamaño");
        size.DropDownItems.Add("Chico", null, delegate { Resize2(.7f); });
        size.DropDownItems.Add("Normal", null, delegate { Resize2(1); });
        size.DropDownItems.Add("Obeso", null, delegate { Resize2(1.5f); });
        menu.Items.Add(size);
        var hide = new ToolStripMenuItem("Esconder"); hide.CheckOnClick = true;
        hide.CheckedChanged += delegate { Visible = !hide.Checked; };
        menu.Items.Add(hide);
        menu.Items.Add(new ToolStripSeparator());
        menuWatch.Interval = 30; menuWatch.Tick += delegate { WatchMenu(); };
        menu.Opened += delegate
        {
            menuArmed = false; menuAway.Reset();
            Pressed(1); Pressed(2); Pressed(4); Pressed(27);
            menuWatch.Start();
        };
        menu.Closed += delegate { menuWatch.Stop(); };
        menu.Items.Add("Salir", null, delegate { Close(); });
    }

    void Tick(object o, EventArgs e)
    {
        float now = (float)sw.Elapsed.TotalSeconds, dt = Math.Min(.1f, now - lastT); lastT = now;
        if (!Visible) return;
        if (frame++ % 60 == 0)
        {
            cat.B = PickScreen();
            if (!menu.Visible) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }
        Point m = Cursor.Position;
        // zona de caricias: el cursor cerca del cuerpo
        float ox = (m.X - cat.X) / cat.Scale, oy = (m.Y - cat.Y) / cat.Scale;
        over = ox * ox / (90 * 90) + oy * oy / (65 * 65) < 1;
        if (dragging)
        {
            float nx = m.X - grabOff.X, ny = m.Y - grabOff.Y;
            if (dt > 0) { cat.VX = cat.VX * .6f + (nx - cat.X) / dt * .4f; cat.VY = cat.VY * .6f + (ny - cat.Y) / dt * .4f; }
            cat.X = nx; cat.Y = ny;
        }
        var li = new LII(); li.Size = 8; GetLastInputInfo(ref li);
        float idle = unchecked((uint)Environment.TickCount - li.Time) / 1000f;
        cat.Step(dt, m, over && !down, idle);
        // aprox. 30 fps en movimiento, 20 quieto, 10 durmiendo
        timer.Interval = cat.State == St.Sleep ? 93 : (cat.State == St.Sit || cat.State == St.Pet || cat.State == St.Eat) ? 46 : 30;
        Render();
    }

    void Render()
    {
        int n = bmp.Width, left = (int)cat.X - n / 2, top = (int)cat.Y - n / 2;
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            // nunca dibujar sobre el otro monitor
            var r = Rectangle.Round(cat.B); r.Offset(-left, -top); g.SetClip(r);
            Art.Draw(g, cat, n / 2f, n / 2f);
        }
        IntPtr scr = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(scr), hb = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, hb);
        var p = new PT { X = left, Y = top }; var s = new SZ { W = n, H = n }; var z = new PT();
        var bf = new BF { Alpha = 255, Fmt = 1 };
        UpdateLayeredWindow(Handle, scr, ref p, ref s, dc, ref z, 0, ref bf, 2);
        SelectObject(dc, old); DeleteObject(hb); DeleteDC(dc); ReleaseDC(IntPtr.Zero, scr);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) menu.Show(Cursor.Position);
        else if (e.Button == MouseButtons.Left)
        {
            down = true; downAt = Cursor.Position; Capture = true;
            grabOff = new PointF(downAt.X - cat.X, downAt.Y - cat.Y);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        Point m = Cursor.Position;
        if (down && !dragging && Math.Abs(m.X - downAt.X) + Math.Abs(m.Y - downAt.Y) > 6) { dragging = true; cat.VX = cat.VY = 0; cat.Grab(); }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Release();
    }
    protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) Release(); base.OnMouseCaptureChanged(e); }
    void Release()
    {
        if (!down) return;
        down = false;
        if (dragging) { dragging = false; cat.Throw(cat.VX, cat.VY); }
        else cat.Speak("Miau", 1.2f);
    }
}

static class Program
{
    [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int v);
    [STAThread]
    static int Main(string[] a)
    {
        try { SetProcessDpiAwareness(2); } catch { }
        if (a.Length == 2 && a[0] == "--sheet") { Sheet(a[1]); return 0; }
        if (a.Length == 2 && a[0] == "--test") { System.IO.File.WriteAllText(a[1], Test()); return 0; }
        if (a.Length == 2 && a[0] == "--big") { Big(a[1]); return 0; }
        if (a.Length == 2 && a[0] == "--menutest")
        {
            var pf = new PetForm(); pf.Shown += delegate { pf.MenuTest(a[1]); };
            Application.Run(pf); return 0;
        }
        bool first;
        using (var mx = new Mutex(true, "SiamesGordoPet", out first))
        {
            if (!first) return 0;
            Application.EnableVisualStyles();
            Application.Run(new PetForm());
        }
        return 0;
    }
    static void Big(string f)
    {
        using (var b = new Bitmap(1500, 1060))
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(Color.FromArgb(120, 150, 160)); int i = 0;
            foreach (St s in new[] { St.Sit, St.Walk, St.Pet, St.Chase, St.Drag, St.Sleep })
            {
                var c = new Cat(new RectangleF(-5000, -5000, 10000, 10000), 1);
                c.X = 0; c.State = s; c.Phase = 1; c.LookX = .4f; c.Scale = 2.2f; c.Y = c.FloorY;
                for (int k = 0; k < 45; k++) c.A.Update(c, .02f);
                Art.Draw(g, c, 250 + (i % 3) * 490, 330 + (i / 3) * 520); i++;
            }
            b.Save(f);
        }
    }
    static void Sheet(string f)
    {
        using (var b = new Bitmap(1000, 600))
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(Color.FromArgb(70, 110, 120));
            int i = 0;
            foreach (St s in Enum.GetValues(typeof(St)))
            {
                var c = new Cat(new RectangleF(-5000, -5000, 10000, 10000), 1);
                c.X = c.Y = 0; c.State = s; c.Time = 2; c.Phase = 1; c.LookX = .7f; c.Scale = .95f; c.Y = s == St.Air ? -900 : c.FloorY;
                for (int k = 0; k < 45; k++) c.A.Update(c, .02f);
                if (s == St.Climb) c.Angle = -90;
                if (s == St.Pet) c.HeartTimer = 1;
                if (s == St.Sit) c.Speak(Cat.Name, 1);
                Art.Draw(g, c, 100 + (i % 5) * 200, 160 + (i / 5) * 290); i++;
            }
            b.Save(f);
        }
    }
    // simulacion: 2 horas de vida por semilla con mouse aleatorio
    static string Test()
    {
        var seen = new SortedDictionary<string, int>(); int outside = 0, stuckAir = 0; float air = 0;
        for (int seed = 0; seed < 10; seed++)
        {
            var c = new Cat(new RectangleF(1920, -450, 1080, 1920), seed); var r = new Random(seed); air = 0;
            PointF m = new PointF(500, 500); float idle = 0;
            for (int i = 0; i < 240000; i++)
            {
                int ph = (i / 2000) % 4; bool over = false;
                if (ph == 1) { m = new PointF(1920 + r.Next(1080), -450 + r.Next(1920)); }
                if (ph == 2) { m = new PointF(c.X + r.Next(-20, 20), c.Y + r.Next(-20, 20)); over = true; }
                if (ph == 0) m = new PointF(500, 500);
                idle = ph == 3 ? idle + .03f : 0;
                if (i % 5003 == 0) c.Feed();
                if (i % 7001 == 0) c.Grab();
                if (i % 7001 == 30) c.Throw(r.Next(-5000, 5000), r.Next(-5000, 5000));
                c.Step(.03f, m, over, ph == 3 ? idle : 0);
                string k = c.State.ToString(); int n; seen.TryGetValue(k, out n); seen[k] = n + 1;
                if (float.IsNaN(c.X) || float.IsNaN(c.Y) || !c.B.Contains(c.X, c.Y)) outside++;
                air = c.State == St.Air ? air + .03f : 0; if (air > 15) stuckAir++;
            }
        }
        // modo dormir: desde momentos al azar, debe dormirse en 60 s y no moverse en 10 min
        int quietBad = 0, wakeBad = 0; float slow = 0;
        for (int seed = 0; seed < 300; seed++)
        {
            var c = new Cat(new RectangleF(1920, -450, 1080, 1920), seed); var r = new Random(seed);
            int n = r.Next(200, 6000);
            for (int i = 0; i < n; i++) c.Step(.03f, new PointF(1920 + r.Next(1080), -450 + r.Next(1920)), false, 0);
            c.SetQuiet(true); int w = 0;
            while (c.State != St.Sleep && w < 2000) { c.Step(.03f, new PointF(2400, 500), false, 0); w++; }
            slow = Math.Max(slow, w * .03f);
            for (int i = 0; i < 100; i++) c.Step(.03f, new PointF(2400, 500), false, 0);
            float x = c.X;
            for (int i = 0; i < 20000; i++)
            {
                c.Step(.03f, new PointF(c.X + r.Next(-500, 500), c.Y + r.Next(-500, 10)), i % 3 == 0, i % 8000 > 4000 ? 90 : 0);
                if (c.State != St.Sleep || Math.Abs(c.X - x) > 1) { quietBad++; break; }
            }
            c.SetQuiet(false); if (c.State != St.Sit) wakeBad++;
        }
        string o = "quietBad=" + quietBad + " wakeBad=" + wakeBad + " maxSec=" + slow + "\r\noutside=" + outside + " stuckAir=" + stuckAir + "\r\n";
        foreach (var k in seen) o += k.Key + "=" + k.Value + "\r\n";
        return o;
    }
}
