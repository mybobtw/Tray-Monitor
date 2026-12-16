@echo off
rem Build single x64 exe using Windows built-in C# compiler (no Visual Studio needed)
set CSC=%windir%\Microsoft.NET\Framework\v4.0.30319\csc.exe
rem Version = build date-time: file version yyyy.MMdd.HHmm.ss, product version yyyyMMdd-HHmmss
for /f "tokens=1,2" %%a in ('powershell -NoProfile -Command "$d=Get-Date; $d.ToString('yyyy.MMdd.HHmm.ss')+' '+$d.ToString('yyyyMMdd-HHmmss')"') do (set FVER=%%a& set PVER=%%b)
> VersionInfo.cs echo using System.Reflection;
>> VersionInfo.cs echo [assembly: AssemblyVersion("%FVER%")]
>> VersionInfo.cs echo [assembly: AssemblyFileVersion("%FVER%")]
>> VersionInfo.cs echo [assembly: AssemblyInformationalVersion("%PVER%")]
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:app.ico /resource:app.ico,TrayMonitor.app.ico /out:TrayMonitor_x64.exe ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Xml.dll /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll /reference:System.Runtime.Serialization.dll ^
  Program.cs Controls.cs EnvCheck.cs TrayApp.cs OverlayForm.cs SettingsForm.cs ItemDialog.cs AppConfig.cs NetInfo.cs Ui.cs NativeMethods.cs SysInfo.cs VersionInfo.cs
if errorlevel 1 (echo BUILD FAILED) else (echo BUILD OK: TrayMonitor_x64.exe  version %PVER%)
