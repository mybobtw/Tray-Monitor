using System;
using System.Threading;
using System.Windows.Forms;

namespace TrayMonitor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, @"Local\TrayMonitor_SingleInstance", out created))
            {
                if (!created) return; // 已有執行中的執行個體

                NativeMethods.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (!EnvCheck.Run()) return; // 執行環境不符則中止
                Application.Run(new TrayApp());
            }
        }
    }
}
