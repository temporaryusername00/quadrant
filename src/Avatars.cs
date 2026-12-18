using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;

namespace MultiRobloxGrid
{
    /// <summary>Loads Roblox headshots in the background and caches them on disk.</summary>
    internal static class Avatars
    {
        static readonly Dictionary<long, Image> cache = new Dictionary<long, Image>();
        static readonly HashSet<long> pending = new HashSet<long>();
        public static event Action Loaded;

        static string Dir
        {
            get
            {
                string d = Path.Combine(AccountStore.Dir, "avatars");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        public static Image Get(long userId)
        {
            lock (cache)
            {
                Image img;
                return cache.TryGetValue(userId, out img) ? img : null;
            }
        }

        public static void Request(IEnumerable<long> ids, bool refresh = false)
        {
            var need = new List<long>();
            lock (cache)
            {
                foreach (long id in ids)
                {
                    if (id <= 0 || pending.Contains(id)) continue;
                    if (!refresh && cache.ContainsKey(id)) continue;
                    string file = Path.Combine(Dir, id + ".png");
                    if (!refresh && File.Exists(file) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).TotalDays < 3)
                    {
                        try { cache[id] = Load(File.ReadAllBytes(file)); continue; } catch { }
                    }
                    pending.Add(id);
                    need.Add(id);
                }
            }
            if (need.Count == 0) { Fire(); return; }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var urls = RobloxApi.GetHeadshotUrls(need);
                    foreach (var kv in urls)
                    {
                        try
                        {
                            byte[] data = RobloxApi.Download(kv.Value);
                            File.WriteAllBytes(Path.Combine(Dir, kv.Key + ".png"), data);
                            lock (cache) cache[kv.Key] = Load(data);
                        }
                        catch { }
                    }
                }
                catch { }
                finally
                {
                    lock (cache) foreach (long id in need) pending.Remove(id);
                    Fire();
                }
            });
        }

        static Image Load(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var img = Image.FromStream(ms))
                return new Bitmap(img); // detach from the stream
        }

        static void Fire()
        {
            var h = Loaded;
            if (h != null) h();
        }
    }
}
