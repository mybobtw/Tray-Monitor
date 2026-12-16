using System;
using System.Drawing;
using Timer = System.Windows.Forms.Timer;
using System.Threading;
using System.Windows.Forms;

namespace TrayMonitor
{
    // 系統匣常駐的應用程式內容（沒有主視窗）
    internal sealed class TrayApp : ApplicationContext
    {
        public AppConfig Config { get; private set; }
        public OverlayForm Overlay { get; private set; }

        private readonly NotifyIcon tray;
        private readonly Timer timer;
        private readonly ToolStripMenuItem miShow, miLock, miAuto;
        private SettingsForm settings;
        private readonly Control marshal;
        private ContextMenuStrip contextMenu;

        // 懸浮視窗放在獨立執行緒，並設為「每螢幕 DPI 感知 (PerMonitorV2)」，
        // 在縮放比例不同的螢幕上不會被系統拉伸變模糊；其餘視窗仍維持原本的系統 DPI 感知。
        private static OverlayForm StartOverlayThread()
        {
            OverlayForm form = null;
            ManualResetEvent ready = new ManualResetEvent(false);
            Thread t = new Thread(delegate()
            {
                try { NativeMethods.SetThreadDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2); }
                catch { } // 舊版 Windows 沒有此 API：維持系統 DPI 感知
                form = new OverlayForm();
                IntPtr h = form.Handle; // 在此執行緒建立視窗控制代碼
                ready.Set();
                Application.Run(new ApplicationContext());
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "Overlay";
            t.Start();
            ready.WaitOne();
            return form;
        }

        public TrayApp()
        {
            Config = ConfigStore.Load();

            // 用來把其他執行緒的事件切回 UI 執行緒
            marshal = new Control();
            IntPtr mh = marshal.Handle;

            Overlay = StartOverlayThread();
            // 位置確定事件來自懸浮視窗的執行緒，切回 UI 執行緒後再寫入設定檔
            Overlay.PositionCommitted += delegate(object s, PositionEventArgs a)
            {
                marshal.BeginInvoke(new MethodInvoker(delegate { a.ApplyTo(Config); Save(); }));
            };

            miShow = new ToolStripMenuItem("顯示 / 隱藏桌面資訊");
            miLock = new ToolStripMenuItem("鎖定桌面位置");
            ToolStripMenuItem miRefresh = new ToolStripMenuItem("立即重新整理網路資訊");
            ToolStripMenuItem miSettings = new ToolStripMenuItem("設定...");
            miAuto = new ToolStripMenuItem("開機自動啟動");
            ToolStripMenuItem miExit = new ToolStripMenuItem("結束程式");

            miShow.Click += delegate
            {
                Config.OverlayVisible = !Config.OverlayVisible;
                Overlay.SetOverlayVisible(Config.OverlayVisible);
                Save();
            };
            miLock.Click += delegate
            {
                Config.Locked = !Config.Locked;
                Overlay.SetLocked(Config.Locked);
                if (settings != null && !settings.IsDisposed) settings.SyncLock(Config.Locked);
                Save();
            };
            miRefresh.Click += delegate { Overlay.RefreshContent(); };
            miSettings.Click += delegate { ShowSettings(); };
            miAuto.Click += delegate { ToggleAutoStart(); };
            miExit.Click += delegate { ExitApp(); };

            // 卡片上按右鍵：事件來自懸浮視窗的執行緒，切回 UI 執行緒後在游標處顯示同一個選單
            Overlay.ContextRequested += delegate
            {
                marshal.BeginInvoke(new MethodInvoker(delegate
                {
                    UpdateMenuChecks();
                    // 取得前景，選單才能收到鍵盤（ESC / 方向鍵），點選單外也才會收起
                    NativeMethods.SetForegroundWindow(marshal.Handle);
                    contextMenu.Show(Cursor.Position);
                }));
            };

            ContextMenuStrip menu = new ContextMenuStrip();
            contextMenu = menu;
            menu.Items.Add(miShow);
            menu.Items.Add(miLock);
            menu.Items.Add(miRefresh);
            menu.Items.Add(miSettings);
            menu.Items.Add(miAuto);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);
            menu.Opening += delegate { UpdateMenuChecks(); };

            tray = new NotifyIcon();
            tray.Icon = Ui.AppIcon(SystemInformation.SmallIconSize);
            tray.Text = "桌面資訊顯示";
            tray.ContextMenuStrip = menu;
            tray.MouseDoubleClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowSettings();
            };
            tray.Visible = true;

            timer = new Timer();
            timer.Tick += delegate { Overlay.RefreshContent(); };

            ApplyConfigCore(false);
        }

        // 設定視窗按下「儲存並套用」
        public void ApplyConfig(AppConfig c)
        {
            Config = c;
            ApplyConfigCore(true);
        }

        private void ApplyConfigCore(bool save)
        {
            SyncStartupLink(); // 依 TrayMonitor.xml 還原捷徑（例如 exe 搬移後路徑更新）
            Overlay.ApplyConfig(Config);
            Overlay.SetOverlayVisible(Config.OverlayVisible);
            timer.Interval = Math.Max(5, Config.RefreshSeconds) * 1000;
            timer.Enabled = true;
            UpdateMenuChecks();
            if (save) Save();
        }

        // 設定視窗關閉時記錄最後位置
        public void SaveSettingsWindowPos(Point p)
        {
            if (Config.HasWinPos && Config.WinX == p.X && Config.WinY == p.Y) return;
            Config.HasWinPos = true;
            Config.WinX = p.X;
            Config.WinY = p.Y;
            Save();
        }

        private void Save()
        {
            if (!ConfigStore.Save(Config))
            {
                tray.ShowBalloonTip(3000, "桌面資訊顯示", "無法儲存設定檔，請確認程式所在資料夾可寫入。", ToolTipIcon.Warning);
            }
        }

        private void UpdateMenuChecks()
        {
            miShow.Checked = Config.OverlayVisible;
            miLock.Checked = Config.Locked;
            miAuto.Checked = Config.AutoStart;
        }

        private void ShowSettings()
        {
            if (settings == null || settings.IsDisposed)
            {
                settings = new SettingsForm(this);
                settings.FormClosed += delegate { settings = null; };
                settings.Show();
            }
            if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
            settings.Activate();
        }

        private void ExitApp()
        {
            timer.Stop();
            if (settings != null && !settings.IsDisposed) settings.Close(); // 先關，讓它存下視窗位置
            // 位置只在使用者拖曳 / 歸位 / 套用座標時儲存（Commit 已即時寫入），
            // 結束時不再覆寫，避免把螢幕暫時變動造成的臨時位置存進設定檔。
            Save();
            tray.Visible = false;
            tray.Dispose();
            try
            {
                // 非同步：Overlay 執行緒若正忙（例如讀取慢速磁碟），結束程式也不會被卡住
                Overlay.BeginInvoke(new MethodInvoker(delegate
                {
                    Overlay.Close();
                    Overlay.Dispose();
                    Application.ExitThread();
                }));
            }
            catch { }
            ExitThread();
        }

        // ---------- 開機自動啟動 ----------
        // 設定值存在 TrayMonitor.xml（AutoStart）；不寫入機碼，改由「啟動」資料夾的捷徑達成自動啟動

        private static string StartupLinkPath
        {
            get
            {
                // 所有使用者的「啟動」資料夾（寫入需要系統管理員權限）
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "TrayMonitor.lnk");
            }
        }

        // 舊版建立在目前使用者「啟動」資料夾的捷徑
        private static string UserStartupLinkPath
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Startup), "TrayMonitor.lnk");
            }
        }

        private void ToggleAutoStart()
        {
            bool old = Config.AutoStart;
            Config.AutoStart = !old;
            if (!SyncStartupLink())
            {
                Config.AutoStart = old;
                MessageBox.Show("無法變更開機自動啟動設定，所有使用者的「啟動」資料夾需要系統管理員權限，請以系統管理員身分執行。", "桌面資訊顯示",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                Save();
            }
            UpdateMenuChecks();
        }

        // 讓「啟動」資料夾的捷徑與 Config.AutoStart 一致（透過 WScript.Shell，免加參考）
        private bool SyncStartupLink()
        {
            // 移除舊的目前使用者捷徑，避免和所有使用者的捷徑重複啟動
            try { if (System.IO.File.Exists(UserStartupLinkPath)) System.IO.File.Delete(UserStartupLinkPath); } catch { }
            try
            {
                string path = StartupLinkPath;
                if (!Config.AutoStart)
                {
                    if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                    return true;
                }
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                object lnk = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod,
                    null, sh, new object[] { path });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, lnk,
                    new object[] { Application.ExecutablePath });
                lt.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, lnk,
                    new object[] { AppDomain.CurrentDomain.BaseDirectory });
                lt.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, lnk, null);
                return true;
            }
            catch { return false; }
        }

    }
}
