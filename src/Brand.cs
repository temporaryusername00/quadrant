using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Quadrant's art, drawn in code so it is sharp at every size and DPI: the app icon (one big game with
    /// smaller ones around it, white on black) and the starfield and soft glows behind the grid.
    /// Self-contained (no other app types) so build.ps1 can also use it to write the .ico file.
    /// </summary>
    public static class Brand
    {
        public static readonly Color Violet = Color.FromArgb(124, 92, 246);
        public static readonly Color VioletHi = Color.FromArgb(170, 146, 255);
        public static readonly Color Space = Color.FromArgb(11, 9, 22);

        // The Theme menu sets these. Matte = flat fills only: no gradients, glows or sheen.
        public static Color StarTint = Color.FromArgb(190, 170, 255);
        public static bool Matte;


        /// <summary>
        /// The app icon: a black tile with the Focus mark in white. The edges are rounded to whole pixels, so
        /// the gaps stay crisp in the 16 px title bar version too.
        /// </summary>
        static void DrawIcon(Graphics g, int at, int s)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var tile = RoundedSquare(new RectangleF(at, at, s, s), s * 0.25f)) g.FillPath(Brushes.Black, tile);
            int a = at + (int)Math.Round(s * 0.14), b = at + (int)Math.Round(s * 0.60), c = at + (int)Math.Round(s * 0.66), d = at + (int)Math.Round(s * 0.86);
            Block(g, a, a, b, b, s * 0.08f);
            Block(g, c, a, d, b, s * 0.06f);
            Block(g, a, c, b, d, s * 0.06f);
            Block(g, c, c, d, d, s * 0.06f);
        }

        static void Block(Graphics g, int left, int top, int right, int bottom, float radius)
        {
            using (var p = RoundedSquare(RectangleF.FromLTRB(left, top, right, bottom), radius)) g.FillPath(Brushes.White, p);
        }

        public static Color Mix(Color a, Color b, float k)
        {
            return Color.FromArgb((int)(a.A + (b.A - a.A) * k), (int)(a.R + (b.R - a.R) * k),
                (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }

        static GraphicsPath RoundedSquare(RectangleF b, float rad)
        {
            // a squircle-ish rounded rectangle: bezier corners look softer than circular arcs
            var p = new GraphicsPath();
            float k = rad * 0.9f;
            p.StartFigure();
            p.AddLine(b.Left + rad, b.Top, b.Right - rad, b.Top);
            p.AddBezier(b.Right - rad, b.Top, b.Right - rad + k, b.Top, b.Right, b.Top + rad - k, b.Right, b.Top + rad);
            p.AddLine(b.Right, b.Top + rad, b.Right, b.Bottom - rad);
            p.AddBezier(b.Right, b.Bottom - rad, b.Right, b.Bottom - rad + k, b.Right - rad + k, b.Bottom, b.Right - rad, b.Bottom);
            p.AddLine(b.Right - rad, b.Bottom, b.Left + rad, b.Bottom);
            p.AddBezier(b.Left + rad, b.Bottom, b.Left + rad - k, b.Bottom, b.Left, b.Bottom - rad + k, b.Left, b.Bottom - rad);
            p.AddLine(b.Left, b.Bottom - rad, b.Left, b.Top + rad);
            p.AddBezier(b.Left, b.Top + rad, b.Left, b.Top + rad - k, b.Left + rad - k, b.Top, b.Left + rad, b.Top);
            p.CloseFigure();
            return p;
        }

        static readonly Dictionary<int, Bitmap> glowCache = new Dictionary<int, Bitmap>();

        /// <summary>
        /// Soft round glow (in the window corners). Rendered once per color as a smooth
        /// per-pixel falloff and scaled up: GDI+ gradient brushes show streaks on big circles.
        /// </summary>
        public static void DrawGlow(Graphics g, PointF c, float radius, Color color)
        {
            if (radius < 2 || color.A == 0 || Matte) return;
            Bitmap tex;
            lock (glowCache)
                if (!glowCache.TryGetValue(color.ToArgb(), out tex))
                {
                    const int n = 96;
                    tex = new Bitmap(n, n, PixelFormat.Format32bppArgb);
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            double dx = (x + 0.5) / n * 2 - 1, dy = (y + 0.5) / n * 2 - 1;
                            double d = Math.Min(1, Math.Sqrt(dx * dx + dy * dy));
                            double fall = Math.Pow(1 - d, 2.2);              // bright middle, long soft edge
                            tex.SetPixel(x, y, Color.FromArgb((int)(color.A * fall), color.R, color.G, color.B));
                        }
                    glowCache[color.ToArgb()] = tex;
                }
            var oldMode = g.InterpolationMode;
            var oldOffset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(tex, new RectangleF(c.X - radius, c.Y - radius, radius * 2, radius * 2));
            g.InterpolationMode = oldMode;
            g.PixelOffsetMode = oldOffset;
        }

        /// <summary>One soft light of a backdrop.</summary>
        public struct Light
        {
            public float X, Y, Radius;
            public Color Color;
            public Light(float x, float y, float radius, Color color) { X = x; Y = y; Radius = radius; Color = color; }
        }

        static readonly float[] Falloff = MakeFalloff(); // by squared distance

        static float[] MakeFalloff()
        {
            var f = new float[4097];
            for (int i = 0; i < f.Length; i++) f[i] = (float)Math.Pow(1 - Math.Sqrt(i / 4096.0), 2.2);
            return f;
        }

        /// <summary>
        /// Fills a whole backdrop: the plain color with soft lights over it, worked out for every pixel. These dark
        /// shades are only a few steps apart, so a fine fixed grain (less than one step) hides the edges between them.
        /// </summary>
        public static void FillBackdrop(Bitmap bmp, Color back, params Light[] lights)
        {
            int w = bmp.Width, h = bmp.Height;
            if (Matte) lights = new Light[0];
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                int plain = back.ToArgb();
                System.Threading.Tasks.Parallel.For(0, h, () => new int[w], (y, state, row) =>
                {
                    for (int x = 0; x < w; x++)
                    {
                        float r = back.R, g = back.G, b = back.B;
                        bool lit = false;
                        foreach (var l in lights)
                        {
                            float dx = (x + 0.5f - l.X) / l.Radius, dy = (y + 0.5f - l.Y) / l.Radius, d = dx * dx + dy * dy;
                            if (d >= 1) continue;
                            float at = d * 4096;
                            int i = (int)at;
                            float k = l.Color.A / 255f * (Falloff[i] + (Falloff[i + 1] - Falloff[i]) * (at - i));
                            r += (l.Color.R - r) * k; g += (l.Color.G - g) * k; b += (l.Color.B - b) * k;
                            lit = true;
                        }
                        if (!lit) { row[x] = plain; continue; }
                        double n = 0.06711056 * x + 0.00583715 * y;
                        n = 52.9829189 * (n - Math.Floor(n));
                        float grain = (float)(n - Math.Floor(n)); // 0..1
                        row[x] = 255 << 24 | Math.Min(255, (int)(r + grain)) << 16 | Math.Min(255, (int)(g + grain)) << 8 | Math.Min(255, (int)(b + grain));
                    }
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), w);
                    return row;
                }, row => { });
            }
            finally { bmp.UnlockBits(data); }
        }

        /// <summary>Scattered stars, a few of them four-pointed sparkles. Same seed = same sky.</summary>
        public static void DrawStars(Graphics g, Rectangle area, int seed, float density = 1f, float scale = 1f)
        {
            var rnd = new Random(seed);
            int count = (int)(area.Width * area.Height / 7000f * density);
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < count; i++)
            {
                float x = area.X + (float)rnd.NextDouble() * area.Width;
                float y = area.Y + (float)rnd.NextDouble() * area.Height;
                double kind = rnd.NextDouble();
                if (kind < 0.035)
                {
                    float len = (3f + (float)rnd.NextDouble() * 4f) * scale;
                    DrawSparkle(g, x, y, len, 90 + rnd.Next(110));
                }
                else
                {
                    float d = (0.6f + (float)rnd.NextDouble() * (kind > 0.93 ? 1.6f : 0.9f)) * scale;
                    int a = 30 + rnd.Next(kind > 0.93 ? 170 : 90);
                    Color c = rnd.Next(4) == 0 ? Color.FromArgb(a, StarTint) : Color.FromArgb(a, 235, 232, 255);
                    using (var b = new SolidBrush(c)) g.FillEllipse(b, x - d / 2, y - d / 2, d, d);
                }
            }
            g.SmoothingMode = old;
        }

        public static void DrawSparkle(Graphics g, float x, float y, float len, int alpha)
        {
            DrawGlow(g, new PointF(x, y), len * 0.9f, Color.FromArgb(alpha / 3, StarTint));
            using (var path = new GraphicsPath())
            {
                float w = Math.Max(0.6f, len * 0.16f);
                path.AddPolygon(new[]
                {
                    new PointF(x, y - len), new PointF(x + w, y - w), new PointF(x + len, y), new PointF(x + w, y + w),
                    new PointF(x, y + len), new PointF(x - w, y + w), new PointF(x - len, y), new PointF(x - w, y - w)
                });
                using (var b = new SolidBrush(Color.FromArgb(alpha, 240, 236, 255))) g.FillPath(b, path);
            }
        }

        public const string Name = "Quadrant";

        // ------------------------------------------------------------------ app icon

        /// <summary>The icon artwork at one pixel size.</summary>
        public static Bitmap RenderIcon(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                int m = size <= 24 ? 0 : (int)Math.Round(size * 0.04); // Windows icons sit on a small margin
                DrawIcon(g, m, size - 2 * m);
            }
            return bmp;
        }

        static readonly int[] IconSizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

        /// <summary>A multi-size .ico (16 to 256 px).</summary>
        public static byte[] IcoBytes()
        {
            var frames = new List<byte[]>();
            foreach (int sz in IconSizes)
                using (var bmp = RenderIcon(sz))
                    frames.Add(Dib(bmp)); // classic bitmap frames: readable by Windows and by .NET's Icon class alike

            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)IconSizes.Length);
                int offset = 6 + 16 * IconSizes.Length;
                for (int i = 0; i < IconSizes.Length; i++)
                {
                    int sz = IconSizes[i];
                    w.Write((byte)(sz >= 256 ? 0 : sz)); w.Write((byte)(sz >= 256 ? 0 : sz));
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(frames[i].Length); w.Write(offset);
                    offset += frames[i].Length;
                }
                foreach (var f in frames) w.Write(f);
                return ms.ToArray();
            }
        }

        public static void WriteIco(string path) { File.WriteAllBytes(path, IcoBytes()); }

        static byte[] Dib(Bitmap bmp)
        {
            int n = bmp.Width;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
                w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int y = n - 1; y >= 0; y--)
                    for (int x = 0; x < n; x++)
                    {
                        Color c = bmp.GetPixel(x, y);
                        w.Write(c.B); w.Write(c.G); w.Write(c.R); w.Write(c.A);
                    }
                int maskRow = ((n + 31) / 32) * 4;
                w.Write(new byte[maskRow * n]); // all-zero AND mask: alpha does the work
                return ms.ToArray();
            }
        }
    }
}
