using System;
using System.Threading;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Roblox only allows one client by creating a named kernel event called
    /// "ROBLOX_singletonEvent" (older builds: "ROBLOX_singletonMutex"). If another object
    /// already owns that name, the client cannot create it and just keeps running, so
    /// holding a mutex with the same name for as long as this app runs allows several
    /// clients. A game opened before this app owns the name itself; it then has to be closed
    /// first. This app never opens or changes another process to get around that.
    /// </summary>
    internal static class SingletonBypass
    {
        static readonly string[] Names = { "ROBLOX_singletonEvent", "ROBLOX_singletonMutex" };
        static readonly Mutex[] held = new Mutex[Names.Length];

        public static bool Active
        {
            get { return held[0] != null; }
        }

        public static string Acquire()
        {
            for (int i = 0; i < Names.Length; i++)
                if (held[i] == null) held[i] = TryCreate(Names[i]);
            return Active
                ? "Multi Instance Enabled."
                : "A Roblox game was already open. Close it, then press Launch.";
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
    }
}
