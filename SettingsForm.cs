using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TrayMonitor
{
    internal sealed class SettingsForm : Form
    {
        private readonly TrayApp app;
        private AppConfig work;
        private bool syncing;
        private int tick;

        private Label lblIp, lblTime;
        private Timer clock;

        // 顯示項目
                private DataGridView grid;
        private NumericUpDown nudRefresh;

        // 位置
        private NumericUpDown nudX, nudY;
        private ToggleSwitch togLock;

        // 外觀
        private ComboBox cboFont;
        private NumericUpDown nudSize;
        private Panel swText, swBox;
        private Label hexText, hexBox;
        private ToggleSwitch togShadow, togBox;
        private ToggleSwitch togLogo;
        private TextBox txtLogo;
        private NumericUpDown nudLogo;
        private TrackBar tbOpacity;
        private Label lblOpacity;

        // 執行環境
        private DataGridView gridEnv;
        private List<EnvItem> envItems = new List<EnvItem>();

        public SettingsForm(TrayApp app)
        {
            this.app = app;
            work = app.Config.Clone();

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Ui.BaseFont();
            BackColor = Theme.WindowBack;
            Text = "桌面資訊顯示 - 設定";
            Icon = Ui.AppIcon(SystemInformation.IconSize);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(920, 760);
            // 還原上次的位置（標題列仍在某個螢幕內才採用，否則置中）
            if (app.Config.HasWinPos)
            {
                Point probe = new Point(app.Config.WinX + 100, app.Config.WinY + 10);
                foreach (Screen sc in Screen.AllScreens)
                    if (sc.WorkingArea.Contains(probe))
                    {
                        StartPosition = FormStartPosition.Manual;
                        Location = new Point(app.Config.WinX, app.Config.WinY);
                        break;
                    }
            }

            ColorTabControl tabs = new ColorTabControl();
            tabs.TabColors = new Color[] {
                ColorTranslator.FromHtml("#2563EB"),  // 顯示項目：藍
                ColorTranslator.FromHtml("#0D9488"),  // 螢幕位置：青綠
                ColorTranslator.FromHtml("#7C3AED"),  // 外觀樣式：紫
                ColorTranslator.FromHtml("#EA580C") }; // 執行環境：橘
            tabs.Dock = DockStyle.Fill;
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.ItemSize = new Size(130, 38);
            tabs.Padding = new Point(16, 7);
            tabs.TabPages.Add(BuildItemsTab());
            tabs.TabPages.Add(BuildPositionTab());
            tabs.TabPages.Add(BuildAppearanceTab());
            tabs.TabPages.Add(BuildEnvTab());
            Controls.Add(tabs);

            Controls.Add(BuildButtonBar());
            Controls.Add(BuildBanner());

            LoadFromWork();
            UpdateInfo(true);

            clock = new Timer();
            clock.Interval = 1000;
            clock.Tick += delegate { UpdateInfo(false); };
            clock.Start();

            app.Overlay.PositionChanging += OnOverlayMoved;
            FormClosed += delegate
            {
                clock.Stop();
                clock.Dispose();
                app.Overlay.PositionChanging -= OnOverlayMoved;
                app.SaveSettingsWindowPos(Location);
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.RoundWindow(Handle); // Windows 11 原生圓角
        }

        // ---------- 頂部深色狀態橫幅（IP 與民國時間） ----------

        private Control BuildBanner()
        {
            TableLayoutPanel p = new TableLayoutPanel();
            p.Dock = DockStyle.Top;
            p.AutoSize = true;
            p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            p.ColumnCount = 2;
            p.RowCount = 1;
            p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            p.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            p.Padding = new Padding(20, 12, 20, 12);
            p.BackColor = Theme.Banner;

            lblIp = new Label();
            lblIp.AutoSize = true;
            lblIp.ForeColor = Color.White;
            lblIp.Font = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold);
            lblIp.Margin = new Padding(0);
            lblIp.Anchor = AnchorStyles.Left;
            lblTime = new Label();
            lblTime.AutoSize = true;
            lblTime.ForeColor = Color.White;
            lblTime.Font = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold);
            lblTime.Margin = new Padding(0);
            lblTime.Anchor = AnchorStyles.Right;
            p.Controls.Add(lblIp, 0, 0);
            p.Controls.Add(lblTime, 1, 0);
            return p;
        }

        private void UpdateInfo(bool force)
        {
            if (force || tick % 5 == 0)
                lblIp.Text = "電腦 IP (IPv4)：" + NetInfo.GetIPv4OrNone();
            tick++;
            lblTime.Text = "現在時間：" + Ui.RocNow();
        }

        // ---------- 下方按鈕列 ----------

        private Control BuildButtonBar()
        {
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.AutoSize = true;
            bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Padding = new Padding(10, 8, 10, 10);
            bar.BackColor = Theme.WindowBack;

            Button cancel = Ui.MakeButton("取消", Ui.GrayColor);
            Button reset = Ui.MakeButton("還原預設值", Ui.GrayColor);
            Button save = Ui.MakeButton("儲存並套用", Ui.SaveColor);
            save.MinimumSize = new Size(155, 38);
            reset.MinimumSize = new Size(130, 38);
            cancel.Click += delegate { Close(); };
            reset.Click += OnReset;
            save.Click += OnSave;
            bar.Controls.Add(cancel);
            bar.Controls.Add(reset);
            bar.Controls.Add(save);
            CancelButton = cancel;
            return bar;
        }

        // ---------- 共用版面工具 ----------

        private static TabPage NewPage(string title)
        {
            TabPage page = new TabPage(title);
            page.UseVisualStyleBackColor = false;
            page.BackColor = Theme.WindowBack;
            page.Padding = new Padding(12);
            return page;
        }

        // 直向堆疊：每個卡片佔滿一列的寬度、高度依內容
        private static TableLayoutPanel Stack()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 1;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            t.AutoScroll = true;
            t.BackColor = Theme.WindowBack;
            return t;
        }

        private static void StackAdd(TableLayoutPanel t, Control c, bool fill)
        {
            t.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100F) : new RowStyle(SizeType.AutoSize));
            c.Dock = DockStyle.Fill;
            t.Controls.Add(c, 0, t.RowCount);
            t.RowCount++;
        }

        private static CardPanel NewCard(string title, Control inner, bool autoSize)
        {
            CardPanel c = new CardPanel();
            c.Title = title;
            if (autoSize)
            {
                c.AutoSize = true;
                c.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            }
            inner.Dock = DockStyle.Fill;
            c.Controls.Add(inner);
            return c;
        }

        private static FlowLayoutPanel Column()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.FlowDirection = FlowDirection.TopDown;
            f.WrapContents = false;
            f.AutoSize = true;
            f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            f.BackColor = Color.White;
            return f;
        }

        private static FlowLayoutPanel Row()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.AutoSize = true;
            f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            f.WrapContents = false;
            f.BackColor = Color.White;
            return f;
        }

        private static Label Note(string text)
        {
            Label l = Ui.MakeLabel(text);
            l.ForeColor = Theme.TextMuted;
            l.MaximumSize = new Size(800, 0);
            return l;
        }

        private static ToggleSwitch NewToggle(string text)
        {
            ToggleSwitch t = new ToggleSwitch();
            t.Text = text;
            t.BackColor = Color.White;
            return t;
        }

        private static NumericUpDown MakeNud(int min, int max, int width)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Width = (int)(width * 1.3);
            n.Margin = new Padding(4, 6, 4, 4);
            return n;
        }

        private static void SetNud(NumericUpDown n, int v)
        {
            decimal d = Math.Max(n.Minimum, Math.Min(n.Maximum, v));
            if (n.Value != d) n.Value = d;
        }

        // ---------- 分頁一：顯示項目 ----------

        private TabPage BuildItemsTab()
        {
            TabPage page = NewPage("顯示項目");

            // 卡片 1：內建項目與重新整理
            nudRefresh = MakeNud(5, 3600, 90);
            FlowLayoutPanel refresh = Row();
            refresh.Controls.Add(Ui.MakeLabel("自動重新整理間隔："));
            refresh.Controls.Add(nudRefresh);
            refresh.Controls.Add(Ui.MakeLabel("秒（5 ~ 3600）"));
            FlowLayoutPanel c1 = Column();
            c1.Controls.Add(refresh);
            CardPanel card1 = NewCard("更新設定", c1, true);

            // 卡片 2：自訂項目表格 + 新增 / 修改 / 刪除
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            Theme.StyleGrid(grid);
            DataGridViewCheckBoxColumn cEn = new DataGridViewCheckBoxColumn();
            cEn.HeaderText = "顯示";
            cEn.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            cEn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            cEn.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            cEn.HeaderCell.Style.Padding = new Padding(0);
            cEn.Width = (int)Math.Round(100 * Theme.Scale);
            DataGridViewTextBoxColumn cLabel = new DataGridViewTextBoxColumn();
            cLabel.HeaderText = "標籤名稱";
            cLabel.ReadOnly = true;
            cLabel.FillWeight = 10;
            cLabel.MinimumWidth = (int)Math.Round(150 * Theme.Scale);
            DataGridViewTextBoxColumn cText = new DataGridViewTextBoxColumn();
            cText.HeaderText = "顯示內容";
            cText.ReadOnly = true;
            cText.FillWeight = 90;
            cText.MinimumWidth = (int)Math.Round(240 * Theme.Scale);
            cText.DefaultCellStyle.WrapMode = DataGridViewTriState.True; // 長內容（如 CPU 名稱）自動換行，不截斷
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.RowTemplate.MinimumHeight = (int)Math.Round(40 * Theme.Scale);
            grid.Columns.Add(cEn);
            grid.Columns.Add(cLabel);
            grid.Columns.Add(cText);
            grid.CellContentClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                CustomItem ci = grid.Rows[e.RowIndex].Tag as CustomItem;
                if (ci != null) ci.Enabled = Convert.ToBoolean(grid.Rows[e.RowIndex].Cells[0].Value);
            };
            EnableRowDrag();
            grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex != 0) EditSelected();
            };

            Button add = Ui.MakeButton("新增", Ui.AddColor);
            Button edit = Ui.MakeButton("修改", Ui.EditColor);
            Button del = Ui.MakeButton("刪除", Ui.DeleteColor);
            add.Click += delegate { AddItem(); };
            edit.Click += delegate { EditSelected(); };
            del.Click += delegate { DeleteSelected(); };
            Button up = Ui.MakeButton("▲ 上移", Ui.GridColor);
            Button down = Ui.MakeButton("▼ 下移", Ui.GridColor);
            up.Click += delegate { MoveSelected(-1); };
            down.Click += delegate { MoveSelected(1); };
            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.AutoSize = true;
            btns.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btns.Dock = DockStyle.Fill;
            btns.BackColor = Color.White;
            btns.Controls.Add(add);
            btns.Controls.Add(edit);
            btns.Controls.Add(del);
            btns.Controls.Add(up);
            btns.Controls.Add(down);

            TableLayoutPanel inner = new TableLayoutPanel();
            inner.ColumnCount = 1;
            inner.RowCount = 2;
            inner.BackColor = Color.White;
            inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            inner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            inner.Controls.Add(grid, 0, 0);
            inner.Controls.Add(btns, 0, 1);
            CardPanel card2 = NewCard("顯示項目（下拉選擇資料或自訂文字；可拖曳列調整順序）", inner, false);

            TableLayoutPanel st = Stack();
            st.AutoScroll = false;
            StackAdd(st, card1, false);
            StackAdd(st, card2, true);
            page.Controls.Add(st);
            return page;
        }

        private void FillGrid()
        {
            syncing = true;
            grid.Rows.Clear();
            foreach (CustomItem ci in work.Items)
            {
                int i = grid.Rows.Add(ci.Enabled, ci.Label ?? "", SysInfo.IsEditable(SysInfo.Find(ci.Source).Key) ? (ci.Text ?? "") : "（自動）" + SysInfo.Get(ci.Source));
                grid.Rows[i].Tag = ci;
            }
            grid.ClearSelection();
            syncing = false;
        }

        private CustomItem SelectedCustom(string actionName)
        {
            if (grid.SelectedRows.Count == 0)
            {
                MessageBox.Show(this, "請先在清單中選擇要" + actionName + "的項目。", "提醒",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }
            return grid.SelectedRows[0].Tag as CustomItem;
        }

        // 清單中已使用的資料來源（排除指定項目本身）
        private HashSet<string> UsedSources(CustomItem except)
        {
            HashSet<string> used = new HashSet<string>();
            foreach (CustomItem it in work.Items)
                if (it != except && !string.IsNullOrEmpty(it.Source)) used.Add(it.Source);
            return used;
        }

        private void AddItem()
        {
            using (ItemDialog dlg = new ItemDialog(false, SysInfo.Custom, "", "", UsedSources(null), work.Departments))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                work.Items.Add(new CustomItem(dlg.ItemSource, dlg.ItemLabel, dlg.ItemText));
                FillGrid();
                SelectRow(grid.Rows.Count - 1);
            }
        }

        private void EditSelected()
        {
            CustomItem ci = SelectedCustom("修改");
            if (ci == null) return;
            int idx = work.Items.IndexOf(ci);
            using (ItemDialog dlg = new ItemDialog(true, ci.Source, ci.Label, ci.Text, UsedSources(ci), work.Departments))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                ci.Source = dlg.ItemSource;
                ci.Label = dlg.ItemLabel;
                ci.Text = dlg.ItemText;
                FillGrid();
                SelectRow(idx);
            }
        }

        // 以滑鼠拖曳整列調整順序
        private void EnableRowDrag()
        {
            grid.AllowDrop = true;
            Point down = Point.Empty;
            int fromRow = -1;
            grid.MouseDown += delegate(object s, MouseEventArgs e)
            {
                DataGridView.HitTestInfo h = grid.HitTest(e.X, e.Y);
                fromRow = (e.Button == MouseButtons.Left) ? h.RowIndex : -1;
                down = e.Location;
            };
            grid.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (fromRow < 0 || (e.Button & MouseButtons.Left) == 0) return;
                if (Math.Abs(e.X - down.X) < SystemInformation.DragSize.Width &&
                    Math.Abs(e.Y - down.Y) < SystemInformation.DragSize.Height) return;
                int r = fromRow;
                fromRow = -1;
                grid.ClearSelection();
                grid.Rows[r].Selected = true;
                grid.DoDragDrop(grid.Rows[r].Tag, DragDropEffects.Move);
            };
            grid.MouseUp += delegate { fromRow = -1; };
            grid.DragOver += delegate(object s, DragEventArgs e)
            {
                e.Effect = e.Data.GetDataPresent(typeof(CustomItem)) ? DragDropEffects.Move : DragDropEffects.None;
            };
            grid.DragDrop += delegate(object s, DragEventArgs e)
            {
                CustomItem ci = e.Data.GetData(typeof(CustomItem)) as CustomItem;
                if (ci == null) return;
                Point p = grid.PointToClient(new Point(e.X, e.Y));
                int to = grid.HitTest(p.X, p.Y).RowIndex;
                if (to < 0) to = work.Items.Count - 1; // 放到空白處 = 移到最後
                int from = work.Items.IndexOf(ci);
                if (from < 0 || from == to) return;
                work.Items.RemoveAt(from);
                work.Items.Insert(to, ci);
                FillGrid();
                SelectRow(to);
            };
        }

        // 調整顯示順序：桌面卡片依清單由上到下顯示
        private void MoveSelected(int delta)
        {
            CustomItem ci = SelectedCustom("排序");
            if (ci == null) return;
            int i = work.Items.IndexOf(ci);
            int j = i + delta;
            if (j < 0 || j >= work.Items.Count) return;
            work.Items.RemoveAt(i);
            work.Items.Insert(j, ci);
            FillGrid();
            SelectRow(j);
        }

        private void DeleteSelected()
        {
            CustomItem ci = SelectedCustom("刪除");
            if (ci == null) return;
            string name = string.IsNullOrEmpty(ci.Label) ? ci.Text : ci.Label;
            DialogResult r = MessageBox.Show(this,
                "確定要刪除「" + name + "」嗎？\n此動作無法復原。", "確認刪除",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
            work.Items.Remove(ci);
            FillGrid();
        }

        private void SelectRow(int i)
        {
            if (i < 0 || i >= grid.Rows.Count) return;
            grid.ClearSelection();
            grid.Rows[i].Selected = true;
            grid.CurrentCell = grid.Rows[i].Cells[1];
        }

        // ---------- 分頁二：螢幕位置 ----------

        private TabPage BuildPositionTab()
        {
            TabPage page = NewPage("螢幕位置");

            nudX = MakeNud(-32000, 32000, 100);
            nudY = MakeNud(-32000, 32000, 100);
            FlowLayoutPanel xy = Row();
            xy.Controls.Add(Ui.MakeLabel("X 座標："));
            xy.Controls.Add(nudX);
            xy.Controls.Add(Ui.MakeLabel("Y 座標："));
            xy.Controls.Add(nudY);
            xy.Controls.Add(Ui.MakeLabel("（像素；多螢幕時可能為負值）"));
            FlowLayoutPanel c1 = Column();
            c1.Controls.Add(xy);
            c1.Controls.Add(Note("直接在桌面上用滑鼠左鍵拖曳資訊卡片，座標會即時同步並自動儲存。"));

            TableLayoutPanel g = new TableLayoutPanel();
            g.AutoSize = true;
            g.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            g.ColumnCount = 3;
            g.RowCount = 3;
            g.BackColor = Color.White;
            string[] names = { "左上", "上方置中", "右上", "左側置中", "正中央", "右側置中", "左下", "下方置中", "右下" };
            for (int i = 0; i < 9; i++)
            {
                Button b = Ui.MakeButton(names[i], Ui.GridColor);
                b.MinimumSize = new Size(140, 38);
                b.Margin = new Padding(3);
                int row = i / 3, c = i % 3;
                b.Click += delegate { app.Overlay.MoveToGrid(row, c); };
                g.Controls.Add(b, c, row);
            }

            togLock = NewToggle("鎖定桌面位置（滑鼠穿透）");
            FlowLayoutPanel c3 = Column();
            c3.Controls.Add(togLock);
            c3.Controls.Add(Note("鎖定後，點擊會穿透資訊卡片，直接作用於下方的桌面圖示；此時無法拖曳。"));

            TableLayoutPanel st = Stack();
            StackAdd(st, NewCard("座標", c1, true), false);
            StackAdd(st, NewCard("九宮格快速歸位（依目前所在螢幕）", g, true), false);
            StackAdd(st, NewCard("滑鼠穿透", c3, true), false);
            page.Controls.Add(st);
            return page;
        }

        private void OnOverlayMoved(object sender, EventArgs e)
        {
            // 事件來自懸浮視窗的執行緒，切回設定視窗的 UI 執行緒
            if (InvokeRequired)
            {
                if (IsHandleCreated && !IsDisposed) BeginInvoke(new MethodInvoker(delegate { OnOverlayMoved(sender, e); }));
                return;
            }
            SetNud(nudX, app.Overlay.Left);
            SetNud(nudY, app.Overlay.Top);
        }

        public void SyncLock(bool locked)
        {
            syncing = true;
            togLock.Checked = locked;
            syncing = false;
        }

        // ---------- 分頁三：外觀樣式 ----------

        private TabPage BuildAppearanceTab()
        {
            TabPage page = NewPage("外觀樣式");

            // 字型卡片
            cboFont = new ComboBox();
            cboFont.DropDownStyle = ComboBoxStyle.DropDownList;
            cboFont.Width = 340;
            cboFont.DropDownWidth = 420;
            cboFont.Margin = new Padding(4, 6, 4, 4);
            foreach (FontFamily ff in FontFamily.Families) cboFont.Items.Add(ff.Name);
            nudSize = MakeNud(6, 96, 70);
            FlowLayoutPanel f1 = Row();
            f1.Controls.Add(Ui.MakeLabel("字型："));
            f1.Controls.Add(cboFont);
            f1.Controls.Add(Ui.MakeLabel("大小："));
            f1.Controls.Add(nudSize);
            f1.Controls.Add(Ui.MakeLabel("px"));
            FlowLayoutPanel c1 = Column();
            c1.Controls.Add(f1);

            // 文字卡片
            swText = MakeSwatch();
            hexText = Ui.MakeLabel("");
            Button pickText = Ui.MakeButton("選擇顏色…", Ui.PickColor);
            pickText.Click += delegate
            {
                Color c = PickColor(Color.FromArgb(work.TextColor));
                if (c != Color.Empty) { work.TextColor = c.ToArgb(); PaintSwatch(swText, hexText, c); }
            };
            FlowLayoutPanel f2 = Row();
            f2.Controls.Add(Ui.MakeLabel("文字顏色："));
            f2.Controls.Add(swText);
            f2.Controls.Add(hexText);
            f2.Controls.Add(pickText);
            togShadow = NewToggle("啟用文字陰影");
            c1.Controls.Add(f2);
            c1.Controls.Add(togShadow);

            // 底框卡片
            togBox = NewToggle("啟用半透明圓角卡片底框（同時增大滑鼠可拖曳的範圍）");
            swBox = MakeSwatch();
            hexBox = Ui.MakeLabel("");
            Button pickBox = Ui.MakeButton("選擇顏色…", Ui.PickColor);
            pickBox.Click += delegate
            {
                Color c = PickColor(Color.FromArgb(work.BoxColor));
                if (c != Color.Empty) { work.BoxColor = c.ToArgb(); PaintSwatch(swBox, hexBox, c); }
            };
            FlowLayoutPanel f3 = Row();
            f3.Controls.Add(Ui.MakeLabel("底框顏色："));
            f3.Controls.Add(swBox);
            f3.Controls.Add(hexBox);
            f3.Controls.Add(pickBox);
            tbOpacity = new TrackBar();
            tbOpacity.Minimum = 0;
            tbOpacity.Maximum = 100;
            tbOpacity.TickFrequency = 10;
            tbOpacity.Width = 320;
            tbOpacity.Margin = new Padding(4, 2, 4, 2);
            lblOpacity = Ui.MakeLabel("");
            lblOpacity.MinimumSize = new Size(80, 0);
            tbOpacity.ValueChanged += delegate { lblOpacity.Text = tbOpacity.Value + "%"; };
            FlowLayoutPanel f4 = Row();
            f4.Controls.Add(Ui.MakeLabel("底框不透明度："));
            f4.Controls.Add(tbOpacity);
            f4.Controls.Add(lblOpacity);
            FlowLayoutPanel c3 = Column();
            c3.Controls.Add(togBox);
            c3.Controls.Add(f3);
            c3.Controls.Add(f4);
            c3.Controls.Add(Note("提示：在純白或純黑桌布上，建議開啟底框或文字陰影以確保清晰可讀。"));

            // Logo 卡片
            togLogo = NewToggle("在卡片右上角顯示 Logo 圖片");
            txtLogo = new TextBox();
            txtLogo.Width = 420;
            txtLogo.BorderStyle = BorderStyle.FixedSingle;
            txtLogo.Margin = new Padding(4, 6, 4, 4);
            Button browse = Ui.MakeButton("瀏覽…", Ui.PickColor);
            browse.Click += delegate
            {
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Title = "選擇 Logo 圖片";
                    dlg.Filter = "圖片檔案 (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有檔案 (*.*)|*.*";
                    dlg.InitialDirectory = AppDomain.CurrentDomain.BaseDirectory;
                    if (dlg.ShowDialog(this) == DialogResult.OK) txtLogo.Text = dlg.FileName;
                }
            };
            FlowLayoutPanel f5 = Row();
            f5.Controls.Add(Ui.MakeLabel("圖片檔案："));
            f5.Controls.Add(txtLogo);
            f5.Controls.Add(browse);
            nudLogo = MakeNud(16, 256, 70);
            FlowLayoutPanel f6 = Row();
            f6.Controls.Add(Ui.MakeLabel("最大邊長："));
            f6.Controls.Add(nudLogo);
            f6.Controls.Add(Ui.MakeLabel("px（保持原圖比例）"));
            FlowLayoutPanel c4 = Column();
            c4.Controls.Add(togLogo);
            c4.Controls.Add(f5);
            c4.Controls.Add(f6);

            TableLayoutPanel st = Stack();
            StackAdd(st, NewCard("字型與文字（所有顯示列統一此大小）", c1, true), false);
            StackAdd(st, NewCard("卡片底框", c3, true), false);
            StackAdd(st, NewCard("Logo 圖片", c4, true), false);
            page.Controls.Add(st);
            return page;
        }

        private static Panel MakeSwatch()
        {
            Panel p = new Panel();
            p.Size = new Size(68, 34);
            p.BorderStyle = BorderStyle.FixedSingle;
            p.Margin = new Padding(4, 5, 4, 3);
            return p;
        }

        private static void PaintSwatch(Panel p, Label hex, Color c)
        {
            Color solid = Color.FromArgb(255, c);
            p.BackColor = solid;
            hex.Text = "#" + (solid.ToArgb() & 0xFFFFFF).ToString("X6");
        }

        private Color PickColor(Color current)
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.Color = Color.FromArgb(255, current);
                dlg.FullOpen = true;
                if (dlg.ShowDialog(this) == DialogResult.OK) return dlg.Color;
            }
            return Color.Empty;
        }

        // ---------- 分頁四：執行環境 ----------

        private TabPage BuildEnvTab()
        {
            TabPage page = NewPage("執行環境");

            gridEnv = new DataGridView();
            gridEnv.Dock = DockStyle.Fill;
            gridEnv.ReadOnly = true;
            Theme.StyleGrid(gridEnv);
            DataGridViewTextBoxColumn a = new DataGridViewTextBoxColumn();
            a.HeaderText = "檢查項目";
            a.FillWeight = 24;
            a.MinimumWidth = (int)Math.Round(170 * Theme.Scale);
            DataGridViewTextBoxColumn b = new DataGridViewTextBoxColumn();
            b.HeaderText = "目前狀態";
            b.FillWeight = 66;
            b.MinimumWidth = (int)Math.Round(300 * Theme.Scale);
            b.DefaultCellStyle.WrapMode = DataGridViewTriState.True; // 長路徑自動換行，不截斷
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = "結果";
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            c.Width = (int)Math.Round(100 * Theme.Scale);
            gridEnv.Columns.Add(a);
            gridEnv.Columns.Add(b);
            gridEnv.Columns.Add(c);
            gridEnv.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;

            Button recheck = Ui.MakeButton("重新檢查", Ui.RefreshColor);
            Button copy = Ui.MakeButton("複製檢查結果", Ui.CopyColor);
            recheck.Click += delegate { RefreshEnv(); };
            copy.Click += delegate
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (EnvItem it in envItems)
                    sb.AppendLine(it.Name + "：" + it.Detail + "［" + it.LevelText + "］");
                try { Clipboard.SetText(sb.ToString()); }
                catch { MessageBox.Show(this, "無法存取剪貼簿，請稍後再試。", "提醒", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            };
            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.AutoSize = true;
            btns.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btns.Dock = DockStyle.Fill;
            btns.BackColor = Color.White;
            btns.Controls.Add(recheck);
            btns.Controls.Add(copy);

            TableLayoutPanel inner = new TableLayoutPanel();
            inner.ColumnCount = 1;
            inner.RowCount = 2;
            inner.BackColor = Color.White;
            inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            inner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            inner.Controls.Add(gridEnv, 0, 0);
            inner.Controls.Add(btns, 0, 1);

            TableLayoutPanel st = Stack();
            st.AutoScroll = false;
            StackAdd(st, NewCard("執行環境檢查", inner, false), true);
            page.Controls.Add(st);

            RefreshEnv();
            return page;
        }

        // 過長的路徑在資料夾邊界（反斜線後）手動換行，確保完整顯示、不被截斷
        private static string WrapPath(string s, int max)
        {
            if (s.Length <= max || s.IndexOf('\\') < 0) return s;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            int lineLen = 0;
            string[] parts = s.Split(new char[] { '\\' }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i] + (i < parts.Length - 1 ? "\\" : "");
                if (lineLen > 0 && lineLen + token.Length > max) { sb.Append('\n'); lineLen = 0; }
                sb.Append(token);
                lineLen += token.Length;
            }
            return sb.ToString();
        }

        private void RefreshEnv()
        {
            envItems = EnvCheck.Collect();
            gridEnv.Rows.Clear();
            foreach (EnvItem it in envItems)
            {
                int i = gridEnv.Rows.Add(it.Name, WrapPath(it.Detail, 44), it.LevelText);
                gridEnv.Rows[i].MinimumHeight = (int)Math.Round(40 * Theme.Scale);
                DataGridViewCell st = gridEnv.Rows[i].Cells[2];
                st.Style.ForeColor = it.Level == EnvItem.Ok ? ColorTranslator.FromHtml("#2E7D32")
                                   : it.Level == EnvItem.Warn ? ColorTranslator.FromHtml("#EF6C00")
                                   : ColorTranslator.FromHtml("#C62828");
                st.Style.SelectionForeColor = st.Style.ForeColor;
                st.Style.Font = new Font(Font, FontStyle.Bold);
            }
            gridEnv.ClearSelection();
        }

        // ---------- 載入 / 儲存 / 還原 ----------

        private void LoadFromWork()
        {
            syncing = true;
            FillGrid();
            SetNud(nudRefresh, work.RefreshSeconds);
            SetNud(nudX, app.Overlay.Left);
            SetNud(nudY, app.Overlay.Top);
            togLock.Checked = work.Locked;

            int idx = cboFont.Items.IndexOf(work.FontName);
            if (idx < 0) { cboFont.Items.Add(work.FontName); idx = cboFont.Items.Count - 1; }
            cboFont.SelectedIndex = idx;
            SetNud(nudSize, work.FontSize);
            PaintSwatch(swText, hexText, Color.FromArgb(work.TextColor));
            PaintSwatch(swBox, hexBox, Color.FromArgb(work.BoxColor));
            togShadow.Checked = work.Shadow;
            togLogo.Checked = work.ShowLogo;
            txtLogo.Text = work.LogoPath ?? "";
            SetNud(nudLogo, work.LogoSize);
            togBox.Checked = work.BoxEnabled;
            tbOpacity.Value = Math.Max(0, Math.Min(100, work.BoxOpacity));
            lblOpacity.Text = tbOpacity.Value + "%";
            syncing = false;
        }

        private void OnReset(object sender, EventArgs e)
        {
            DialogResult r = MessageBox.Show(this,
                "確定要還原預設值嗎？\n所有自訂顯示項目與外觀設定都會恢復為預設（目前位置會保留）。\n需按「儲存並套用」才會生效。",
                "還原預設值", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;

            AppConfig d = new AppConfig();
            d.HasPosition = work.HasPosition;
            d.X = work.X;
            d.Y = work.Y;
            d.Locked = work.Locked;
            d.OverlayVisible = work.OverlayVisible;
            d.AutoStart = work.AutoStart;
            d.ScreenLeft = work.ScreenLeft;
            d.ScreenTop = work.ScreenTop;
            d.ScreenWidth = work.ScreenWidth;
            d.ScreenHeight = work.ScreenHeight;
            work = d;
            LoadFromWork();
        }

        private void OnSave(object sender, EventArgs e)
        {
            work.RefreshSeconds = (int)nudRefresh.Value;
            work.X = (int)nudX.Value;
            work.Y = (int)nudY.Value;
            work.HasPosition = true;
            work.Locked = togLock.Checked;
            work.FontName = cboFont.SelectedItem as string ?? work.FontName;
            work.FontSize = (int)nudSize.Value;
            work.Shadow = togShadow.Checked;
            work.ShowLogo = togLogo.Checked;
            work.LogoPath = txtLogo.Text.Trim();
            work.LogoSize = (int)nudLogo.Value;
            work.BoxEnabled = togBox.Checked;
            work.BoxOpacity = tbOpacity.Value;
            work.Normalize();
            app.ApplyConfig(work);
            Close();
        }
    }
}
