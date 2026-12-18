using System;
using System.Threading;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    internal static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

        /// <summary>Orbit Manager is already open: show that window instead of a second copy.</summary>
        static void FocusRunningCopy()
        {
            var me = System.Diagnostics.Process.GetCurrentProcess();
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(me.ProcessName))
            {
                if (p.Id == me.Id || p.MainWindowHandle == IntPtr.Zero) continue;
                if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9); // SW_RESTORE
                SetForegroundWindow(p.MainWindowHandle);
                return;
            }
            MessageBox.Show(Brand.Name + " is already open.", Brand.Name);
        }

        [STAThread]
        static void Main()
        {
            // Per-monitor DPI awareness so our coordinates match Roblox's (it is DPI aware too).
            try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-4))) Native.SetProcessDPIAware(); }
            catch { try { Native.SetProcessDPIAware(); } catch { } }
            Ui.Init();
            var saved = AccountStore.LoadSettings();
            Theme.Apply(saved.Theme, System.Drawing.Color.FromArgb(saved.ThemeColor), saved.Matte);
            SignInDialog.CleanupStaleProfiles();

            bool createdNew;
            using (var single = new Mutex(true, "Local\\MultiRobloxGrid_App", out createdNew))
            {
                if (!createdNew)
                {
                    FocusRunningCopy();
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var form = new MainForm();
                Application.ThreadException += (s, e) =>
                    Dialog.Show(form, "Something went wrong", e.Exception.Message);
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    // last chance: hand the Roblox windows back before the process dies
                    try { form.ReleaseWindowsNow(); } catch { }
                };
                Application.Run(form);
                SingletonBypass.Release();
            }
        }
    }
}
