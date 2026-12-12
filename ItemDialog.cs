using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TrayMonitor
{
    // 新增 / 修改自訂顯示項目的對話框
    internal sealed class ItemDialog : Form
    {
        private readonly TextBox txtLabel = new TextBox();
        private readonly TextBox txtText = new TextBox();
        private readonly ComboBox cboSource = new ComboBox();
        private readonly ComboBox cboText = new ComboBox();   // 科室：可從清單選，也可直接輸入
        private readonly List<string> depts;
        private readonly Button btnManage;
        private readonly TableLayoutPanel t = new TableLayoutPanel();
        private string customText = "";
        private string lastSource;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.RoundWindow(Handle);
        }

        public string ItemLabel { get { return txtLabel.Text.Trim(); } }
        public string ItemSource { get { return ((SourceInfo)cboSource.SelectedItem).Key; } }
        public string ItemText { get { return ItemSource == SysInfo.Dept ? cboText.Text.Trim() : (ItemSource == SysInfo.Custom ? txtText.Text.Trim() : ""); } }

        public ItemDialog(bool isEdit, string source, string label, string text, ICollection<string> usedSources, List<string> departments)
        {
            depts = departments ?? new List<string>();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Ui.BaseFont();
            Text = isEdit ? "修改顯示項目" : "新增顯示項目";
            Icon = Ui.AppIcon(SystemInformation.IconSize);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(16);
            BackColor = Theme.WindowBack;

            txtLabel.Width = 560;
            txtLabel.MaxLength = 20;
            txtLabel.Text = label ?? "";
            txtLabel.Margin = new Padding(4, 6, 4, 6);
            txtLabel.BorderStyle = BorderStyle.FixedSingle;
            txtText.BorderStyle = BorderStyle.FixedSingle;
            txtText.Width = 560;
            txtText.MaxLength = 30;
            txtText.Text = text ?? "";
            txtText.Margin = new Padding(4, 6, 4, 6);
            cboText.DropDownStyle = ComboBoxStyle.DropDown;
            cboText.Width = 560;
            cboText.MaxLength = 30;
            cboText.Margin = new Padding(4, 6, 4, 6);
            FillDepts();

            cboSource.DropDownStyle = ComboBoxStyle.DropDownList;
            cboSource.Width = 560;
            cboSource.Margin = new Padding(4, 6, 4, 6);
            // 已經在清單中的資料項目不再出現在下拉選單（自訂文字可重複；修改時保留自己目前的項目）
            string cur = SysInfo.Find(source).Key;
            foreach (SourceInfo s in SysInfo.Sources)
                if (s.Key == SysInfo.Custom || s.Key == cur || usedSources == null || !usedSources.Contains(s.Key))
                    cboSource.Items.Add(s);
            customText = text ?? "";
            lastSource = SysInfo.Find(source).Key;
            cboSource.SelectedItem = SysInfo.Find(source);
            cboSource.SelectedIndexChanged += delegate { SourceChanged(); };

            Button ok = Ui.MakeButton(isEdit ? "修改" : "新增", isEdit ? Ui.EditColor : Ui.AddColor);
            Button cancel = Ui.MakeButton("取消", Ui.GrayColor);
            btnManage = Ui.MakeButton("管理科室清單", Ui.EditColor);
            btnManage.Click += delegate { ManageDepts(); };
            ok.Click += delegate
            {
                if (ItemSource == SysInfo.Custom && ItemLabel.Length == 0 && ItemText.Length == 0)
                {
                    MessageBox.Show(this, "請至少輸入標籤名稱或顯示內容。", "提醒",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            buttons.Controls.Add(btnManage);

            t.AutoSize = true;
            t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.ColumnCount = 2;
            t.RowCount = 4;
            t.Controls.Add(Ui.MakeLabel("資料項目："), 0, 0);
            t.Controls.Add(cboSource, 1, 0);
            t.Controls.Add(Ui.MakeLabel("標籤名稱："), 0, 1);
            t.Controls.Add(txtLabel, 1, 1);
            t.Controls.Add(Ui.MakeLabel("顯示內容："), 0, 2);
            t.Controls.Add(txtText, 1, 2);
            t.Controls.Add(buttons, 0, 3);
            t.SetColumnSpan(buttons, 2);
            Controls.Add(t);
            ApplySource(false); // 版面建好後再依資料項目切換控制項

            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void FillDepts()
        {
            cboText.Items.Clear();
            foreach (string d in depts) cboText.Items.Add(d);
        }

        private void ManageDepts()
        {
            using (DeptListDialog dlg = new DeptListDialog(depts))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string cur = cboText.Text;
                depts.Clear();
                depts.AddRange(dlg.Result);
                FillDepts();
                cboText.Text = cur;
            }
        }

        // 切換資料項目：標籤若為空或仍是舊項目的預設名稱，自動換成新項目的預設名稱
        private void SourceChanged()
        {
            string cur = txtLabel.Text.Trim();
            if (SysInfo.IsEditable(lastSource)) customText = lastSource == SysInfo.Dept ? cboText.Text : txtText.Text;
            if (cur.Length == 0 || cur == SysInfo.DefaultLabel(lastSource))
                txtLabel.Text = SysInfo.DefaultLabel(ItemSource);
            lastSource = ItemSource;
            ApplySource(true);
        }

        // 自訂文字可輸入內容；其他項目由程式自動取得，內容欄僅顯示目前的值
        private void ApplySource(bool changed)
        {
            bool dept = ItemSource == SysInfo.Dept;
            btnManage.Visible = dept;
            Control want = dept ? (Control)cboText : txtText;
            Control other = dept ? (Control)txtText : cboText;
            if (t.GetControlFromPosition(1, 2) != want)
            {
                t.Controls.Remove(other);
                t.Controls.Add(want, 1, 2);
            }
            if (dept) { cboText.Text = customText; return; }
            bool custom = ItemSource == SysInfo.Custom;
            txtText.ReadOnly = !custom;
            txtText.Multiline = !custom;
            txtText.ScrollBars = custom ? ScrollBars.None : ScrollBars.Vertical;
            txtText.BackColor = custom ? SystemColors.Window : Theme.WindowBack;
            txtText.Text = custom ? customText : SysInfo.Get(ItemSource).Replace("\n", "\r\n");
            int n = custom ? 1 : txtText.Text.Split('\n').Length; // 多行（如多顆硬碟）依列數加高
            txtText.Height = custom ? txtLabel.Height : Math.Max((int)(txtLabel.Height * 1.9), n * (txtText.Font.Height + 4) + 14);
        }
    }

    // 編輯科室名稱清單：一行一個
    internal sealed class DeptListDialog : Form
    {
        private readonly TextBox box = new TextBox();
        public List<string> Result = new List<string>();

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.RoundWindow(Handle);
        }

        public DeptListDialog(List<string> items)
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Ui.BaseFont();
            Text = "管理科室清單";
            Icon = Ui.AppIcon(SystemInformation.IconSize);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(16);
            BackColor = Theme.WindowBack;

            box.Multiline = true;
            box.AcceptsReturn = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.Width = 420;
            box.Height = 300;
            box.Text = string.Join("\r\n", items.ToArray());

            Button ok = Ui.MakeButton("確定", Ui.AddColor);
            Button cancel = Ui.MakeButton("取消", Ui.GrayColor);
            ok.Click += delegate
            {
                foreach (string line in box.Text.Split('\n'))
                {
                    string v = line.Trim();
                    if (v.Length > 30) v = v.Substring(0, 30);
                    if (v.Length > 0 && !Result.Contains(v)) Result.Add(v);
                }
                DialogResult = DialogResult.OK;
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);

            TableLayoutPanel p = new TableLayoutPanel();
            p.AutoSize = true;
            p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            p.ColumnCount = 1;
            p.Controls.Add(Ui.MakeLabel("一行一個科室名稱："), 0, 0);
            p.Controls.Add(box, 0, 1);
            p.Controls.Add(buttons, 0, 2);
            Controls.Add(p);
            CancelButton = cancel;
        }
    }
}
