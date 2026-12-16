@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe /out:Aura.exe Aura.cs Desktop.cs Shapes.cs
if errorlevel 1 (echo Fehler beim Bauen. & exit /b 1)
echo Fertig: Aura.exe
