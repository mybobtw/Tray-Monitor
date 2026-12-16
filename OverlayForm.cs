using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TrayMonitor
{
    // 位置確定時的快照；由 UI 執行緒寫回正式設定
    internal sealed class PositionEventArgs : EventArgs
    {
        public int X, Y, ScreenLeft, ScreenTop, ScreenWidth, ScreenHeight;

        public void ApplyTo(AppConfig c)
        {
            c.X = X; c.Y = Y; c.HasPosition = true;
            c.ScreenLeft = ScreenLeft; c.ScreenTop = ScreenTop;
            c.ScreenWidth = ScreenWidth; c.ScreenHeight = ScreenHeight;
        }
    }

    // 桌面懸浮顯示視窗：無邊框、逐點透明（Layered Window）、貼在桌布之上且位於所有視窗之下
    internal sealed class OverlayForm : Form
    {
        private AppConfig cfg;
        private bool locked;
        // 每列兩欄：[0] 標籤（含冒號，可為空）、[1] 內容；標籤欄寬度統一以對齊內容
        private readonly List<string[]> lines = new List<string[]>();

        private bool hover; // 滑鼠移入（僅未鎖定時）

        private bool dragging;
        private Point dragStartCursor;
        private Point dragStartLocation;

        // 位置改變中（拖曳 / 九宮格 / 座標套用）
        public event EventHandler PositionChanging;
        // 位置確定（放開滑鼠、九宮格歸位、螢幕變更自動拉回）
        public event EventHandler<PositionEventArgs> PositionCommitted;
        // 在卡片上按滑鼠右鍵（由 TrayApp 顯示與系統匣相同的選單）
        public event EventHandler ContextRequested;

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Cursor = Cursors.SizeAll;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            deviceTimer.Interval = 1000;
            deviceTimer.Tick += delegate
            {
                RefreshContent();
                // 磁碟區掛載 / 卸載有時延遲才完成，連續再更新兩次
                if (++devicePass < 3) deviceTimer.Start(); else deviceTimer.Stop();
            };
        }

        private readonly Timer deviceTimer = new Timer();
        private int devicePass;

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
                if (locked) cp.ExStyle |= NativeMethods.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                // 點擊時不啟動視窗，維持在最底層
                m.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
                return;
            }
            if (m.Msg == NativeMethods.WM_DEVICECHANGE)
            {
                int ev = (int)m.WParam;
                if (ev == NativeMethods.DBT_DEVICEARRIVAL || ev == NativeMethods.DBT_DEVICEREMOVECOMPLETE ||
                    ev == NativeMethods.DBT_DEVNODES_CHANGED)
                {
                    // 接上 / 移除外接碟：立即重新整理磁碟清單
                    devicePass = 0;
                    deviceTimer.Stop();
                    deviceTimer.Start();
                }
            }
            if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                // 視窗移到不同縮放比例的螢幕：不採用系統建議的尺寸，改以新 DPI 重新繪製
                m.Result = IntPtr.Zero;
                if (cfg != null) BeginInvoke(new MethodInvoker(delegate { Render(); }));
                return;
            }
            if (m.Msg == NativeMethods.WM_WINDOWPOSCHANGING)
            {
                // 任何位置 / 層級變更一律強制改為 HWND_BOTTOM 且不激活
                NativeMethods.WINDOWPOS wp = (NativeMethods.WINDOWPOS)Marshal.PtrToStructure(
                    m.LParam, typeof(NativeMethods.WINDOWPOS));
                wp.hwndInsertAfter = NativeMethods.HWND_BOTTOM;
                wp.flags &= ~NativeMethods.SWP_NOZORDER;
                wp.flags |= NativeMethods.SWP_NOACTIVATE;
                Marshal.StructureToPtr(wp, m.LParam, false);
            }
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            base.Dispose(disposing);
        }

        // ---------- 設定套用 ----------

        // 本視窗在獨立執行緒（每螢幕 DPI 感知）上執行；外部呼叫的公開方法一律切換到本執行緒
        public void ApplyConfig(AppConfig c)
        {
            if (InvokeRequired) { Invoke(new MethodInvoker(delegate { ApplyConfig(c); })); return; }
            cfg = c.Clone(); // 私有副本：本執行緒只讀寫自己的設定，不與 UI 執行緒共用物件
            SetLocked(cfg.Locked);
            BuildLines();
            Render();
            if (!c.HasPosition) MoveToDefault();
            else
            {
                ApplySavedPosition();
                // 舊設定檔尚無螢幕記錄：只補記錄，位置不變
                if (c.ScreenWidth == 0 && RectOnScreens(Bounds)) Commit();
            }
        }

        public void RefreshContent()
        {
            if (InvokeRequired) { BeginInvoke(new MethodInvoker(RefreshContent)); return; }
            if (cfg == null) return;
            BuildLines();
            Render();
        }

        public void SetLocked(bool value)
        {
            if (InvokeRequired) { Invoke(new MethodInvoker(delegate { SetLocked(value); })); return; }
            locked = value;
            if (value) hover = false;
            Cursor = value ? Cursors.Default : Cursors.SizeAll;
            if (IsHandleCreated)
            {
                int ex = NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_EXSTYLE);
                if (value) ex |= NativeMethods.WS_EX_TRANSPARENT;
                else ex &= ~NativeMethods.WS_EX_TRANSPARENT;
                NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_EXSTYLE, ex);
            }
        }

        public void SetOverlayVisible(bool visible)
        {
            if (InvokeRequired) { Invoke(new MethodInvoker(delegate { SetOverlayVisible(visible); })); return; }
            if (visible)
            {
                Render();
                if (!Visible) Show();
                SendToBottom();
            }
            else if (Visible)
            {
                Hide();
            }
        }

        private void BuildLines()
        {
            lines.Clear();
            foreach (CustomItem it in cfg.Items)
            {
                if (!it.Enabled) continue;
                string label = it.Label ?? "";
                string src = string.IsNullOrEmpty(it.Source) ? SysInfo.Custom : it.Source;
                if (src == SysInfo.Custom)
                {
                    string text = it.Text ?? "";
                    if (label.Length == 0 && text.Length == 0) continue;
                    lines.Add(new string[] { label, text, "custom" });
                }
                else if (src == SysInfo.Dept)
                {
                    string d = it.Text ?? "";
                    lines.Add(new string[] { label, d.Length == 0 ? "（未設定）" : d, "custom" });
                }
                else if (src == "hdd")
                {
                    // 每顆固定硬碟一列：標籤後面加上磁碟代號
                    foreach (string[] d in SysInfo.Disks())
                        lines.Add(new string[] { label + " " + d[0].TrimEnd(':'), d[1], "custom" });
                }
                else if (src == "gpu")
                {
                    // 每張顯示卡一列；多張時標籤後面加上序號
                    List<string> gs = SysInfo.Gpus();
                    if (gs.Count == 0) lines.Add(new string[] { label, "（找不到顯示卡）", "custom" });
                    for (int i = 0; i < gs.Count; i++)
                        lines.Add(new string[] { gs.Count > 1 ? label + " " + (i + 1) : label, gs[i], "custom" });
                }
                else if (src == "ip")
                {
                    string ip = NetInfo.GetIPv4();
                    lines.Add(new string[] { label, ip ?? NetInfo.NoNetwork, ip == null ? "ipoff" : "ip" });
                }
                else lines.Add(new string[] { label, SysInfo.Get(src), src == "host" ? "host" : "custom" });
            }
            if (lines.Count == 0) lines.Add(new string[] { "", "（未選擇任何顯示項目）", "custom" });
        }

        // ---------- 繪製（逐點 Alpha） ----------

        private static readonly Color AccentColor = ColorTranslator.FromHtml("#3B82F6"); // 左側色條：亮藍
        private static readonly Color LabelColor = ColorTranslator.FromHtml("#94A3B8");  // 標籤：淺灰
        private static readonly Color IpColor = ColorTranslator.FromHtml("#38BDF8");     // IP：亮青
        private static readonly Color OnlineColor = ColorTranslator.FromHtml("#22C55E"); // 連線中：綠
        private static readonly Color OfflineColor = ColorTranslator.FromHtml("#EF4444"); // 未連線：紅

        private void Render()
        {
            if (cfg == null) return;
            if (!IsHandleCreated) { IntPtr h = Handle; }

            float dpi = CurrentDpi();
            float s = dpi / 96f;
            float basePx = cfg.FontSize * s;                // 所有列統一大小（單位 px，預設 18）
            int pad = (int)Math.Round(basePx * 0.9);
            int gap = (int)Math.Round(basePx * 0.35);
            int barW = (int)Math.Round(4 * s);                 // 左側色條 4px
            float dotD = 8 * s;                                // 狀態燈 8px
            float dotGap = 8 * s;
            float labelGap = basePx * 0.35f;

            using (Font fHost = new Font(cfg.FontName, basePx, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font fLabel = new Font(cfg.FontName, basePx, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Font fVal = new Font(cfg.FontName, basePx, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Font fIp = new Font(cfg.FontName, basePx, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;

                float nameW = 0f, colonW = 0f, maxW = 0f;
                float[] rowH = new float[lines.Count];
                float[] rowTot = new float[lines.Count];
                using (Bitmap tmp = new Bitmap(1, 1))
                using (Graphics mg = Graphics.FromImage(tmp))
                {
                    mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    foreach (string[] l in lines)
                    {
                        if (l[0].Length == 0) continue;
                        float lw = Sum(CharWidths(mg, fLabel, sf, l[0]));
                        if (lw > nameW) nameW = lw;
                    }
                    colonW = mg.MeasureString("：", fLabel, 10000, sf).Width;

                    for (int i = 0; i < lines.Count; i++)
                    {
                        string[] l = lines[i];
                        Font vf = FontFor(l[2], fHost, fIp, fVal);
                        rowH[i] = Math.Max(vf.GetHeight(mg), l[0].Length > 0 ? fLabel.GetHeight(mg) : 0f);
                        float vw = mg.MeasureString(l[1], vf, 10000, sf).Width;
                        float total = (l[0].Length > 0 ? nameW + colonW + labelGap : 0f)
                                    + (l[2] == "ip" || l[2] == "ipoff" ? dotD + dotGap : 0f) + vw;
                        rowTot[i] = total;
                        if (total > maxW) maxW = total;
                    }
                }

                float sumH = 0f;
                foreach (float rh in rowH) sumH += rh;
                int w = barW + pad * 2 + (int)Math.Ceiling(maxW) + 2;
                int h2 = (int)Math.Ceiling(sumH + gap * (lines.Count - 1)) + pad * 2;

                // 右上角 Logo：保持比例縮放到最大邊長；寬度不夠時加寬卡片，避免蓋到文字
                Image logo = GetLogo();
                int logoW = 0, logoH = 0;
                if (logo != null)
                {
                    float k = (cfg.LogoSize * s) / Math.Max(logo.Width, logo.Height);
                    logoW = Math.Max(1, (int)Math.Round(logo.Width * k));
                    logoH = Math.Max(1, (int)Math.Round(logo.Height * k));
                    float yy = pad;
                    for (int i = 0; i < lines.Count; i++)
                    {
                        if (yy < pad + logoH)
                        {
                            int need = barW + pad + (int)Math.Ceiling(rowTot[i]) + gap * 2 + logoW + pad;
                            if (need > w) w = need;
                        }
                        yy += rowH[i] + gap;
                    }
                    if (h2 < logoH + pad * 2) h2 = logoH + pad * 2;
                }

                using (Bitmap bmp = new Bitmap(w, h2, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    g.Clear(Color.Transparent);

                    // 卡片底框：未啟用時仍填入 Alpha=1 的近乎全透明像素，讓整塊區域都可被滑鼠拖曳
                    Color box = Color.FromArgb(cfg.BoxColor);
                    int alpha = cfg.BoxEnabled ? (int)Math.Round(cfg.BoxOpacity * 255 / 100.0) : 1;
                    if (cfg.BoxEnabled && alpha < 1) alpha = 1;
                    using (GraphicsPath path = RoundedRect(new Rectangle(0, 0, w - 1, h2 - 1), cfg.BoxEnabled ? (int)Math.Round(10 * s) : 0))
                    using (SolidBrush bb = new SolidBrush(Color.FromArgb(alpha, box.R, box.G, box.B)))
                    {
                        g.FillPath(bb, path);
                        if (cfg.BoxEnabled)
                        {
                            // 左側 4px 亮藍色裝飾色條（裁切成卡片圓角）
                            g.SetClip(path);
                            using (SolidBrush ab = new SolidBrush(AccentColor))
                                g.FillRectangle(ab, 0, 0, barW, h2);
                            g.ResetClip();
                            // 1px 半透明白框，模擬微玻璃邊緣；滑鼠移入且未鎖定時微幅提亮
                            using (Pen bp = new Pen(Color.FromArgb(hover ? 130 : 46, 255, 255, 255), 1f))
                                g.DrawPath(bp, path);
                        }
                    }

                    Color tc = Color.FromArgb(255, Color.FromArgb(cfg.TextColor));
                    int off = Math.Max(1, (int)Math.Round(basePx / 16f));
                    float x0 = barW + pad;
                    using (SolidBrush shadow = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                    using (SolidBrush labelB = new SolidBrush(LabelColor))
                    using (SolidBrush textB = new SolidBrush(tc))
                    using (SolidBrush ipB = new SolidBrush(IpColor))
                    {
                        float y = pad;
                        for (int i = 0; i < lines.Count; i++)
                        {
                            string[] l = lines[i];
                            Font vf = FontFor(l[2], fHost, fIp, fVal);
                            Brush vb = (l[2] == "ip" || l[2] == "ipoff") ? (Brush)ipB : textB;
                            float vh = vf.GetHeight(g);
                            float vy = y + (rowH[i] - vh) / 2f;
                            float vx = x0;

                            if (l[0].Length > 0)
                            {
                                float lh = fLabel.GetHeight(g);
                                float ly = y + (rowH[i] - lh) / 2f;
                                if (!cfg.BoxEnabled && cfg.Shadow) DrawLabel(g, fLabel, sf, shadow, l[0], x0 + off, ly + off, nameW);
                                DrawLabel(g, fLabel, sf, labelB, l[0], x0, ly, nameW);
                                vx = x0 + nameW + colonW + labelGap;
                            }
                            if (l[2] == "ip" || l[2] == "ipoff")
                            {
                                using (SolidBrush db = new SolidBrush(l[2] == "ip" ? OnlineColor : OfflineColor))
                                    g.FillEllipse(db, vx, y + (rowH[i] - dotD) / 2f, dotD, dotD);
                                vx += dotD + dotGap;
                            }
                            if (cfg.Shadow && !cfg.BoxEnabled) g.DrawString(l[1], vf, shadow, vx + off, vy + off, sf);
                            g.DrawString(l[1], vf, vb, vx, vy, sf);
                            y += rowH[i] + gap;
                        }
                    }

                    if (logo != null)
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(logo, new Rectangle(w - pad - logoW, pad, logoW, logoH));
                    }

                    PushBitmap(bmp);
                }
            }
            SendToBottom();
        }

        // ---------- Logo 圖片（快取；路徑或檔案變動時重新載入） ----------
        private Image logoImg;
        private string logoKey;

        private Image GetLogo()
        {
            if (cfg == null || !cfg.ShowLogo || string.IsNullOrEmpty(cfg.LogoPath)) return null;
            string path = cfg.LogoPath;
            try
            {
                if (!System.IO.Path.IsPathRooted(path))
                    path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);
                if (!System.IO.File.Exists(path)) return null;
                string key = path + "|" + System.IO.File.GetLastWriteTimeUtc(path).Ticks;
                if (key != logoKey)
                {
                    if (logoImg != null) { logoImg.Dispose(); logoImg = null; }
                    byte[] data = System.IO.File.ReadAllBytes(path); // 不鎖住檔案
                    using (System.IO.MemoryStream ms = new System.IO.MemoryStream(data))
                    using (Image tmp = Image.FromStream(ms))
                        logoImg = new Bitmap(tmp);
                    logoKey = key;
                }
                return logoImg;
            }
            catch { logoKey = null; return null; }
        }

        // 本視窗目前所在螢幕的 DPI（Windows 10 1607 以上）；無法取得時退回系統 DPI
        private float CurrentDpi()
        {
            try
            {
                uint d = NativeMethods.GetDpiForWindow(Handle);
                if (d >= 48) return d;
            }
            catch { }
            using (Graphics sg = Graphics.FromHwnd(IntPtr.Zero)) { return sg.DpiX; }
        }

        private static Font FontFor(string kind, Font host, Font ip, Font val)
        {
            if (kind == "host") return host;
            if (kind == "ip" || kind == "ipoff") return ip;
            return val;
        }


        // 將標籤切成可分散的單位：連續的英數字視為一個單位，每個中文字各自一個，空白捨去（由分散對齊補距）
        private static List<string> Tokens(string s)
        {
            List<string> t = new List<string>();
            System.Text.StringBuilder cur = new System.Text.StringBuilder();
            foreach (char c in s)
            {
                if (c < 128 && !char.IsWhiteSpace(c)) { cur.Append(c); continue; }
                if (cur.Length > 0) { t.Add(cur.ToString()); cur.Length = 0; }
                if (!char.IsWhiteSpace(c)) t.Add(c.ToString());
            }
            if (cur.Length > 0) t.Add(cur.ToString());
            return t;
        }

        private static float[] CharWidths(Graphics g, Font f, StringFormat sf, string s)
        {
            List<string> t = Tokens(s);
            float[] w = new float[t.Count];
            for (int i = 0; i < t.Count; i++)
                w[i] = g.MeasureString(t[i], f, 10000, sf).Width;
            return w;
        }

        private static float Sum(float[] a)
        {
            float t = 0f;
            foreach (float v in a) t += v;
            return t;
        }

        // 標籤分散對齊：字與字之間補距，使左右兩端與最寬的標籤一致，再於欄尾畫冒號
        private static void DrawLabel(Graphics g, Font f, StringFormat sf, Brush b,
            string name, float x, float y, float nameW)
        {
            List<string> tk = Tokens(name);
            float[] cw = CharWidths(g, f, sf, name);
            float extra = tk.Count > 1 ? (nameW - Sum(cw)) / (tk.Count - 1) : 0f;
            float cx = x;
            for (int i = 0; i < tk.Count; i++)
            {
                g.DrawString(tk[i], f, b, cx, y, sf);
                cx += cw[i] + extra;
            }
            g.DrawString("：", f, b, x + nameW, y, sf);
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            if (radius <= 0)
            {
                p.AddRectangle(r);
                return p;
            }
            int d = radius * 2;
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void PushBitmap(Bitmap bmp)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero;
            IntPtr oldBmp = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                oldBmp = NativeMethods.SelectObject(memDc, hBmp);

                NativeMethods.SIZE size = new NativeMethods.SIZE(bmp.Width, bmp.Height);
                NativeMethods.POINT src = new NativeMethods.POINT(0, 0);
                NativeMethods.POINT dst = new NativeMethods.POINT(Left, Top);
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.BlendOp = NativeMethods.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

                NativeMethods.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size,
                    memDc, ref src, 0, ref blend, NativeMethods.ULW_ALPHA);
            }
            finally
            {
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(memDc, oldBmp);
                    NativeMethods.DeleteObject(hBmp);
                }
                NativeMethods.DeleteDC(memDc);
            }
            // 讓表單尺寸與點陣圖一致（位置不變）
            if (Width != bmp.Width || Height != bmp.Height)
            {
                SetBounds(Left, Top, bmp.Width, bmp.Height, BoundsSpecified.Size);
                // 首次建立視窗時尺寸可能尚未生效，再以 Win32 直接設定並同步
                if (Width != bmp.Width || Height != bmp.Height)
                {
                    // SetWindowPos 會同步送出 WM_WINDOWPOSCHANGED，Width/Height 隨即更新，不需 DoEvents（避免重入）
                    NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_BOTTOM, 0, 0, bmp.Width, bmp.Height,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOACTIVATE);
                }
            }
        }

        private void SendToBottom()
        {
            if (!IsHandleCreated) return;
            NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        // ---------- 拖曳 ----------

        // 微互動：移入時提亮邊框（游標已為移動十字），移出後恢復
        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!locked && !hover) { hover = true; Render(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover && !dragging) { hover = false; Render(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && !locked)
            {
                dragging = true;
                dragStartCursor = Cursor.Position;
                dragStartLocation = Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                Point c = Cursor.Position;
                Location = new Point(dragStartLocation.X + c.X - dragStartCursor.X,
                                     dragStartLocation.Y + c.Y - dragStartCursor.Y);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right && ContextRequested != null) ContextRequested(this, EventArgs.Empty);
            if (dragging && e.Button == MouseButtons.Left)
            {
                dragging = false;
                if (!ClientRectangle.Contains(PointToClient(Cursor.Position)) && hover) { hover = false; Render(); }
                SendToBottom();
                Commit();
            }
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (PositionChanging != null) PositionChanging(this, EventArgs.Empty);
        }

        private void Commit()
        {
            PositionEventArgs a = new PositionEventArgs();
            a.X = Left;
            a.Y = Top;
            // 記錄儲存位置時的螢幕範圍，解析度改變時據此換算
            Rectangle vs = SystemInformation.VirtualScreen;
            a.ScreenLeft = vs.Left;
            a.ScreenTop = vs.Top;
            a.ScreenWidth = vs.Width;
            a.ScreenHeight = vs.Height;
            if (cfg != null) a.ApplyTo(cfg);
            if (PositionCommitted != null) PositionCommitted(this, a);
        }

        // ---------- 位置 / 螢幕邊界 ----------
        // 原則：cfg.X / cfg.Y 只代表「使用者決定的位置」，只有拖曳、九宮格、座標套用才會改寫（Commit）。
        // 螢幕變動（暫時拔掉螢幕、解析度改變）造成的位置調整只影響目前顯示，不會寫回設定，
        // 因此螢幕恢復後會回到原本的位置。

        // 九宮格快速歸位（row、col：0 ~ 2），以目前所在螢幕的工作區為準
        public void MoveToGrid(int row, int col)
        {
            if (InvokeRequired) { Invoke(new MethodInvoker(delegate { MoveToGrid(row, col); })); return; }
            const int margin = 20;
            Rectangle wa = Screen.FromRectangle(Bounds).WorkingArea;
            int x = col == 0 ? wa.Left + margin
                  : col == 1 ? wa.Left + (wa.Width - Width) / 2
                  : wa.Right - Width - margin;
            int y = row == 0 ? wa.Top + margin
                  : row == 1 ? wa.Top + (wa.Height - Height) / 2
                  : wa.Bottom - Height - margin;
            Location = new Point(x, y);
            SendToBottom();
            Commit();
        }

        // 預設位置：主螢幕右上角
        public void MoveToDefault()
        {
            if (InvokeRequired) { Invoke(new MethodInvoker(MoveToDefault)); return; }
            ShowAtDefault();
            Commit();
        }

        private void ShowAtDefault()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 20, wa.Top + 20);
            SendToBottom();
        }

        // 目前虛擬螢幕範圍（以本視窗的 DPI 感知模式計算，與儲存的座標同一座標系）
        public Rectangle CurrentVirtualScreen()
        {
            if (InvokeRequired) return (Rectangle)Invoke(new Func<Rectangle>(CurrentVirtualScreen));
            return SystemInformation.VirtualScreen;
        }

        // 檢查目前位置是否仍在有效螢幕範圍內；超出則暫時拉回主螢幕右上角（不寫回設定）
        private void EnsureOnScreen()
        {
            Rectangle r = Bounds;
            foreach (Screen s in Screen.AllScreens)
            {
                Rectangle i = Rectangle.Intersect(s.Bounds, r);
                if (i.Width >= Math.Min(40, r.Width) && i.Height >= Math.Min(20, r.Height)) return;
            }
            ShowAtDefault();
        }

        // 矩形的四個角是否都落在某個螢幕內（跨螢幕擺放時各角可在不同螢幕）
        private static bool RectOnScreens(Rectangle r)
        {
            Point[] pts = new Point[]
            {
                new Point(r.Left, r.Top), new Point(r.Right - 1, r.Top),
                new Point(r.Left, r.Bottom - 1), new Point(r.Right - 1, r.Bottom - 1)
            };
            foreach (Point p in pts)
            {
                bool ok = false;
                foreach (Screen s in Screen.AllScreens)
                    if (s.Bounds.Contains(p)) { ok = true; break; }
                if (!ok) return false;
            }
            return true;
        }

        // 依儲存的位置擺放：
        // 1. 儲存的位置在目前螢幕上完全可見 → 原位（螢幕接回來時即還原）。
        // 2. 否則依儲存時的螢幕範圍，以距最近邊緣的距離等比換算，並限制在畫面內。
        // 以上都只改變目前顯示，不寫回設定。
        private void ApplySavedPosition()
        {
            Point saved = new Point(cfg.X, cfg.Y);
            if (RectOnScreens(new Rectangle(saved, Size)))
            {
                Location = saved;
                SendToBottom();
                return;
            }

            Rectangle vs = SystemInformation.VirtualScreen;
            if (cfg.ScreenWidth > 0 && cfg.ScreenHeight > 0)
            {
                double fx = (double)vs.Width / cfg.ScreenWidth;
                double fy = (double)vs.Height / cfg.ScreenHeight;

                double leftM = cfg.X - cfg.ScreenLeft;
                double rightM = (cfg.ScreenLeft + cfg.ScreenWidth) - (cfg.X + Width);
                int x = rightM < leftM
                    ? vs.Right - Width - (int)Math.Round(rightM * fx)
                    : vs.Left + (int)Math.Round(leftM * fx);

                double topM = cfg.Y - cfg.ScreenTop;
                double botM = (cfg.ScreenTop + cfg.ScreenHeight) - (cfg.Y + Height);
                int y = botM < topM
                    ? vs.Bottom - Height - (int)Math.Round(botM * fy)
                    : vs.Top + (int)Math.Round(topM * fy);
                Location = new Point(x, y);
            }
            ClampIntoScreen();
            EnsureOnScreen();
            SendToBottom();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (!IsHandleCreated) return;
            BeginInvoke(new MethodInvoker(delegate
            {
                if (cfg == null || !cfg.HasPosition) return;
                Render();               // 以新的 DPI 重新繪製文字
                ApplySavedPosition();   // 不寫回設定
            }));
        }

        // 讓整個方塊落在其所在螢幕的範圍內
        private bool ClampIntoScreen()
        {
            Rectangle b = Screen.FromRectangle(Bounds).Bounds;
            int x = Math.Max(b.Left, Math.Min(Left, b.Right - Width));
            int y = Math.Max(b.Top, Math.Min(Top, b.Bottom - Height));
            if (x == Left && y == Top) return false;
            Location = new Point(x, y);
            return true;
        }
    }
}
