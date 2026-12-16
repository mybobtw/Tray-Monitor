using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TrayMonitor
{
    internal sealed class EnvItem
    {
        public const int Ok = 0, Warn = 1, Fail = 2;
        public string Name;
        public string Detail;
        public int Level;
        public string Message; // 異常 / 提醒時顯示給使用者的說明
        public EnvItem(string name, string detail, int level, string message)
        {
            Name = name; Detail = detail; Level = level; Message = message;
        }
        public string LevelText { get { return Level == Ok ? "正常" : (Level == Warn ? "提醒" : "異常"); } }
    }

    // 執行環境檢查（只讀取系統資訊，不寫入機碼）；啟動前與設定視窗的「執行環境」分頁共用
    internal static class EnvCheck
    {
        private const string Title = "桌面資訊顯示";
        private const int Net48Release = 528040; // .NET Framework 4.8 的 Release 值

        public static List<EnvItem> Collect()
        {
            List<EnvItem> r = new List<EnvItem>();

            // 1. 處理序位元：固定為 x64
            bool x64 = IntPtr.Size == 8;
            r.Add(new EnvItem("處理序位元", x64 ? "x64 (64 位元)" : (IntPtr.Size * 8) + " 位元",
                x64 ? EnvItem.Ok : EnvItem.Fail,
                "此程式必須以 x64 (64 位元) 模式執行，目前為 " + (IntPtr.Size * 8) + " 位元。\n請使用 x64 平台重新編譯，並在 64 位元 Windows 上執行。"));

            // 2. 作業系統：Windows 7 以上
            Version os = Environment.OSVersion.Version;
            bool osOk = os.Major > 6 || (os.Major == 6 && os.Minor >= 1);
            r.Add(new EnvItem("作業系統", GetOsName() + (Environment.Is64BitOperatingSystem ? "（64 位元）" : "（32 位元）"),
                osOk ? EnvItem.Ok : EnvItem.Fail,
                "不支援目前的作業系統版本（" + os + "）。\n請使用 Windows 7 以上，建議 Windows 10 / 11。"));

            // 3. .NET Framework 4.8
            int rel = GetNetRelease();
            if (rel == 0)
                r.Add(new EnvItem(".NET Framework", "無法判斷版本", EnvItem.Warn, ""));
            else if (rel < Net48Release)
                r.Add(new EnvItem(".NET Framework", "低於 4.8（Release " + rel + "）", EnvItem.Fail,
                    "找不到 .NET Framework 4.8。\n請先到 Windows Update 或 Microsoft 官方網站安裝 .NET Framework 4.8 後再執行。"));
            else
                r.Add(new EnvItem(".NET Framework", "4.8 或以上（Release " + rel + "）", EnvItem.Ok, ""));

            // 4. 螢幕
            Screen[] screens = Screen.AllScreens;
            string scr = "無";
            if (screens.Length > 0)
            {
                Rectangle b = Screen.PrimaryScreen.Bounds;
                float dpi;
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { dpi = g.DpiX; }
                scr = screens.Length + " 個螢幕；主螢幕 " + b.Width + " x " + b.Height +
                      "，縮放 " + Math.Round(dpi / 96f * 100) + "%";
            }
            r.Add(new EnvItem("螢幕", scr, screens.Length > 0 ? EnvItem.Ok : EnvItem.Fail,
                "偵測不到任何可用的螢幕，無法顯示桌面資訊。"));

            // 5. 設定檔資料夾是否可寫入
            bool w = IsFolderWritable(AppDomain.CurrentDomain.BaseDirectory);
            r.Add(new EnvItem("設定檔位置", ConfigStore.ConfigPath + (w ? "（可寫入）" : "（無法寫入）"),
                w ? EnvItem.Ok : EnvItem.Warn,
                "程式所在的資料夾無法寫入，設定與位置將無法儲存。\n建議將程式移到可寫入的資料夾（例如「文件」或桌面）後再執行。"));

            // 6. 網路
            string ip = NetInfo.GetIPv4();
            r.Add(new EnvItem("本機 IPv4", ip ?? NetInfo.NoNetwork, ip != null ? EnvItem.Ok : EnvItem.Warn, ""));

            // 7. 開機自動啟動捷徑
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "TrayMonitor.lnk");
            r.Add(new EnvItem("開機自動啟動", File.Exists(lnk) ? "已設定（啟動資料夾有捷徑）" : "未設定", EnvItem.Ok, ""));

            return r;
        }

        // 啟動前檢查：回傳 false 代表有致命問題，程式不應繼續執行
        public static bool Run()
        {
            foreach (EnvItem it in Collect())
            {
                if (it.Level == EnvItem.Fail)
                {
                    MessageBox.Show(it.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                if (it.Level == EnvItem.Warn && it.Message.Length > 0)
                {
                    MessageBox.Show(it.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            return true;
        }

        internal static string GetOsName()
        {
            try
            {
                RegistryView view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32;
                using (RegistryKey bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (RegistryKey k = bk.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (k != null)
                    {
                        string name = k.GetValue("ProductName") as string;
                        string ver = k.GetValue("DisplayVersion") as string;
                        string build = k.GetValue("CurrentBuildNumber") as string;
                        if (!string.IsNullOrEmpty(name))
                        {
                            // Windows 11 的 ProductName 仍可能顯示 Windows 10，以組建編號修正
                            int bn;
                            if (int.TryParse(build, out bn) && bn >= 22000) name = name.Replace("Windows 10", "Windows 11");
                            return name + (string.IsNullOrEmpty(ver) ? "" : " " + ver) +
                                   (string.IsNullOrEmpty(build) ? "" : "（組建 " + build + "）");
                        }
                    }
                }
            }
            catch { }
            return "Windows " + Environment.OSVersion.Version;
        }

        // 讀取 .NET Framework 4.x 的 Release 值；讀不到回傳 0（視為無法判斷，不阻擋）
        private static int GetNetRelease()
        {
            try
            {
                RegistryView view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32;
                using (RegistryKey bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (RegistryKey k = bk.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    if (k == null) return 0;
                    object v = k.GetValue("Release");
                    return v == null ? 0 : Convert.ToInt32(v);
                }
            }
            catch
            {
                return 0;
            }
        }

        private static bool IsFolderWritable(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".write_test_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, "x");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
