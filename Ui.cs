using System;
using System.Drawing;
using System.Windows.Forms;

namespace TrayMonitor
{
    // 共用介面工具
    internal static class Ui
    {
        public const string AddColor = "#2E7D32";    // 新增：綠
        public const string EditColor = "#1565C0";   // 修改：藍
        public const string DeleteColor = "#C62828"; // 刪除：紅
        public const string SaveColor = "#00695C";   // 儲存並套用：深青
        public const string GrayColor = "#616161";   // 還原預設值 / 取消 / 關閉：灰
        public const string GridColor = "#3949AB";   // 九宮格歸位：靛藍
        public const string PickColor = "#6A1B9A";   // 選擇顏色：紫
        public const string RefreshColor = "#EF6C00"; // 重新檢查：橘
        public const string CopyColor = "#455A64";   // 複製檢查結果：藍灰

        // 從內嵌資源載入程式圖示（來源：logo.svg 轉成的 app.ico）
        public static Icon AppIcon(Size size)
        {
            try
            {
                using (System.IO.Stream s = System.Reflection.Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("TrayMonitor.app.ico"))
                {
                    if (s != null) return new Icon(s, size);
                }
            }
            catch { }
            return SystemIcons.Application;
        }

        public static Font BaseFont()
        {
            return new Font("Microsoft JhengHei UI", 12f);
        }

        // 建立彩色按鈕：自動調整大小，文字不會被截斷
        public static Button MakeButton(string text, string hexColor)
        {
            Button b = new RoundButton();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(12, 5, 12, 5);
            b.Font = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold);
            b.Margin = new Padding(6);
            b.MinimumSize = new Size(100, 38);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.UseVisualStyleBackColor = false;
            b.BackColor = ColorTranslator.FromHtml(hexColor);
            b.ForeColor = Color.White;
            b.Cursor = Cursors.Hand;
            return b;
        }

        public static Label MakeLabel(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Margin = new Padding(4, 9, 4, 3);
            return l;
        }

        // 民國年月日時間，例如：民國 115 年 12 月 11 日 13:30:00
        public static string RocNow()
        {
            DateTime n = DateTime.Now;
            return string.Format("民國 {0} 年 {1} 月 {2} 日 {3:HH:mm:ss}", n.Year - 1911, n.Month, n.Day, n);
        }

        public static Color Contrast(Color c)
        {
            double y = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
            return y > 140 ? Color.Black : Color.White;
        }
    }
}
