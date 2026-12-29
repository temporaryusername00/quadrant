using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace MultiRobloxGrid
{
    internal static class Native
    {
        public const int GWL_STYLE = -16;
        public const int GWL_EXSTYLE = -20;
        public const int GWLP_HWNDPARENT = -8;

        public const long WS_CHILD = 0x40000000L;
        public const long WS_POPUP = 0x80000000L;
        public const long WS_CAPTION = 0x00C00000L;
        public const long WS_THICKFRAME = 0x00040000L;
        public const long WS_SYSMENU = 0x00080000L;
        public const long WS_MINIMIZEBOX = 0x00020000L;
        public const long WS_MAXIMIZEBOX = 0x00010000L;
        public const long WS_VISIBLE = 0x10000000L;
        public const long WS_CLIPSIBLINGS = 0x04000000L;
        public const long WS_EX_APPWINDOW = 0x00040000L;
        public const long WS_EX_TOOLWINDOW = 0x00000080L;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_FRAMECHANGED = 0x0020;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_NOOWNERZORDER = 0x0200;
        public const uint SWP_ASYNCWINDOWPOS = 0x4000;

        public const int SW_HIDE = 0;
        public const int SW_SHOWNORMAL = 1;
        public const int SW_RESTORE = 9;
        public const int SW_SHOW = 5;

        public const uint WM_CLOSE = 0x0010;
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_NOREPEAT = 0x4000;

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SetWindowText(IntPtr hWnd, string text);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] public static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool repaint);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr SetFocus(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        /// <summary>Returns right after the desktop has drawn its next frame.</summary>
        [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int mode, byte[] devmode);

        /// <summary>Refresh rate of a screen ("\\.\DISPLAY1"), 60 if Windows doesn't say.</summary>
        public static int RefreshRate(string device)
        {
            var dm = new byte[220];                       // DEVMODEW
            BitConverter.GetBytes((short)220).CopyTo(dm, 68); // dmSize
            int hz = EnumDisplaySettingsW(device, -1, dm) ? BitConverter.ToInt32(dm, 184) : 0; // dmDisplayFrequency
            return hz > 1 ? hz : 60;
        }

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr64(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr64(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong32(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong32(IntPtr h, int i, int v);

        public static long GetLong(IntPtr h, int i)
        {
            if (IntPtr.Size == 8) return GetWindowLongPtr64(h, i).ToInt64();
            return (long)(uint)GetWindowLong32(h, i);
        }

        public static void SetLong(IntPtr h, int i, long v)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(h, i, new IntPtr(v));
            else SetWindowLong32(h, i, unchecked((int)(uint)v));
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        public static string ClassOf(IntPtr h)
        {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string TitleOf(IntPtr h)
        {
            var sb = new StringBuilder(512);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        [ComImport, Guid("602D4995-B13A-429b-A66E-1935E44F4317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList2
        {
            void HrInit();
            void AddTab(IntPtr h);
            void DeleteTab(IntPtr h);
            void ActivateTab(IntPtr h);
            void SetActiveAlt(IntPtr h);
            void MarkFullscreenWindow(IntPtr h, [MarshalAs(UnmanagedType.Bool)] bool on);
        }

        /// <summary>Tells Windows the window is fullscreen, so the taskbar stays out of the way.</summary>
        public static void MarkFullscreen(IntPtr h, bool on)
        {
            try
            {
                var tb = (ITaskbarList2)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11d0-958A-006097C9A090")));
                tb.HrInit();
                tb.MarkFullscreenWindow(h, on);
            }
            catch (Exception) { }
        }

        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, StringBuilder l, uint flags, uint ms, out IntPtr result);

        /// <summary>The message shown in a standard message box of any process (its label texts, not its buttons).</summary>
        public static string DialogText(IntPtr dialog)
        {
            var all = new StringBuilder();
            EnumChildWindows(dialog, delegate (IntPtr h, IntPtr l)
            {
                if (ClassOf(h) == "Static")
                {
                    var sb = new StringBuilder(1024);
                    IntPtr res;
                    SendMessageTimeout(h, 0x000D /* WM_GETTEXT */, (IntPtr)sb.Capacity, sb, 2 /* ABORTIFHUNG */, 500, out res);
                    if (sb.Length > 0) all.Append(sb).Append(' ');
                }
                return true;
            }, IntPtr.Zero);
            return all.ToString();
        }

        /// <summary>Visible top-level windows whose owning process id is in the set.</summary>
        public static List<IntPtr> TopLevelWindowsOf(HashSet<uint> pids, string requiredClass)
        {
            var list = new List<IntPtr>();
            EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pids.Contains(pid) && IsWindowVisible(h) &&
                    (requiredClass == null || ClassOf(h) == requiredClass))
                    list.Add(h);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        [StructLayout(LayoutKind.Sequential)] struct FLASHWINFO { public int Size; public IntPtr Window; public uint Flags, Count, Speed; }
        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASHWINFO f);

        /// <summary>Flashes the window's taskbar icon until the window comes to the front. False = stop now.</summary>
        public static void FlashTaskbar(IntPtr h, bool on)
        {
            var f = new FLASHWINFO { Window = h, Flags = on ? 2u | 12u : 0 }; // tray, until it is in front
            f.Size = Marshal.SizeOf(f);
            FlashWindowEx(ref f);
        }

        public const long WS_EX_LAYERED = 0x00080000L;
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);

        /// <summary>How solid a window is: 0 can't be seen, 1 is normal (and costs nothing again).</summary>
        public static void SetSolid(IntPtr h, float solid)
        {
            long ex = GetLong(h, GWL_EXSTYLE);
            if (solid >= 1)
            {
                if ((ex & WS_EX_LAYERED) == 0) return;
                SetLayeredWindowAttributes(h, 0, 255, 2);
                SetLong(h, GWL_EXSTYLE, ex & ~WS_EX_LAYERED);
                return;
            }
            if ((ex & WS_EX_LAYERED) == 0) SetLong(h, GWL_EXSTYLE, ex | WS_EX_LAYERED);
            SetLayeredWindowAttributes(h, 0, (byte)Math.Max(0, (int)(solid * 255)), 2);
        }

        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr region, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT value, int size);

        /// <summary>Like SetSolid, for windows of our own: they keep the ability to fade.</summary>
        public static void SetAlpha(IntPtr h, float a)
        {
            long ex = GetLong(h, GWL_EXSTYLE);
            if ((ex & WS_EX_LAYERED) == 0) SetLong(h, GWL_EXSTYLE, ex | WS_EX_LAYERED);
            SetLayeredWindowAttributes(h, 0, (byte)Math.Max(0, Math.Min(255, (int)(a * 255))), 2);
        }

        public static float AlphaOf(IntPtr h)
        {
            uint key, flags;
            byte a;
            if ((GetLong(h, GWL_EXSTYLE) & WS_EX_LAYERED) == 0 || !GetLayeredWindowAttributes(h, out key, out a, out flags) || (flags & 2) == 0) return 1;
            return a / 255f;
        }

        /// <summary>Without the effect Windows itself gives windows that open and close.</summary>
        public static void NoTransitions(IntPtr h) { int on = 1; DwmSetWindowAttribute(h, 3, ref on, 4); }

        /// <summary>Paints the window and everything in it right away, if it needs it.</summary>
        public static void PaintNow(IntPtr h) { RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, 0x100 | 0x80); } // UPDATENOW, ALLCHILDREN

        /// <summary>The part of a window that can be seen, on the screen.</summary>
        public static System.Drawing.Rectangle FrameOf(IntPtr h)
        {
            RECT r;
            if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) GetWindowRect(h, out r);
            return System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }

        /// <summary>Moves a window up or down a little.</summary>
        public static void Nudge(IntPtr h, int dy)
        {
            RECT r;
            if (dy != 0 && GetWindowRect(h, out r)) SetWindowPos(h, IntPtr.Zero, r.Left, r.Top + dy, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        /// <summary>Moves/resizes `h` to `target` (parent-relative for child windows) unless its screen rect already equals `screen`.</summary>
        public static void MoveWindowIfNeeded(IntPtr h, System.Drawing.Rectangle target, System.Drawing.Rectangle screen)
        {
            RECT r;
            if (GetWindowRect(h, out r) && r.Left == screen.Left && r.Top == screen.Top &&
                r.Right == screen.Right && r.Bottom == screen.Bottom) return;
            SetWindowPos(h, IntPtr.Zero, target.X, target.Y, target.Width, target.Height,
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_ASYNCWINDOWPOS);
        }

        /// <summary>Test switch (MRG_TEST_NOFOCUS=1): never take focus from whatever the user is doing.</summary>
        public static readonly bool NoFocusSteal = Environment.GetEnvironmentVariable("MRG_TEST_NOFOCUS") == "1";

        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint p, out int value, uint f);

        /// <summary>Windows' own "Animation effects" setting.</summary>
        public static bool WindowsAnimates()
        {
            int on;
            return !SystemParametersInfo(0x1042 /* SPI_GETCLIENTAREAANIMATION */, 0, out on, 0) || on != 0;
        }

        /// <summary>Reliably gives a window keyboard focus, working around the foreground lock.</summary>
        public static void ForceForeground(IntPtr h)
        {
            if (NoFocusSteal) return;
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            IntPtr fg = GetForegroundWindow();
            uint dummy;
            uint fgThread = GetWindowThreadProcessId(fg, out dummy);
            uint me = GetCurrentThreadId();
            bool attached = false;
            if (fgThread != me && fgThread != 0) attached = AttachThreadInput(me, fgThread, true);
            // A synthetic ALT tap unlocks SetForegroundWindow for this process.
            keybd_event(0x12, 0, 0, UIntPtr.Zero);
            keybd_event(0x12, 0, 2, UIntPtr.Zero);
            BringWindowToTop(h);
            SetForegroundWindow(h);
            if (attached) AttachThreadInput(me, fgThread, false);
        }
    }
}
