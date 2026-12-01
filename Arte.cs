using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Pose animada: todo se interpola, asi una postura se transforma en la siguiente.
public class Anim
{
    static readonly float[] Stand = { 44,-28, 14,-40, -24,-42, -58,-28, -76,4, -66,34, -34,49, 4,53, 40,44, 62,24, 66,-2, 58,-20 };
    static readonly float[] Loaf = { 44,-10, 14,-24, -24,-28, -60,-16, -82,14, -80,44, -44,58, 4,60, 44,59, 68,50, 72,22, 60,0 };
    static readonly float[] SitC = { 38,-48, 6,-46, -26,-32, -58,-6, -78,28, -70,53, -36,60, 4,61, 40,60, 66,46, 68,14, 54,-20 };
    static readonly float[] Hang = { 28,-30, 6,-34, -16,-28, -36,-8, -50,18, -50,44, -30,62, 2,68, 34,60, 52,38, 48,10, 40,-14 };

    public float[] C = (float[])Stand.Clone();
    public float[] Feet = new float[8];            // x,y: lejos-atras, lejos-adelante, cerca-atras, cerca-adelante
    public float HX = 50, HY = -18, Tilt, Open = .8f, Mouth, Happy, Face = 1, Squash, Belly, LX, LY, Wink;
    public float TX = -66, TY = 4, TA = 200, TCurl = 8, TWave = 5, LegA = 1, Haunch = 1, EarL, EarR, Lick;
    float sqV, belV, lastVY, gTimer = 3, g, blink = 2, earT = 2;
    int gesture;
    St prev = St.Air;
    readonly Random R = new Random();

    static float L(float a, float b, float k) { return a + (b - a) * k; }

    public void Update(Cat c, float dt)
    {
        St s = c.State;
        bool climb = s == St.Climb, move = s == St.Walk || s == St.Chase || climb;
        float k = 1 - (float)Math.Exp(-dt * 11), kf = 1 - (float)Math.Exp(-dt * 24);
        float t = c.Time, ph = c.Phase;

        // gestos mientras esta sentado: lamerse la pata, bostezar
        if (s != St.Sit) { gesture = 0; gTimer = 1.5f + (float)R.NextDouble() * 2; }
        else if (gesture == 0) { gTimer -= dt; if (gTimer <= 0) { gesture = R.Next(3) + 1; g = 0; } }
        else { g += dt; if (g > (gesture == 2 ? 1.6f : 2.6f)) { gesture = 0; gTimer = 2 + (float)R.NextDouble() * 4; } }
        float yawn = gesture == 2 ? (float)Math.Sin(Math.Min(1, g / 1.6f) * Math.PI) : 0;
        Wink = L(Wink, gesture == 3 ? .75f : 0, k);
        Lick = L(Lick, gesture == 1 ? 1 : 0, k);

        // silueta
        float[] goal = s == St.Sit ? SitC : s == St.Drag ? Hang : (s == St.Sleep || s == St.Pet) ? Loaf : Stand;
        for (int i = 0; i < C.Length; i++) C[i] = L(C[i], goal[i], k);

        // resortes: aplastamiento y panza
        if (prev == St.Air && (s == St.Sit || (s == St.Air && lastVY > 0 && c.VY < 0))) sqV += Math.Min(9, 2 + lastVY / 170);
        sqV += (-Squash * 190 - sqV * 11) * dt; Squash += sqV * dt;
        Squash = Math.Max(-.2f, Math.Min(.3f, Squash));
        float push = move ? (float)Math.Sin(ph * 2) * (s == St.Chase ? 420 : 170) : s == St.Air ? -c.VY * .25f : 0;
        belV += (push - Belly * 150 - belV * 7) * dt; Belly += belV * dt;
        Belly = Math.Max(-9, Math.Min(7, Belly));
        lastVY = s == St.Air ? c.VY : 0;

        // patas
        float stride = s == St.Chase ? 23 : 13, lift = s == St.Chase ? 13 : 8;
        float[] bx = { -30, 44, -50, 26 }, off = { .5f, 0, 0, .5f };
        if (s == St.Chase) off = new[] { .1f, .6f, 0, .5f };
        for (int i = 0; i < 4; i++)
        {
            float x = bx[i], y = 60;
            if (move)
            {
                float a = (float)(ph + off[i] * Math.PI * 2);
                x += (float)Math.Cos(a) * stride; y -= Math.Max(0, (float)Math.Sin(a)) * lift;
            }
            else if (s == St.Air) { x += (i % 2 == 0 ? -10 : 13) + (float)Math.Sin(ph + i) * 3; y = 56; }
            else if (s == St.Drag) { x = new float[] { -22, 34, -32, 20 }[i] + (float)Math.Sin(t * 5 + i) * 3; y = i % 2 == 0 ? 84 : 62; }
            else if (s == St.Sit)
            {
                x = new float[] { -16, 50, -34, 26 }[i];
                if (i == 3 && Lick > .05f) { x = L(26, 60, Lick); y = L(60, 12 + (float)Math.Sin(t * 13) * 3, Lick); }
            }
            else if (s == St.Sleep || s == St.Pet) { x = new float[] { -30, 50, -44, 32 }[i]; if (s == St.Pet && i == 3) x += (float)Math.Sin(t * 6) * 4; }
            float kk = move ? kf : k;
            Feet[i * 2] = L(Feet[i * 2], x, kk); Feet[i * 2 + 1] = L(Feet[i * 2 + 1], y, kk);
        }
        LegA = L(LegA, s == St.Sleep || s == St.Pet ? 0 : 1, k);
        Haunch = L(Haunch, s == St.Sit ? 1.3f : s == St.Drag ? .6f : 1, k);

        // cabeza
        float hx = 54, hy = -20, tilt = 0;
        if (s == St.Sit) { hx = 30; hy = -50; tilt = (float)Math.Sin(t * .6f) * 4; }
        if (s == St.Sit && Lick > .05f) { hx += 7 * Lick; hy += (6 + (float)Math.Sin(t * 13) * 4) * Lick; tilt += 12 * Lick; }
        if (yawn > 0) { hy -= 5 * yawn; tilt -= 12 * yawn; }
        if (s == St.Sleep) { hx = 52; hy = 20 + (float)Math.Sin(t * 1.5f) * 1.6f; tilt = 7; }
        if (s == St.Pet) { hx = 50; hy = 2; tilt = (float)Math.Sin(t * 3) * 9; }
        if (s == St.Eat) { hx = 60; hy = 14 + (float)Math.Sin(t * 10) * 4; tilt = 10; }
        if (s == St.Drag) { hx = 12; hy = -44; tilt = (float)Math.Sin(t * 4) * 4; }
        if (s == St.Walk) { hy += (float)Math.Sin(ph * 2) * 1.8f; tilt = (float)Math.Sin(ph) * 2.5f; }
        if (s == St.Chase) { hx = 60; hy = -8 + (float)Math.Sin(ph * 2) * 3; tilt = 3; }
        if (climb) tilt = 48;
        HX = L(HX, hx, k); HY = L(HY, hy, k); Tilt = L(Tilt, tilt, k);

        // ojos, boca, orejas
        float open = s == St.Sleep ? 0 : s == St.Sit ? .52f : s == St.Drag || s == St.Air ? 1.2f : s == St.Chase ? 1.02f : s == St.Walk ? .62f : .75f;
        if (Lick > .5f) open = .12f;
        if (yawn > .3f) open = 0;
        blink -= dt; if (blink < .13f) open = Math.Min(open, .04f); if (blink <= 0) blink = 2 + (float)R.NextDouble() * 4;
        Open = L(Open, open, kf);
        Happy = L(Happy, s == St.Pet ? 1 : 0, kf);
        float m = s == St.Drag ? .7f : s == St.Air ? .5f : s == St.Eat ? .3f + .3f * (float)Math.Sin(t * 14) : yawn * 1.5f;
        Mouth = L(Mouth, m, kf);
        LX = L(LX, climb ? .6f : c.LookX * c.Dir, k); LY = L(LY, climb ? 0 : c.LookY, k);
        earT -= dt; if (earT < -.35f) earT = 1.5f + (float)R.NextDouble() * 5;
        float flick = earT < 0 ? (float)Math.Sin(-earT * 36) * 11 : 0;
        float back = s == St.Air || s == St.Drag ? 24 : s == St.Chase ? -4 : s == St.Pet ? 10 : 0;
        EarL = L(EarL, back, kf); EarR = L(EarR, back + flick, kf);

        // cola: base, direccion y enrosque
        float tx = -68, ty = 2, ta = 218, tc = 4.5f, tw = 4;
        if (s == St.Sit) { tx = -58; ty = 50; ta = 178; tc = 6.5f; tw = 5; }
        if (s == St.Sleep || s == St.Pet) { tx = -72; ty = 48; ta = 182; tc = 11; tw = s == St.Pet ? 3 : .8f; }
        if (s == St.Drag) { tx = -44; ty = 46; ta = 128; tc = 4; tw = 8; }
        if (s == St.Chase) { ta = 198; tc = 3; tw = 6; }
        if (s == St.Air) { ta = 235; tc = 2; tw = 9; }
        TX = L(TX, tx, k); TY = L(TY, ty, k); TA = L(TA, ta, k); TCurl = L(TCurl, tc, k); TWave = L(TWave, tw, k);

        // giro suave
        Face = L(Face, c.Dir, 1 - (float)Math.Exp(-dt * 13));
        prev = s;
    }
}

public static class Art
{
    static Color H(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
    static readonly Color Light = H(0xEBD6B4), Cream = H(0xBD9870), Fawn = H(0x7A583F), Out = H(0x38261E),
        Seal = H(0x3C2A24), SealL = H(0x5A4034), SealD = H(0x221714), Pink = H(0xD98A90), EarIn = H(0x80625A);

    static Color Mix(Color a, Color b, float k)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
    }
    static Pen P(Color c, float w)
    {
        var p = new Pen(c, w); p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; return p;
    }
    static void Fill(Graphics g, Color c, float x, float y, float rx, float ry)
    {
        using (var b = new SolidBrush(c)) g.FillEllipse(b, x - rx, y - ry, rx * 2, ry * 2);
    }
    static void Line(Graphics g, Color c, float w, params float[] a)
    {
        using (var p = P(c, w)) g.DrawCurve(p, Pts(a), .6f);
    }
    static PointF[] Pts(float[] a)
    {
        var r = new PointF[a.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = new PointF(a[i * 2], a[i * 2 + 1]);
        return r;
    }
    // mancha difusa, del color al transparente
    static void Glow(Graphics g, Color c, float x, float y, float rx, float ry, float core)
    {
        using (var p = new GraphicsPath())
        {
            p.AddEllipse(x - rx, y - ry, rx * 2, ry * 2);
            using (var b = new PathGradientBrush(p))
            {
                b.CenterColor = c; b.SurroundColors = new[] { Color.FromArgb(0, c) };
                b.FocusScales = new PointF(core, core);
                g.FillPath(b, p);
            }
        }
    }

    public static void Draw(Graphics g, Cat c, float cx, float cy)
    {
        var a = c.A;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        g.ResetTransform();
        g.TranslateTransform(cx, cy); g.ScaleTransform(c.Scale, c.Scale);
        var up = g.Save();
        if (c.State != St.Climb && c.State != St.Drag)
        {
            float gap = (c.FloorY - c.Y) / c.Scale;
            if (gap < 80) Glow(g, Color.FromArgb((int)(95 * (1 - gap / 80)), 20, 10, 10), -4 * a.Face, 59 + gap, 94 - gap * .4f, 9, .3f);
        }
        g.RotateTransform(c.Angle);
        float f = a.Face; if (Math.Abs(f) < .2f) f = f < 0 ? -.2f : .2f;
        float q = a.Squash + (c.State == St.Air ? -Math.Min(.1f, Math.Abs(c.VY) / 9000) : 0);
        g.TranslateTransform(0, 60); g.ScaleTransform(f * (1 + q * .6f), 1 - q); g.TranslateTransform(0, -60);
        Body(g, c, a);
        g.Restore(up);
        Extras(g, c);
        g.ResetTransform();
    }

    static void Tail(Graphics g, Cat c, Anim a)
    {
        const int N = 20; var xs = new float[N]; var ys = new float[N]; var rs = new float[N];
        float x = a.TX, y = a.TY, ang = a.TA;
        float sp = c.State == St.Pet ? 5 : c.State == St.Chase ? 9 : 2.3f;
        for (int i = 0; i < N; i++)
        {
            xs[i] = x; ys[i] = y; rs[i] = 10.5f - i * .24f;
            double r = ang * Math.PI / 180;
            x += (float)Math.Cos(r) * 4.1f; y += (float)Math.Sin(r) * 4.1f;
            ang += a.TCurl + (float)Math.Sin(c.Time * sp - i * .32f) * a.TWave;
            float lim = c.State == St.Drag ? 92 : 51; if (y > lim) y = lim;
        }
        for (int i = 0; i < N; i++) Fill(g, Out, xs[i], ys[i], rs[i] + 1.7f, rs[i] + 1.7f);
        for (int i = 0; i < N; i++) Fill(g, Mix(SealL, SealD, i / (float)N), xs[i], ys[i], rs[i], rs[i]);

    }

    static void Leg(Graphics g, float hx, float hy, float fx, float fy, bool hind, bool far, float upper)
    {
        Color top = far ? Mix(Fawn, SealL, .45f) : Mix(Cream, Fawn, .3f), bot = far ? SealD : Seal;
        float mx = (hx + fx) / 2 + (hind ? -4 : 3), my = (hy + fy) / 2;
        if (upper > .3f)
        {
            var pts = new[] { new PointF(hx, hy), new PointF(mx, my), new PointF(fx, fy - 11) };
            using (var p = P(Out, 25)) g.DrawCurve(p, pts, .5f);
            float dy = Math.Abs(fy - hy) < 14 ? 14 : fy - hy;
            using (var b = new LinearGradientBrush(new PointF(hx, hy - 12), new PointF(hx, hy + dy), top, bot))
            {
                b.WrapMode = WrapMode.TileFlipXY;
                var cb = new ColorBlend(3); cb.Colors = new[] { top, far ? bot : Mix(Fawn, SealL, .35f), bot }; cb.Positions = new[] { 0, .6f, 1 };
                b.InterpolationColors = cb;
                using (var p = new Pen(b, 21.5f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawCurve(p, pts, .5f); }
            }
        }
        // zarpa con deditos
        Fill(g, Out, fx + 4, fy - 8, 16, 9.6f); Fill(g, bot, fx + 4, fy - 8, 14.4f, 8);
        if (!far)
        {
            Fill(g, Color.FromArgb(40, Light), fx + 4, fy - 11, 10, 3.6f);
            Line(g, SealD, 1.6f, fx + 8, fy - 7, fx + 9, fy - 2);
            Line(g, SealD, 1.6f, fx + 13, fy - 8, fx + 14, fy - 3);
        }
    }

    static void Body(Graphics g, Cat c, Anim a)
    {
        var pt = Pts(a.C);
        float br = (float)Math.Sin(c.Time * (c.State == St.Sleep ? 1.5f : 2.4f)) * (c.State == St.Sleep ? 2.6f : 1.1f);
        for (int i = 1; i <= 4; i++) pt[i].Y -= br * .7f;
        bool rest = c.State == St.Sit || c.State == St.Sleep || c.State == St.Pet;
        if (!rest) for (int i = 6; i <= 8; i++) pt[i].Y += a.Belly * (i == 7 ? 1 : .6f);
        else pt[9].X += br * .8f;

        Tail(g, c, a);
        float[] F = a.Feet;
        bool sit = c.State == St.Sit;
        float shY = sit ? 6 : 24;
        Leg(g, -28, 30, F[0], F[1], true, true, a.LegA);
        if (!sit) Leg(g, 44, shY, F[2], F[3], false, true, a.LegA);

        using (var body = new GraphicsPath())
        {
            body.AddClosedCurve(pt, .62f);
            var bb = body.GetBounds();
            using (var b = new LinearGradientBrush(new RectangleF(bb.X, bb.Y - 2, bb.Width, bb.Height + 4), Cream, Light, 90f)) g.FillPath(b, body);
            var k = g.Save(); g.SetClip(body, CombineMode.Intersect);
            Glow(g, Color.FromArgb(225, Fawn), bb.X + 24, bb.Y + bb.Height * .42f, 66, 60, .1f);  // lomo tostado
            Glow(g, Color.FromArgb(235, Mix(Fawn, SealL, .55f)), bb.X + bb.Width * .34f, bb.Y - 2, 84, 46, .15f);
            Glow(g, Color.FromArgb(120, SealL), bb.X + bb.Width * .42f, bb.Y + bb.Height * .42f, 34, 30, .1f);
            Glow(g, Color.FromArgb(120, Fawn), bb.X + bb.Width * .5f, bb.Bottom + 7, 92, 24, .25f); // sombra inferior
            Glow(g, Color.FromArgb(150, Light), bb.X + bb.Width * .62f, bb.Y + bb.Height * .7f, 40, 26, .1f);
            Glow(g, Color.FromArgb(240, H(0xF6E8CF)), a.HX - 1, a.HY + 44, 34, 30, .2f); // panza
            Glow(g, Color.FromArgb(120, SealL), a.HX, a.HY + 30, 40, 14, .2f);  // sombra de la cabeza
            // mechones de pelo
            for (int i = 0; i < 16; i++)
            {
                float mx = bb.X + bb.Width * (.14f + .035f * i), my = bb.Y + bb.Height * (.3f + .11f * (i * 3 % 5));
                Line(g, Color.FromArgb(70, i % 3 == 0 ? Light : SealL), 1.5f, mx, my, mx - 4, my + 4, mx - 9, my + 6);
            }
            g.Restore(k);
            using (var p = P(Out, 2.2f)) g.DrawPath(p, body);
        }
        if (sit) { Leg(g, 50, 10, F[2], F[3], false, false, a.LegA); Glow(g, Mix(Cream, Light, .35f), 49, 8, 17, 20, .2f); }
        // rollito
        if (!sit && c.State != St.Drag) Line(g, Color.FromArgb(150, Fawn), 2.2f, -12, 40 + a.Belly * .6f, 8, 45 + a.Belly, 26, 38 + a.Belly * .6f);

        // muslo
        float tx = c.State == St.Drag ? -24 : -44, ty = sit ? 32 : rest ? 32 : c.State == St.Drag ? 40 : 18, hr = 25 * a.Haunch;
        Leg(g, tx + 2, ty + 12, F[4], F[5], true, false, sit ? 0 : a.LegA);
        using (var bp = new GraphicsPath())
        {
            bp.AddClosedCurve(pt, .62f);
            var ks = g.Save(); g.SetClip(bp, CombineMode.Intersect);
            Glow(g, Mix(Cream, Fawn, .3f), tx, ty, hr, hr * .98f, .6f);
            g.Restore(ks);
        }
        Line(g, Color.FromArgb(170, Fawn), 2.2f, tx + hr * .25f, ty - hr * .82f, tx + hr * .82f, ty - hr * .25f, tx + hr * .72f, ty + hr * .5f);

        Leg(g, 28, shY + (rest && !sit ? 20 : 2), F[6], F[7], false, false, a.LegA);
        if (!rest || sit) Glow(g, Mix(Cream, Light, .25f), 28, shY, 20, 20, .25f);

        var hs = g.Save();
        g.TranslateTransform(a.HX, a.HY); g.RotateTransform(a.Tilt); g.ScaleTransform(.95f, .95f);
        Head(g, c, a);
        g.Restore(hs);
        // pata levantada delante de la boca al lamerse
        if (a.Lick > .5f) { Fill(g, Out, F[6] + 2, F[7] - 8, 14, 10); Fill(g, Seal, F[6] + 2, F[7] - 8, 12.4f, 8.4f); }
    }

    static void Ear(Graphics g, int s, float rot)
    {
        var k = g.Save();
        g.TranslateTransform(s * 25, -20); g.RotateTransform(s * (rot + 9)); g.ScaleTransform(s * .98f, .96f);
        using (var p = new GraphicsPath())
        {
            p.AddBezier(-17, 2, -13, -16, -4, -31, 6, -36);
            p.AddBezier(6, -36, 9, -38, 13, -37, 15, -33);
            p.AddBezier(15, -33, 21, -22, 20, -2, 15, 18);
            p.CloseFigure();
            using (var b = new LinearGradientBrush(new PointF(0, -38), new PointF(0, 20), SealD, SealL)) g.FillPath(b, p);
            using (var n = P(Out, 2.2f)) g.DrawPath(n, p);
        }
        using (var p = new GraphicsPath())
        {
            p.AddBezier(-5, -2, 0, -12, 6, -22, 12, -26);
            p.AddBezier(12, -26, 15, -18, 15, -4, 11, 8);
            p.CloseFigure();
            using (var b = new LinearGradientBrush(new PointF(0, -28), new PointF(0, 10), Mix(EarIn, SealD, .55f), EarIn)) g.FillPath(b, p);
        }
        Line(g, Color.FromArgb(150, Cream), 1.5f, -3, 4, 1, -5, 5, -12);
        Line(g, Color.FromArgb(150, Cream), 1.5f, 2, 5, 5, -2, 8, -8);
        g.Restore(k);
    }

    static readonly float[] HeadC = { 0,-29, 20,-28, 34,-17, 40,2, 38,19, 25,33, 0,39, -25,33, -38,19, -40,2, -34,-17, -20,-28 };

    static void Head(Graphics g, Cat c, Anim a)
    {
        Ear(g, -1, a.EarL); Ear(g, 1, a.EarR);
        float fx = 3 + a.LX * 4, fy = a.LY * 2.5f;
        using (var p = new GraphicsPath())
        {
            p.AddClosedCurve(Pts(HeadC), .6f);
            using (var b = new LinearGradientBrush(new PointF(0, -38), new PointF(0, 42), Mix(Cream, Fawn, .25f), Cream)) g.FillPath(b, p);
            var k = g.Save(); g.SetClip(p, CombineMode.Intersect);
            Glow(g, Color.FromArgb(225, Seal), fx, fy + 11, 39, 32, .25f);
            Glow(g, Color.FromArgb(215, Seal), fx, fy - 12, 17, 30, .2f);   // franja de la frente
            Glow(g, Color.FromArgb(170, Seal), -27, -24, 17, 15, .2f);      // base de las orejas
            Glow(g, Color.FromArgb(170, Seal), 27, -24, 17, 15, .2f);
            Glow(g, Color.FromArgb(120, Light), fx - 19, fy - 17, 11, 8, .1f);  // manchas claras sobre los ojos
            Glow(g, Color.FromArgb(120, Light), fx + 19, fy - 17, 11, 8, .1f);
            Glow(g, Color.FromArgb(240, SealD), fx, fy + 14, 21, 24, .3f);
            Glow(g, Color.FromArgb(150, Light), -36, 14, 11, 16, .1f);   // cachetes
            Glow(g, Color.FromArgb(150, Light), 37, 14, 10, 16, .1f);
            g.Restore(k);
            using (var n = P(Out, 2.2f)) g.DrawPath(n, p);
        }
        // hocico
        float open = a.Mouth, my = fy + 17;
        if (open > .06f)
        {
            float h = 4 + open * 11;
            Fill(g, H(0x5A1F26), fx, my + 2 + h * .5f, 6 + open * 3.5f, h * .6f);
            Fill(g, Pink, fx, my + 3 + h * .75f, 4 + open * 2, h * .28f);
        }
        Color mz = Mix(Seal, SealL, .35f);
        Fill(g, mz, fx - 7, my, 9.2f, 7); Fill(g, mz, fx + 7, my, 9.2f, 7);
        Fill(g, Color.FromArgb(34, Light), fx - 7, my - 2, 6, 3); Fill(g, Color.FromArgb(34, Light), fx + 7, my - 2, 6, 3);
        Line(g, SealD, 1.8f, fx, my - 2, fx - 1, my + 4, fx - 6, my + 6, fx - 12, my + 8);
        Line(g, SealD, 1.8f, fx, my - 2, fx + 1, my + 4, fx + 6, my + 6, fx + 12, my + 8);
        using (var n = new GraphicsPath())
        {
            n.AddBezier(fx - 6, my - 8, fx - 3, my - 10.5f, fx + 3, my - 10.5f, fx + 6, my - 8);
            n.AddBezier(fx + 6, my - 8, fx + 4, my - 3, fx + 1, my - 1.5f, fx, my - 1.5f);
            n.AddBezier(fx, my - 1.5f, fx - 1, my - 1.5f, fx - 4, my - 3, fx - 6, my - 8);
            using (var b = new SolidBrush(H(0x15100F))) g.FillPath(b, n);
        }
        Fill(g, Color.FromArgb(90, Color.White), fx - 1.5f, my - 7.8f, 2.4f, 1.1f);
        if (a.Lick > .5f) Fill(g, Pink, fx + 5, my + 9 + (float)Math.Sin(c.Time * 13) * 2, 4.5f, 5.5f);

        Eye(g, c, a, fx, fy, -1); Eye(g, c, a, fx, fy, 1);

        float w = (float)Math.Sin(c.Time * 3) * 1.2f;
        for (int s = -1; s <= 1; s += 2)
            for (int j = 0; j < 3; j++)
                Line(g, Color.FromArgb(215, 255, 250, 240), 1.2f, fx + s * 13, my - 1 + j * 2.6f,
                    fx + s * 32, my - 5 + j * 5 + w, fx + s * 51, my - 3 + j * 8 + w * 2);
    }

    static void Eye(Graphics g, Cat c, Anim a, float fx, float fy, int s)
    {
        float o = s < 0 ? a.Open * (1 - a.Wink) : a.Open;
        var k = g.Save();
        g.TranslateTransform(fx + s * 17, fy - 2); g.RotateTransform(-s * 15); g.ScaleTransform(s * .84f, .84f);
        if (a.Happy > .5f) Line(g, Light, 3, -9, 3, -4, -3, 0, -5, 4, -3, 9, 3);
        else if (o < .16f) Line(g, Light, 2.6f, -9, 0, -4, 3, 0, 4, 4, 3, 9, 0);
        else
            using (var p = new GraphicsPath())
            {
                float t = 14.5f * o, b = 13.5f * Math.Min(1, .35f + o * .65f);
                p.AddBezier(-12, 2, -7, -t * .62f, 7, -t, 12, 0);
                p.AddBezier(12, 0, 8, b, -8, b, -12, 2);
                p.CloseFigure();
                using (var br = new SolidBrush(H(0xDFF2FF))) g.FillPath(br, p);
                var k2 = g.Save(); g.SetClip(p, CombineMode.Intersect);
                float lx = a.LX * 2.6f * s, ly = a.LY * 2;
                Fill(g, H(0x6F98BE), lx, ly, 10.2f, 10.8f);
                Glow(g, H(0xCDE6F7), lx, ly + 4, 9.4f, 8, .25f);
                float pw = c.State == St.Chase ? 6.2f : c.State == St.Drag || c.State == St.Air ? 3 : 4.4f;
                Fill(g, H(0x141826), lx * 1.1f, ly, pw, 7.2f);
                Glow(g, Color.FromArgb(110, 10, 20, 50), 0, -t * .8f, 14, 7, .3f);
                Fill(g, Color.FromArgb(245, Color.White), lx - 3.4f * s, ly - 3.8f, 2.6f, 2.8f);
                Fill(g, Color.FromArgb(190, Color.White), lx + 3, ly + 3.6f, 1.4f, 1.4f);
                g.Restore(k2);
                using (var n = P(H(0x1E1311), 2)) g.DrawPath(n, p);
                using (var n = P(H(0x1E1311), 3.2f)) g.DrawBezier(n, -12, 2, -7, -t * .62f, 7, -t, 12, 0);
            }
        g.Restore(k);
    }

    static void Extras(Graphics g, Cat c)
    {
        if (c.State == St.Eat)
        {
            float x = 82 * c.Dir;
            Glow(g, Color.FromArgb(90, 20, 10, 10), x, 60, 36, 6, .4f);
            Fill(g, H(0x8E2F35), x, 45, 27, 8); Fill(g, H(0x7A4A2A), x, 45, 22, 5.5f);
            for (int i = 0; i < 5; i++) Fill(g, H(0xA8693C), x - 14 + i * 7, 43 - (i % 2) * 3, 4.5f, 3.6f);
            using (var b = new LinearGradientBrush(new PointF(x - 28, 0), new PointF(x + 28, 0), H(0xE2686A), H(0xA83C44)))
                g.FillPolygon(b, new[] { new PointF(x - 27, 46), new PointF(x - 14, 50), new PointF(x + 14, 50), new PointF(x + 27, 46), new PointF(x + 22, 60), new PointF(x - 22, 60) });
        }
        if (c.HeartTimer > 0)
            for (int i = 0; i < 4; i++)
            {
                float f = (c.Time * .7f + i / 4f) % 1;
                Heart(g, -54 + i * 36 + (float)Math.Sin(f * 6 + i) * 7, -44 - f * 54, .5f + .6f * (float)Math.Sin(f * Math.PI), (int)(255 * (1 - f * f)));
            }
        if (c.State == St.Sleep && !c.Quiet)
            for (int i = 0; i < 3; i++)
            {
                float f = (c.Time * .3f + i / 3f) % 1;
                using (var fo = new Font("Segoe UI", 10 + f * 13, FontStyle.Bold))
                    for (int j = 0; j < 2; j++)
                        using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Sin(f * Math.PI)), j == 0 ? H(0x2A2F55) : H(0xCFE2FF))))
                            g.DrawString("z", fo, b, 58 * c.Dir + f * 22 + (float)Math.Sin(f * 9) * 5 + 1 - j, -38 - f * 60 + 1 - j);
            }
        if (c.SayTimer > 0) Bubble(g, c);
    }

    static void Bubble(Graphics g, Cat c)
    {
        bool name = c.Say == Cat.Name;
        using (var f = new Font("Segoe UI", name ? 13.5f : 12.5f, FontStyle.Bold))
        {
            var m = g.MeasureString(c.Say, f);
            // se mantiene dentro del monitor
            float bx = -m.Width / 2, by = -140;
            float l = (c.B.Left - c.X) / c.Scale + 8, r = (c.B.Right - c.X) / c.Scale - 8;
            if (bx - 8 < l) bx = l + 8;
            if (bx + m.Width + 8 > r) bx = r - m.Width - 8;
            if (c.Y + by * c.Scale < c.B.Top) by = 100;
            float w = m.Width + 12, h = m.Height + 4, q = 22, x = bx - 6, y = by - 2;
            using (var p = new GraphicsPath())
            {
                p.AddArc(x, y, q, q, 180, 90); p.AddArc(x + w - q, y, q, q, 270, 90);
                p.AddArc(x + w - q, y + h - q, q, q, 0, 90); p.AddArc(x, y + h - q, q, q, 90, 90);
                p.CloseFigure();
                using (var b = new SolidBrush(name ? Seal : Color.FromArgb(250, 255, 252, 246))) g.FillPath(b, p);
                using (var n = new Pen(name ? Cream : Out, 2)) g.DrawPath(n, p);
            }
            using (var b = new SolidBrush(name ? Light : Seal)) g.DrawString(c.Say, f, b, bx, by);
        }
    }
    static void Heart(Graphics g, float x, float y, float z, int al)
    {
        using (var p = new GraphicsPath())
        using (var b = new SolidBrush(Color.FromArgb(al, 242, 86, 118)))
        {
            p.AddBezier(x, y + 10 * z, x - 20 * z, y - 4 * z, x - 9 * z, y - 17 * z, x, y - 5 * z);
            p.AddBezier(x, y - 5 * z, x + 9 * z, y - 17 * z, x + 20 * z, y - 4 * z, x, y + 10 * z);
            g.FillPath(b, p);
        }
    }
}
