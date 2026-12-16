@echo off
cd /d "%~dp0"
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%F%\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe /out:Aura.exe /r:"%F%\WPF\PresentationCore.dll" /r:"%F%\WPF\WindowsBase.dll" /r:"%F%\System.Xaml.dll" Aura.cs Desktop.cs Shapes.cs Worlds.cs
if errorlevel 1 (echo Fehler beim Bauen. & exit /b 1)
echo Fertig: Aura.exe
