@echo off
rem Build single x86 exe using Windows built-in C# compiler (no Visual Studio needed)
set CSC=%windir%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /win32icon:app.ico /resource:app.ico,TrayMonitor.app.ico /out:TrayMonitor.exe ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Xml.dll /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll /reference:System.Runtime.Serialization.dll ^
  Program.cs Controls.cs EnvCheck.cs TrayApp.cs OverlayForm.cs SettingsForm.cs ItemDialog.cs AppConfig.cs NetInfo.cs Ui.cs NativeMethods.cs SysInfo.cs
if errorlevel 1 (echo BUILD FAILED) else (echo BUILD OK: TrayMonitor.exe)
