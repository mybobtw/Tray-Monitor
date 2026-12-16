# 桌面資訊顯示（Tray-Monitor）

常駐系統匣的桌面資訊工具：在桌面上顯示電腦名稱、IP、作業系統、CPU、記憶體、顯示卡、硬碟、使用者名稱與自訂文字，可排序、自訂字型與外觀，並可在右上角顯示 Logo。

- C# / .NET Framework 4.8 / WinForms / 僅 x64 / 無第三方套件
- 設定存成 `TrayMonitor.xml`，不寫入登錄檔

## 建置與執行

```powershell
.\build.bat
.\TrayMonitor_x64.exe
```

建置會編成 x64，版本號為時間戳 `YYYYMMDD_HHMMSS`，並以 `sign.ps1` 簽章（預設自簽憑證；正式發佈請設 `SIGN_THUMBPRINT`）。

需要 64 位元 Windows 與 .NET Framework 4.8（Windows 10 1903 以上已內建）。

## 文件

完整文件在 [docs](docs/README.md)：規格、功能、執行環境、限制、開發提示紀錄。
