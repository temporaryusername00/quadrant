using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Roblox only allows one client by creating a named kernel event called
    /// "ROBLOX_singletonEvent" (older builds: "ROBLOX_singletonMutex"). If another object
    /// already owns that name, the client cannot create it and just keeps running, so
    /// holding a mutex with the same name for as long as this app runs allows unlimited
    /// clients. If a client was already running before we started, it owns the name; in
    /// that case we close the handle inside that client and claim it ourselves.
    /// </summary>
    internal static class SingletonBypass
    {
        static readonly string[] Names = { "ROBLOX_singletonEvent", "ROBLOX_singletonMutex" };
        static Mutex[] held = new Mutex[Names.Length];

        public static bool Active
        {
            get { return held[0] != null; }
        }

        public static string Acquire()
        {
            string result = "";
            for (int i = 0; i < Names.Length; i++)
            {
                if (held[i] != null) continue;
                held[i] = TryCreate(Names[i]);
                if (held[i] == null)
                {
                    int closed = CloseHandlesInRoblox(Names[i]);
                    held[i] = TryCreate(Names[i]);
                    if (i == 0)
                        result = held[i] != null
                            ? "Multi Instance Enabled."
                            : "Couldn't enable Multi Instance. Close every Roblox window, then try Enable Multi Instance again.";
                }
                else if (i == 0) result = "Multi Instance Enabled.";
            }
            return result;
        }

        public static void Release()
        {
            for (int i = 0; i < held.Length; i++)
            {
                if (held[i] == null) continue;
                try { held[i].Close(); } catch { }
                held[i] = null;
            }
        }

        static Mutex TryCreate(string name)
        {
            try
            {
                // initiallyOwned=false: the object only has to exist, ownership is irrelevant.
                return new Mutex(false, name);
            }
            catch
            {
                // WaitHandleCannotBeOpenedException => a running client owns the name as an event.
                return null;
            }
        }

        // ---------------- handle closing (NT handle table walk) ----------------

        [DllImport("ntdll.dll")] static extern uint NtQuerySystemInformation(int cls, IntPtr buf, int len, out int retLen);
        [DllImport("ntdll.dll")] static extern uint NtQueryObject(IntPtr h, int cls, IntPtr buf, int len, out int retLen);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateEvent(IntPtr sa, bool manual, bool initial, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DuplicateHandle(IntPtr srcProc, IntPtr src, IntPtr dstProc, out IntPtr dst, uint access, bool inherit, uint options);

        const int SystemExtendedHandleInformation = 64;
        const int ObjectNameInformation = 1;
        const uint STATUS_INFO_LENGTH_MISMATCH = 0xC0000004;
        const uint PROCESS_DUP_HANDLE = 0x0040;
        const uint DUPLICATE_CLOSE_SOURCE = 0x1, DUPLICATE_SAME_ACCESS = 0x2;

        /// <summary>Closes every handle named `name` inside RobloxPlayerBeta processes. Returns count of processes touched.</summary>
        static int CloseHandlesInRoblox(string name)
        {
            Process[] procs = Process.GetProcessesByName("RobloxPlayerBeta");
            if (procs.Length == 0) return 0;

            // Find the object-type index of "Event" by locating a handle we create ourselves,
            // so we only query names of event handles (querying pipes can hang).
            IntPtr probe = CreateEvent(IntPtr.Zero, true, false, null);
            int touched = 0;
            IntPtr buf = IntPtr.Zero;
            try
            {
                int len = 1 << 20;
                uint st;
                while (true)
                {
                    buf = Marshal.AllocHGlobal(len);
                    int ret;
                    st = NtQuerySystemInformation(SystemExtendedHandleInformation, buf, len, out ret);
                    if (st != STATUS_INFO_LENGTH_MISMATCH) break;
                    Marshal.FreeHGlobal(buf); buf = IntPtr.Zero;
                    len = Math.Max(len * 2, ret + 65536);
                }
                if (st != 0) return 0;

                long count = Marshal.ReadIntPtr(buf).ToInt64();
                int entrySize = IntPtr.Size == 8 ? 40 : 28;
                int header = IntPtr.Size * 2;
                int myPid = Process.GetCurrentProcess().Id;

                // Entry layout: Object(ptr) Pid(ptr) Handle(ptr) Access(u32) BackTrace(u16) TypeIndex(u16) Attr(u32) Reserved(u32)
                int offPid = IntPtr.Size, offHandle = IntPtr.Size * 2, offType = IntPtr.Size * 3 + 6;
                int eventType = -1;
                for (long i = 0; i < count; i++)
                {
                    IntPtr e = new IntPtr(buf.ToInt64() + header + i * entrySize);
                    if (Marshal.ReadIntPtr(e, offPid).ToInt64() == myPid && Marshal.ReadIntPtr(e, offHandle) == probe)
                    {
                        eventType = (ushort)Marshal.ReadInt16(e, offType);
                        break;
                    }
                }

                foreach (Process p in procs)
                {
                    IntPtr hp = OpenProcess(PROCESS_DUP_HANDLE, false, p.Id);
                    if (hp == IntPtr.Zero) continue;
                    try
                    {
                        for (long i = 0; i < count; i++)
                        {
                            IntPtr e = new IntPtr(buf.ToInt64() + header + i * entrySize);
                            if (Marshal.ReadIntPtr(e, offPid).ToInt64() != p.Id) continue;
                            int type = (ushort)Marshal.ReadInt16(e, offType);
                            if (eventType >= 0 && type != eventType) continue;
                            IntPtr remote = Marshal.ReadIntPtr(e, offHandle);
                            IntPtr local;
                            if (!DuplicateHandle(hp, remote, GetCurrentProcess(), out local, 0, false, DUPLICATE_SAME_ACCESS)) continue;
                            string objName = QueryName(local);
                            CloseHandle(local);
                            if (objName != null && objName.EndsWith("\\" + name, StringComparison.Ordinal))
                            {
                                IntPtr ignored;
                                DuplicateHandle(hp, remote, IntPtr.Zero, out ignored, 0, false, DUPLICATE_CLOSE_SOURCE);
                                touched++;
                            }
                        }
                    }
                    finally { CloseHandle(hp); }
                }
            }
            catch { }
            finally
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                if (probe != IntPtr.Zero) CloseHandle(probe);
            }
            return touched;
        }

        static string QueryName(IntPtr h)
        {
            int len = 2048;
            IntPtr b = Marshal.AllocHGlobal(len);
            try
            {
                int ret;
                if (NtQueryObject(h, ObjectNameInformation, b, len, out ret) != 0) return null;
                ushort strLen = (ushort)Marshal.ReadInt16(b);
                IntPtr strBuf = Marshal.ReadIntPtr(b, IntPtr.Size); // UNICODE_STRING: Length,MaxLength,(pad),Buffer
                if (strLen == 0 || strBuf == IntPtr.Zero) return null;
                return Marshal.PtrToStringUni(strBuf, strLen / 2);
            }
            finally { Marshal.FreeHGlobal(b); }
        }
    }
}
