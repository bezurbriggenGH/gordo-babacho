@echo off
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize /target:winexe /out:"%~dp0Siames.exe" "%~dp0Siames.cs" "%~dp0Arte.cs"
