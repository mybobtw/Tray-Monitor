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
        private string customText = "";
        private string lastSource;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.RoundWindow(Handle);
        }

        public string ItemLabel { get { return txtLabel.Text.Trim(); } }
        public string ItemSource { get { return ((SourceInfo)cboSource.SelectedItem).Key; } }
        public string ItemText { get { return SysInfo.IsEditable(ItemSource) ? txtText.Text.Trim() : ""; } }

        public ItemDialog(bool isEdit, string source, string label, string text, ICollection<string> usedSources)
        {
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
            ApplySource(false);

            Button ok = Ui.MakeButton(isEdit ? "修改" : "新增", isEdit ? Ui.EditColor : Ui.AddColor);
            Button cancel = Ui.MakeButton("取消", Ui.GrayColor);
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

            TableLayoutPanel t = new TableLayoutPanel();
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

            AcceptButton = ok;
            CancelButton = cancel;
        }

        // 切換資料項目：標籤若為空或仍是舊項目的預設名稱，自動換成新項目的預設名稱
        private void SourceChanged()
        {
            string cur = txtLabel.Text.Trim();
            if (SysInfo.IsEditable(lastSource)) customText = txtText.Text;
            if (cur.Length == 0 || cur == SysInfo.DefaultLabel(lastSource))
                txtLabel.Text = SysInfo.DefaultLabel(ItemSource);
            lastSource = ItemSource;
            ApplySource(true);
        }

        // 自訂文字可輸入內容；其他項目由程式自動取得，內容欄僅顯示目前的值
        private void ApplySource(bool changed)
        {
            bool custom = SysInfo.IsEditable(ItemSource);
            txtText.ReadOnly = !custom;
            txtText.Multiline = !custom;
            txtText.ScrollBars = custom ? ScrollBars.None : ScrollBars.Vertical;
            txtText.BackColor = custom ? SystemColors.Window : Theme.WindowBack;
            txtText.Text = custom ? customText : SysInfo.Get(ItemSource).Replace("\n", "\r\n");
            int n = custom ? 1 : txtText.Text.Split('\n').Length; // 多行（如多顆硬碟）依列數加高
            txtText.Height = custom ? txtLabel.Height : Math.Max((int)(txtLabel.Height * 1.9), n * (txtText.Font.Height + 4) + 14);
        }
    }
}
