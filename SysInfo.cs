using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrayMonitor
{
    // 可選的顯示資料來源（下拉選單用）
    internal sealed class SourceInfo
    {
        public readonly string Key;
        public readonly string Name;
        public SourceInfo(string key, string name) { Key = key; Name = name; }
        public override string ToString() { return Name; }
    }

    internal static class SysInfo
    {
        public const string Custom = "custom";

        public static readonly SourceInfo[] Sources = new SourceInfo[]
        {
            new SourceInfo("host", "電腦名稱"),
            new SourceInfo("ip", "電腦 IP"),
            new SourceInfo("os", "作業系統"),
            new SourceInfo("cpu", "CPU"),
            new SourceInfo("ram", "RAM"),
            new SourceInfo("hdd", "硬碟（系統磁碟）"),
            new SourceInfo("user", "使用者名稱"),
            new SourceInfo(Custom, "自訂文字")
        };

        public static SourceInfo Find(string key)
        {
            foreach (SourceInfo s in Sources) if (s.Key == key) return s;
            return Sources[Sources.Length - 1];
        }

        // 預設標籤（選擇資料來源時自動帶入）
        public static string DefaultLabel(string key)
        {
            switch (key)
            {
                case "host": return "電腦名稱";
                case "ip": return "IP 位址";
                case "os": return "作業系統";
                case "cpu": return "CPU";
                case "ram": return "記憶體";
                case "hdd": return "硬碟";
                case "user": return "使用者";
                default: return "";
            }
        }

        private static string cpuCache;

        // 取得資料來源目前的值；custom 不適用
        public static string Get(string key)
        {
            try
            {
                switch (key)
                {
                    case "host": return Environment.MachineName;
                    case "ip": return NetInfo.GetIPv4() ?? NetInfo.NoNetwork;
                    case "os": return EnvCheck.GetOsName();
                    case "cpu": return Cpu();
                    case "ram": return Ram();
                    case "hdd": return Hdd();
                    case "user": return Environment.UserName;
                }
            }
            catch { }
            return "（無法取得）";
        }

        private static string Cpu()
        {
            if (cpuCache == null)
            {
                string name = null;
                try
                {
                    RegistryView view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32;
                    using (RegistryKey bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (RegistryKey k = bk.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                        if (k != null) name = k.GetValue("ProcessorNameString") as string;
                }
                catch { }
                if (string.IsNullOrEmpty(name)) name = "未知處理器";
                name = System.Text.RegularExpressions.Regex.Replace(name.Trim(), @"\s+", " ");
                cpuCache = name + "（" + Environment.ProcessorCount + " 執行緒）";
            }
            return cpuCache;
        }

        private static string Ram()
        {
            NativeMethods.MEMORYSTATUSEX m = new NativeMethods.MEMORYSTATUSEX();
            m.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
            if (!NativeMethods.GlobalMemoryStatusEx(ref m) || m.ullTotalPhys == 0) return "（無法取得）";
            double total = m.ullTotalPhys / 1073741824.0;
            double used = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
            return string.Format("已用 {0:0.0} / {1:0.0} GB（{2}%）", used, total, (int)Math.Round(used / total * 100));
        }

        private static string Hdd()
        {
            string root = Path.GetPathRoot(Environment.SystemDirectory);
            DriveInfo d = new DriveInfo(root);
            double total = d.TotalSize / 1073741824.0;
            double used = (d.TotalSize - d.TotalFreeSpace) / 1073741824.0;
            return string.Format("{0} 已用 {1:0} / {2:0} GB（{3}%）", root.Substring(0, 2), used, total, (int)Math.Round(used / total * 100));
        }
    }
}
