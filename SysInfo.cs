using System;
using System.Collections.Generic;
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
        public const string Dept = "dept";

        // 內容由使用者輸入（存在 CustomItem.Text）的資料來源
        public static bool IsEditable(string key) { return key == Custom || key == Dept; }

        public static readonly SourceInfo[] Sources = new SourceInfo[]
        {
            new SourceInfo("host", "電腦名稱"),
            new SourceInfo("ip", "電腦 IP"),
            new SourceInfo("os", "作業系統"),
            new SourceInfo("cpu", "CPU"),
            new SourceInfo("ram", "RAM"),
            new SourceInfo("gpu", "顯示卡"),
            new SourceInfo("hdd", "硬碟（所有固定磁碟）"),
            new SourceInfo("user", "使用者名稱"),
            new SourceInfo(Dept, "科室（自行設定）"),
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
                case "gpu": return "顯示卡";
                case "hdd": return "硬碟";
                case "user": return "使用者";
                case "dept": return "科室";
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
                    case "gpu": { List<string> g = Gpus(); return g.Count == 0 ? "（找不到顯示卡）" : string.Join("\n", g.ToArray()); }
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

        private static List<string> gpuCache;

        // 顯示卡清單（讀顯示器類別的機碼，不用 WMI）；排除虛擬 / 遠端顯示器
        public static List<string> Gpus()
        {
            if (gpuCache != null) return gpuCache;
            List<string> r = new List<string>();
            try
            {
                RegistryView view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32;
                using (RegistryKey bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (RegistryKey cls = bk.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls != null)
                        foreach (string sub in cls.GetSubKeyNames())
                        {
                            int dummy;
                            if (sub.Length != 4 || !int.TryParse(sub, out dummy)) continue;
                            try
                            {
                                using (RegistryKey k = cls.OpenSubKey(sub))
                                {
                                    string name = k == null ? null : k.GetValue("DriverDesc") as string;
                                    if (string.IsNullOrEmpty(name)) continue;
                                    if (name.IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        name.IndexOf("Remote", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        name.IndexOf("Mirror", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                    long mem = 0;
                                    object v = k.GetValue("HardwareInformation.qwMemorySize");
                                    if (v is long) mem = (long)v;
                                    else if (v is byte[] && ((byte[])v).Length >= 8) mem = BitConverter.ToInt64((byte[])v, 0);
                                    string text = name.Trim();
                                    if (mem > 0) text += "（" + Math.Round(mem / 1073741824.0) + " GB）";
                                    if (!r.Contains(text)) r.Add(text);
                                }
                            }
                            catch { }
                        }
                }
            }
            catch { }
            gpuCache = r;
            return r;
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

        // 所有固定式硬碟（磁碟機）：[0] 磁碟代號（如 C:）、[1] 用量文字
        public static List<string[]> Disks()
        {
            List<string[]> r = new List<string[]>();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    double total = d.TotalSize / 1073741824.0;
                    double used = (d.TotalSize - d.TotalFreeSpace) / 1073741824.0;
                    r.Add(new string[] { d.Name.Substring(0, 2),
                        string.Format("已用 {0:0} / {1:0} GB（{2}%）", used, total, (int)Math.Round(used / total * 100)) });
                }
                catch { }
            }
            return r;
        }

        private static string Hdd()
        {
            List<string> parts = new List<string>();
            foreach (string[] d in Disks()) parts.Add(d[0] + " " + d[1]);
            return parts.Count == 0 ? "（找不到硬碟）" : string.Join("\n", parts.ToArray());
        }
    }
}
