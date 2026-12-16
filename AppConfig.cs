using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Text;
using System.Xml;

namespace TrayMonitor
{
    // 自訂顯示項目（標籤 + 內容）
    [DataContract(Name = "Item", Namespace = "")]
    public sealed class CustomItem
    {
        [DataMember(Order = 1)] public string Label;
        [DataMember(Order = 2)] public string Text;
        [DataMember(Order = 3)] public bool Enabled;
        // 資料來源（SysInfo 的 key）；custom 表示使用 Text 的自訂文字
        [DataMember(Order = 4)] public string Source;

        public CustomItem() { Enabled = true; Source = "custom"; }

        public CustomItem(string source, string label, string text)
        {
            Source = source;
            Label = label;
            Text = text;
            Enabled = true;
        }

        public CustomItem(string label, string text)
        {
            Source = "custom";
            Label = label;
            Text = text;
            Enabled = true;
        }

        public CustomItem Clone() { return (CustomItem)MemberwiseClone(); }
    }

    // 設定檔內容（以 TrayMonitor.xml 儲存）
    [DataContract(Name = "Config", Namespace = "")]
    public sealed class AppConfig
    {
        public const string DefaultFont = "Microsoft JhengHei UI";

        [DataMember(Order = 1)] public bool OverlayVisible;
        [DataMember(Order = 2)] public bool Locked;
        [DataMember(Order = 3)] public bool HasPosition;
        [DataMember(Order = 4)] public int X;
        [DataMember(Order = 5)] public int Y;
        [DataMember(Order = 6)] public string FontName;
        [DataMember(Order = 7)] public int FontSize;
        [DataMember(Order = 8)] public int TextColor;   // ARGB
        [DataMember(Order = 9)] public bool Shadow;
        [DataMember(Order = 10)] public bool BoxEnabled;
        [DataMember(Order = 11)] public int BoxColor;   // ARGB
        [DataMember(Order = 12)] public int BoxOpacity; // 0 ~ 100
        [DataMember(Order = 13)] public int RefreshSeconds;
        [DataMember(Order = 14)] public bool ShowHostname;
        [DataMember(Order = 15)] public bool ShowIp;
        [DataMember(Order = 16)] public List<CustomItem> Items;
        [DataMember(Order = 17)] public bool AutoStart;
        // 儲存位置當下的虛擬螢幕範圍（解析度改變時用來換算位置）
        [DataMember(Order = 18)] public int ScreenLeft;
        [DataMember(Order = 19)] public int ScreenTop;
        [DataMember(Order = 20)] public int ScreenWidth;
        [DataMember(Order = 21)] public int ScreenHeight;
        [DataMember(Order = 22)] public bool ShowOs;
        // 舊版（內建三項開關）設定是否已轉成項目清單
        [DataMember(Order = 23)] public bool Migrated;
        // 卡片右上角的 Logo 圖片
        [DataMember(Order = 24)] public bool ShowLogo;
        [DataMember(Order = 25)] public string LogoPath;  // 相對路徑以程式所在資料夾為準
        [DataMember(Order = 26)] public int LogoSize;     // 最大邊長（px）
        // 設定視窗最後的位置（視窗大小固定，不需儲存）
        [DataMember(Order = 27)] public bool HasWinPos;
        [DataMember(Order = 28)] public int WinX;
        [DataMember(Order = 29)] public int WinY;
        // 事先設定好的科室名稱清單（新增「科室」項目時可從下拉選單選取）
        [DataMember(Order = 30)] public List<string> Departments;

        public AppConfig() { SetDefaults(); Normalize(); }

        // DataContractSerializer 不會執行建構函式，反序列化前先套用預設值
        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) { SetDefaults(); }

        public void SetDefaults()
        {
            OverlayVisible = true;
            Locked = false;
            HasPosition = false;
            X = 0;
            Y = 0;
            FontName = DefaultFont;
            FontSize = 18;
            TextColor = Color.White.ToArgb();
            Shadow = true;
            BoxEnabled = true;
            BoxColor = ColorTranslator.FromHtml("#1E222A").ToArgb(); // 深石板灰
            BoxOpacity = 80;
            RefreshSeconds = 30;
            ShowHostname = false; // 預設不顯示電腦名稱
            ShowIp = true;
            ShowOs = true;
            Items = new List<CustomItem>();
            AutoStart = false;
            Migrated = false;
            ShowLogo = true;
            LogoPath = "logo.png";
            LogoSize = 64;
            HasWinPos = false;
            WinX = 0;
            WinY = 0;
            Departments = new List<string>();
        }

        public void Normalize()
        {
            if (string.IsNullOrEmpty(FontName)) FontName = DefaultFont;
            FontSize = Math.Max(6, Math.Min(96, FontSize));
            BoxOpacity = Math.Max(0, Math.Min(100, BoxOpacity));
            RefreshSeconds = Math.Max(5, Math.Min(3600, RefreshSeconds));
            LogoSize = Math.Max(16, Math.Min(256, LogoSize));
            if (LogoPath == null) LogoPath = "";
            if (Items == null) Items = new List<CustomItem>();
            if (Departments == null) Departments = new List<string>();
            foreach (CustomItem it in Items) if (string.IsNullOrEmpty(it.Source)) it.Source = "custom";
            if (!Migrated)
            {
                // 舊版的電腦名稱 / IP / 作業系統開關，轉成項目清單最前面三項
                CustomItem h = new CustomItem("host", "電腦名稱", ""); h.Enabled = ShowHostname;
                CustomItem p = new CustomItem("ip", "IP 位址", ""); p.Enabled = ShowIp;
                CustomItem o = new CustomItem("os", "作業系統", ""); o.Enabled = ShowOs;
                CustomItem c = new CustomItem("cpu", "CPU", "");
                CustomItem g = new CustomItem("gpu", "顯示卡", "");
                CustomItem m = new CustomItem("ram", "記憶體", "");
                // 預設順序：作業系統、CPU、顯示卡、記憶體、IP；電腦名稱預設不顯示，放在最後
                Items.InsertRange(0, new CustomItem[] { o, c, g, m, p, h });
                Migrated = true;
            }
        }

        public AppConfig Clone()
        {
            AppConfig c = (AppConfig)MemberwiseClone();
            c.Items = new List<CustomItem>();
            foreach (CustomItem it in Items) c.Items.Add(it.Clone());
            c.Departments = new List<string>(Departments);
            return c;
        }
    }

    // 讀寫 TrayMonitor.xml（僅使用 .NET Framework 內建的 DataContractSerializer）
    internal static class ConfigStore
    {
        public static string ConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TrayMonitor.xml"); }
        }

        // 舊版檔名；新檔不存在時沿用第一個存在的舊檔，儲存成功後刪除
        private static readonly string[] LegacyNames = { "Tray-Monitor.xml", "config.xml" };

        private static string[] LegacyPaths()
        {
            string[] r = new string[LegacyNames.Length];
            for (int i = 0; i < r.Length; i++) r[i] = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, LegacyNames[i]);
            return r;
        }

        public static AppConfig Load()
        {
            string path = ConfigPath;
            try
            {
                if (!File.Exists(path))
                    foreach (string lp in LegacyPaths()) if (File.Exists(lp)) { path = lp; break; }
                if (File.Exists(path))
                {
                    using (FileStream fs = File.OpenRead(path))
                    {
                        DataContractSerializer ser = new DataContractSerializer(typeof(AppConfig));
                        AppConfig c = (AppConfig)ser.ReadObject(fs);
                        c.Normalize();
                        return c;
                    }
                }
            }
            catch
            {
                // 檔案毀損時使用預設值；先備份成 .bad，避免下次儲存覆蓋掉原內容
                try { if (File.Exists(path)) File.Copy(path, ConfigPath + ".bad", true); } catch { }
            }
            return new AppConfig();
        }

        public static bool Save(AppConfig cfg)
        {
            try
            {
                // 先寫暫存檔，成功後再取代正式檔；寫到一半失敗時原檔不受影響
                string tmp = ConfigPath + ".tmp";
                using (FileStream fs = File.Create(tmp))
                using (XmlWriter w = XmlWriter.Create(fs, new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) }))
                {
                    DataContractSerializer ser = new DataContractSerializer(typeof(AppConfig));
                    ser.WriteObject(w, cfg);
                    w.Flush();
                }
                if (File.Exists(ConfigPath)) File.Replace(tmp, ConfigPath, null);
                else File.Move(tmp, ConfigPath);
                foreach (string lp in LegacyPaths()) { try { if (File.Exists(lp)) File.Delete(lp); } catch { } }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
