using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Game pictures and names, by place ID. Loaded from Roblox in the background (no login involved) and
    /// kept in the data folder, so the home screen is complete right away the next time.
    /// </summary>
    internal static class GameArt
    {
        static readonly Dictionary<long, Bitmap> pictures = new Dictionary<long, Bitmap>();
        static readonly Dictionary<long, string> names = new Dictionary<long, string>();
        static readonly HashSet<long> pending = new HashSet<long>();
        static readonly Dictionary<string, Bitmap> scaled = new Dictionary<string, Bitmap>(); // UI thread only
        static bool dropScaled;

        /// <summary>Something new arrived. Raised on a background thread.</summary>
        public static event Action Loaded;

        static string Dir
        {
            get
            {
                string d = Path.Combine(AccountStore.Dir, "games");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        /// <summary>The game's real name, or null while it isn't known.</summary>
        public static string NameOf(long placeId)
        {
            lock (pictures)
            {
                string n;
                return names.TryGetValue(placeId, out n) ? n : null;
            }
        }

        public static void Request(IEnumerable<long> placeIds)
        {
            var need = new List<long>();
            lock (pictures)
                foreach (long id in placeIds)
                    if (id > 0 && !(pictures.ContainsKey(id) && names.ContainsKey(id)) && pending.Add(id)) need.Add(id);
            if (need.Count == 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Load(need); }
                catch (Exception) { } // offline: the cards show a plain picture instead
                finally
                {
                    lock (pictures) foreach (long id in need) pending.Remove(id);
                    Fire();
                }
            });
        }

        static void Load(List<long> ids)
        {
            var stale = new List<long>();
            foreach (long id in ids)
            {
                string png = Path.Combine(Dir, id + ".png"), txt = Path.Combine(Dir, id + ".txt");
                bool fresh = false;
                try
                {
                    if (File.Exists(txt)) lock (pictures) names[id] = File.ReadAllText(txt);
                    if (File.Exists(png))
                    {
                        SetPicture(id, File.ReadAllBytes(png));
                        fresh = File.Exists(txt) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(png)).TotalDays < 7;
                    }
                }
                catch (Exception) { }
                if (!fresh) stale.Add(id);
            }
            if (stale.Count < ids.Count) Fire();
            if (stale.Count == 0) return;

            try
            {
                foreach (var kv in RobloxApi.GetPlacePictureUrls(stale))
                {
                    try
                    {
                        byte[] data = RobloxApi.Download(kv.Value);
                        SetPicture(kv.Key, data);
                        File.WriteAllBytes(Path.Combine(Dir, kv.Key + ".png"), data);
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            Fire();
            foreach (long id in stale)
            {
                string n = RobloxApi.GetPlaceName(id);
                if (string.IsNullOrEmpty(n)) continue;
                lock (pictures) names[id] = n;
                try { File.WriteAllText(Path.Combine(Dir, id + ".txt"), n, Encoding.UTF8); } catch (Exception) { }
            }
        }

        static void SetPicture(long id, byte[] data)
        {
            Bitmap bmp;
            using (var ms = new MemoryStream(data))
            using (var img = Image.FromStream(ms)) bmp = new Bitmap(img); // detach from the stream
            lock (pictures) { pictures[id] = bmp; dropScaled = true; }
        }

        static void Fire()
        {
            var h = Loaded;
            if (h != null) h();
        }

        /// <summary>Draws the game's picture with rounded corners, filling r. Without a picture: a controller on a plain field.</summary>
        public static void Draw(Graphics g, long placeId, Rectangle r, float radius)
        {
            if (r.Width < 2 || r.Height < 2) return;
            Bitmap pic = Scaled(placeId, r.Size);
            using (var path = Ui.Round(r, radius))
            {
                if (pic != null)
                {
                    using (var b = new TextureBrush(pic, WrapMode.Clamp))
                    {
                        b.TranslateTransform(r.X, r.Y);
                        g.FillPath(b, path);
                    }
                    return;
                }
                using (var b = new SolidBrush(Ui.Pill)) g.FillPath(b, path);
            }
            Ui.DrawText(g, Ui.GGame, r.Height > Ui.S(80) ? Ui.IconBig : Ui.Icon, Ui.Muted, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        /// <summary>The picture at one exact size, cropped to fit. Scaling well is slow, so each size is made once.</summary>
        static Bitmap Scaled(long id, Size size)
        {
            Bitmap src;
            lock (pictures)
            {
                if (dropScaled || scaled.Count > 80)
                {
                    foreach (var b in scaled.Values) b.Dispose();
                    scaled.Clear();
                    dropScaled = false;
                }
                if (!pictures.TryGetValue(id, out src)) return null;
            }
            string key = id + ":" + size.Width + "x" + size.Height;
            Bitmap made;
            if (scaled.TryGetValue(key, out made)) return made;
            made = new Bitmap(size.Width, size.Height);
            float k = Math.Max(size.Width / (float)src.Width, size.Height / (float)src.Height);
            float w = src.Width * k, h = src.Height * k;
            using (var g = Graphics.FromImage(made))
            using (var edge = new System.Drawing.Imaging.ImageAttributes())
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                edge.SetWrapMode(WrapMode.TileFlipXY); // no soft border around the picture
                g.DrawImage(src, new[] { new PointF((size.Width - w) / 2, (size.Height - h) / 2), new PointF((size.Width + w) / 2, (size.Height - h) / 2), new PointF((size.Width - w) / 2, (size.Height + h) / 2) },
                    new RectangleF(0, 0, src.Width, src.Height), GraphicsUnit.Pixel, edge);
            }
            scaled[key] = made;
            return made;
        }
    }
}
