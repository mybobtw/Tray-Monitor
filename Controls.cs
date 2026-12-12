using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace TrayMonitor
{
    // 共用色彩與繪圖工具
    internal static class Theme
    {
        public static readonly Color WindowBack = ColorTranslator.FromHtml("#F1F5F9"); // 淺冷灰
        public static readonly Color CardBack = Color.White;
        public static readonly Color CardBorder = ColorTranslator.FromHtml("#E2E8F0");
        public static readonly Color Banner = ColorTranslator.FromHtml("#1E293B");     // 深藍灰
        public static readonly Color TextDark = ColorTranslator.FromHtml("#0F172A");
        public static readonly Color TextMuted = ColorTranslator.FromHtml("#64748B");
        public static readonly Color RowAlt = ColorTranslator.FromHtml("#F8FAFC");
        public static readonly Color Accent = ColorTranslator.FromHtml("#2563EB");

        public static float Scale
        {
            get
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { return g.DpiX / 96f; }
            }
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2;
            if (radius <= 0 || d > r.Width || d > r.Height) { p.AddRectangle(r); return p; }
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // 讓視窗在 Windows 11 呈現系統原生圓角（舊版系統呼叫無效，直接略過）
        public static void RoundWindow(IntPtr handle)
        {
            try
            {
                int pref = NativeMethods.DWMWCP_ROUND;
                NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, 4);
            }
            catch { }
        }

        // 扁平化、透氣的 DataGridView 樣式
        public static void StyleGrid(DataGridView d)
        {
            float s = Scale;
            d.BorderStyle = BorderStyle.None;
            d.BackgroundColor = Color.White;
            d.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            d.GridColor = ColorTranslator.FromHtml("#EEF2F6");
            d.RowHeadersVisible = false;
            d.AllowUserToAddRows = false;
            d.AllowUserToDeleteRows = false;
            d.AllowUserToResizeRows = false;
            d.AllowUserToResizeColumns = false;
            d.AllowUserToOrderColumns = false;
            d.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            d.MultiSelect = false;
            d.EnableHeadersVisualStyles = false;
            d.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            d.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            d.ColumnHeadersHeight = (int)Math.Round(40 * s);
            d.RowTemplate.Height = (int)Math.Round(40 * s); // 列高 40px（12pt 文字）
            d.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            DataGridViewCellStyle h = new DataGridViewCellStyle();
            h.BackColor = WindowBack;
            h.ForeColor = ColorTranslator.FromHtml("#334155");
            h.SelectionBackColor = WindowBack;
            h.SelectionForeColor = h.ForeColor;
            h.Font = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold);
            h.Padding = new Padding((int)(8 * s), 0, 0, 0);
            d.ColumnHeadersDefaultCellStyle = h;

            DataGridViewCellStyle c = new DataGridViewCellStyle();
            c.BackColor = Color.White;
            c.ForeColor = TextDark;
            c.SelectionBackColor = ColorTranslator.FromHtml("#DBEAFE");
            c.SelectionForeColor = TextDark;
            c.Padding = new Padding((int)(8 * s), 0, 0, 0);
            d.DefaultCellStyle = c;

            DataGridViewCellStyle alt = c.Clone();
            alt.BackColor = RowAlt; // 隔行淺色底紋
            d.AlternatingRowsDefaultCellStyle = alt;

            // 減少重繪閃爍
            typeof(DataGridView).InvokeMember("DoubleBuffered",
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.SetProperty, null, d, new object[] { true });
        }
    }

    // 自繪圓角按鈕（6px），滑鼠懸停時漸層平滑提亮
    internal class RoundButton : Button
    {
        private float amount;     // 0 ~ 1 懸停程度
        private bool hovering, pressed;
        private readonly Timer anim = new Timer();

        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            anim.Interval = 16;
            anim.Tick += delegate
            {
                float target = hovering ? 1f : 0f;
                amount += (target - amount) * 0.35f;
                if (Math.Abs(target - amount) < 0.02f) { amount = target; anim.Stop(); }
                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; anim.Start(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; pressed = false; anim.Start(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // 圓角外側以父容器底色填滿
            Color pc = Parent != null ? Parent.BackColor : SystemColors.Control;
            pevent.Graphics.Clear(pc);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            // 先以父容器底色填滿整個範圍（避免圓角外側與抗鋸齒邊緣殘留黑色）
            g.Clear(Parent != null ? Parent.BackColor : SystemColors.Control);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            Color baseC = Enabled ? BackColor : ColorTranslator.FromHtml("#CBD5E1");
            Color top = Theme.Mix(baseC, Color.White, 0.06f + 0.16f * amount);
            Color bottom = Theme.Mix(baseC, Color.White, 0.00f + 0.05f * amount);
            if (pressed) { top = Theme.Mix(baseC, Color.Black, 0.12f); bottom = Theme.Mix(baseC, Color.Black, 0.20f); }

            using (GraphicsPath p = Theme.Round(r, 6 * Theme.Scale))
            using (LinearGradientBrush br = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), top, bottom, 90f))
            {
                g.FillPath(br, p);
            }
            if (Focused && ShowFocusCues)
            {
                using (GraphicsPath p2 = Theme.Round(new RectangleF(2.5f, 2.5f, Width - 5.5f, Height - 5.5f), 4 * Theme.Scale))
                using (Pen fp = new Pen(Color.FromArgb(150, 255, 255, 255), 1f))
                    g.DrawPath(fp, p2);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    // 圓角白色卡片：取代 GroupBox，8px 圓角 + 1px 邊框；可選標題
    internal class CardPanel : Panel
    {
        private string title = "";

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Padding = new Padding(16, 14, 16, 14);
            Margin = new Padding(0, 0, 0, 12);
        }

        [DefaultValue("")]
        public string Title
        {
            get { return title; }
            set
            {
                title = value ?? "";
                Padding = new Padding(16, title.Length > 0 ? 48 : 14, 16, 12);
                Invalidate();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color pc = Parent != null ? Parent.BackColor : Theme.WindowBack;
            e.Graphics.Clear(pc);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
            using (SolidBrush b = new SolidBrush(Color.White))
            using (Pen pen = new Pen(Theme.CardBorder, 1f))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            if (title.Length > 0)
            {
                using (Font f = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold))
                    TextRenderer.DrawText(g, title, f, new Point(14, 12), Theme.TextDark, TextFormatFlags.NoPadding);
            }
        }
    }

    // 膠囊型滑動開關（Toggle Switch）
    internal class ToggleSwitch : Control
    {
        private bool isChecked;
        private float pos; // 0 = 關、1 = 開
        private readonly Timer anim = new Timer();

        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable | ControlStyles.StandardClick, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AutoSize = true;
            Margin = new Padding(4, 6, 4, 6);
            anim.Interval = 15;
            anim.Tick += delegate
            {
                float target = isChecked ? 1f : 0f;
                pos += (target - pos) * 0.4f;
                if (Math.Abs(target - pos) < 0.03f) { pos = target; anim.Stop(); }
                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }

        [DefaultValue(false)]
        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                if (IsHandleCreated && Visible) anim.Start(); else { pos = value ? 1f : 0f; Invalidate(); }
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        private int PillW { get { return (int)Math.Round(48 * Theme.Scale); } }
        private int PillH { get { return (int)Math.Round(26 * Theme.Scale); } }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size t = string.IsNullOrEmpty(Text) ? Size.Empty
                : TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            int gap = (int)Math.Round(10 * Theme.Scale);
            int w = PillW + (t.Width > 0 ? gap + t.Width : 0) + 2;
            int h = Math.Max(PillH, t.Height) + 4;
            return new Size(w, h);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (AutoSize) { Size = GetPreferredSize(Size.Empty); } Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) { Focus(); Checked = !Checked; } }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Space || base.IsInputKey(keyData); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space && Enabled) { Checked = !Checked; e.Handled = true; }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color pc = Parent != null ? Parent.BackColor : Theme.WindowBack;
            e.Graphics.Clear(pc);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pw = PillW, ph = PillH;
            int py = (Height - ph) / 2;
            Color off = ColorTranslator.FromHtml("#CBD5E1");
            Color on = Theme.Accent;
            Color track = Theme.Mix(off, on, pos);
            if (!Enabled) track = Theme.Mix(track, Color.White, 0.5f);

            using (GraphicsPath p = Theme.Round(new RectangleF(0.5f, py + 0.5f, pw - 1f, ph - 1f), (ph - 1f) / 2f))
            using (SolidBrush b = new SolidBrush(track))
                g.FillPath(b, p);

            float m = 3 * Theme.Scale;
            float d = ph - 1f - m * 2;
            float x = 0.5f + m + (pw - 1f - m * 2 - d) * pos;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                g.FillEllipse(sh, x, py + 0.5f + m + 1, d, d);
            using (SolidBrush tb = new SolidBrush(Color.White))
                g.FillEllipse(tb, x, py + 0.5f + m, d, d);

            if (Focused && ShowFocusCues)
            {
                using (GraphicsPath fp = Theme.Round(new RectangleF(-0.5f, py - 0.5f, pw + 1f, ph + 1f), ph / 2f + 1))
                using (Pen pen = new Pen(Color.FromArgb(120, on), 1f))
                    g.DrawPath(pen, fp);
            }

            if (!string.IsNullOrEmpty(Text))
            {
                int gap = (int)Math.Round(10 * Theme.Scale);
                Rectangle tr = new Rectangle(pw + gap, 0, Math.Max(1, Width - pw - gap), Height);
                TextRenderer.DrawText(g, Text, Font, tr, Enabled ? Theme.TextDark : Theme.TextMuted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }
    }
}

namespace TrayMonitor
{
    // 自繪分頁標籤：每個頁籤使用不同顏色；選取時為實色白字，未選取時為淡色底
    internal class ColorTabControl : TabControl
    {
        public Color[] TabColors = new Color[] { Color.SteelBlue };

        public ColorTabControl()
        {
            DrawMode = TabDrawMode.OwnerDrawFixed;
            SizeMode = TabSizeMode.Fixed;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Rectangle r = GetTabRect(e.Index);
            bool sel = e.Index == SelectedIndex;
            Color c = TabColors[e.Index % TabColors.Length];
            Color back = sel ? c : Theme.Mix(c, Color.White, 0.88f);
            Color fore = sel ? Color.White : Theme.Mix(c, Color.Black, 0.35f);

            Graphics g = e.Graphics;
            using (SolidBrush strip = new SolidBrush(Theme.WindowBack))
                g.FillRectangle(strip, r.Left - 2, r.Top - 2, r.Width + 4, r.Height + 4);
            // 選取的頁籤往上多凸出 3px，並加深色底線與朝下的小三角，讓目前所在的功能一眼可辨
            int lift = sel ? 3 : 0;
            Rectangle body = new Rectangle(r.Left + 1, r.Top + 2 - lift, r.Width - 3, r.Height - 2 + lift);
            using (SolidBrush b = new SolidBrush(back))
                g.FillRectangle(b, body);
            if (sel)
            {
                Color dark = Theme.Mix(c, Color.Black, 0.35f);
                int barH = 5;
                using (SolidBrush db = new SolidBrush(dark))
                    g.FillRectangle(db, body.Left, body.Bottom - barH, body.Width, barH);
                int cx = body.Left + body.Width / 2;
                Point[] tri = { new Point(cx - 8, body.Bottom - barH), new Point(cx + 8, body.Bottom - barH), new Point(cx, body.Bottom - barH + 7) };
                SmoothingMode old = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush tb = new SolidBrush(Color.White))
                    g.FillPolygon(tb, tri);
                g.SmoothingMode = old;
            }
            using (Font f = new Font(Font.FontFamily, Font.Size + (sel ? 1f : 0f), sel ? FontStyle.Bold : FontStyle.Regular))
                TextRenderer.DrawText(g, TabPages[e.Index].Text, f, new Rectangle(body.Left, body.Top, body.Width, body.Height - 6), fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }
}
