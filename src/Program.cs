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

        /// <summary>The WebView2 files sit in lib\ so the exe is the only thing to click in the app's folder.</summary>
        public static readonly string LibDir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lib");

        [STAThread]
        static void Main()
        {
            foreach (string f in new[] { "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll", "WebView2Loader.dll" })
            {
                if (System.IO.File.Exists(System.IO.Path.Combine(LibDir, f))) continue;
                MessageBox.Show("Some of Orbit Manager's files are missing.\n\nUnzip the whole download first, and keep the \"lib\" folder next to OrbitManager.exe.",
                    "Orbit Manager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
#pragma warning disable 618 // the simple way to add a probing folder without shipping a .config file next to the exe
            AppDomain.CurrentDomain.AppendPrivatePath("lib");
#pragma warning restore 618
            Run();
        }

        // separate, so nothing that needs lib\ is loaded before Main has added it
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Run()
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
