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
    /// Orbit brand art, drawn in code so it is sharp at every size and DPI:
    /// the ringed planet logo, the spaced-out ORBIT wordmark, starfields and purple glows.
    /// Self-contained (no other app types) so build.ps1 can also use it to write the .ico file.
    /// </summary>
    public static class Brand
    {
        public static readonly Color Violet = Color.FromArgb(124, 92, 246);
        public static readonly Color VioletHi = Color.FromArgb(170, 146, 255);
        public static readonly Color VioletDeep = Color.FromArgb(70, 42, 168);
        public static readonly Color Space = Color.FromArgb(11, 9, 22);

        const float Tilt = -24f;

        /// <summary>The planet with its tilted ring, fitted into r. bold = thicker ring for tiny sizes.</summary>
        public static void DrawPlanet(Graphics g, RectangleF r, bool glow = false, bool bold = false, int alpha = 255)
        {
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height);
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float pr = s * (bold ? 0.33f : 0.29f);              // planet radius
            float rw = s * 0.97f, rh = s * (bold ? 0.40f : 0.34f); // ring ellipse
            float pen = Math.Max(1.1f, s * (bold ? 0.10f : 0.062f));
            var ring = new RectangleF(-rw / 2f, -rh / 2f, rw, rh);

            if (glow) DrawGlow(g, new PointF(cx, cy), s * 0.62f, Color.FromArgb(alpha * 70 / 255, Violet));

            // back half of the ring, dimmer: the planet hides its middle
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(Tilt);
            using (var p = new Pen(Color.FromArgb(alpha * 150 / 255, 120, 96, 220), pen * 0.55f))
                g.DrawArc(p, ring, 180, 180);
            g.Restore(st);

            // the planet: lit from the top left, deep violet underneath
            var pRect = new RectangleF(cx - pr, cy - pr, pr * 2, pr * 2);
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(pRect);
                using (var b = new PathGradientBrush(path))
                {
                    b.CenterPoint = new PointF(cx - pr * 0.38f, cy - pr * 0.42f);
                    b.CenterColor = Color.FromArgb(alpha, 186, 166, 255);
                    b.SurroundColors = new[] { Color.FromArgb(alpha, 46, 26, 120) };
                    b.FocusScales = new PointF(0.05f, 0.05f);
                    g.FillPath(b, path);
                }
                using (var rim = new Pen(Color.FromArgb(alpha * 110 / 255, 200, 184, 255), Math.Max(0.8f, s * 0.012f)))
                    g.DrawEllipse(rim, pRect);
            }

            // front half of the ring: the bright swoosh in front of the planet
            st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(Tilt);
            using (var lg = new LinearGradientBrush(new RectangleF(ring.X - 1, ring.Y, ring.Width + 2, ring.Height),
                       Color.FromArgb(alpha, VioletHi), Color.FromArgb(alpha, Violet), LinearGradientMode.Horizontal))
            {
                lg.SetBlendTriangularShape(0.5f, 1f);
                using (var p = new Pen(lg, pen) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(p, ring, 4, 172);
            }
            g.Restore(st);
            g.SmoothingMode = oldSmooth;
        }

        static readonly Dictionary<int, Bitmap> glowCache = new Dictionary<int, Bitmap>();

        /// <summary>
        /// Soft round glow (behind the logo, in the window corners). Rendered once per color as a smooth
        /// per-pixel falloff and scaled up: GDI+ gradient brushes show streaks on big circles.
        /// </summary>
        public static void DrawGlow(Graphics g, PointF c, float radius, Color color)
        {
            if (radius < 2 || color.A == 0) return;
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
                    Color c = rnd.Next(4) == 0 ? Color.FromArgb(a, 190, 170, 255) : Color.FromArgb(a, 235, 232, 255);
                    using (var b = new SolidBrush(c)) g.FillEllipse(b, x - d / 2, y - d / 2, d, d);
                }
            }
            g.SmoothingMode = old;
        }

        public static void DrawSparkle(Graphics g, float x, float y, float len, int alpha)
        {
            DrawGlow(g, new PointF(x, y), len * 0.9f, Color.FromArgb(alpha / 3, 200, 186, 255));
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

        static string wordFamily;
        /// <summary>A clean geometric face for the wide-tracked wordmark.</summary>
        public static Font WordmarkFont(float size)
        {
            if (wordFamily == null)
            {
                wordFamily = "Segoe UI";
                foreach (string name in new[] { "Bahnschrift SemiLight", "Bahnschrift", "Segoe UI Semilight" })
                    using (var f = new Font(name, 10f))
                        if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) { wordFamily = name; break; }
            }
            return new Font(wordFamily, size, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        /// <summary>Draws text with wide letter spacing (the ORBIT look). Returns the width used.</summary>
        public static float DrawTracked(Graphics g, string text, Font f, Color c, float x, float y, float tracking)
        {
            var oldHint = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float start = x;
            using (var b = new SolidBrush(c))
            using (var fmt = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                for (int i = 0; i < text.Length; i++)
                {
                    string ch = text[i].ToString();
                    g.DrawString(ch, f, b, x, y, fmt);
                    x += g.MeasureString(ch, f, PointF.Empty, fmt).Width + (i < text.Length - 1 ? tracking : 0);
                }
            }
            g.TextRenderingHint = oldHint;
            return x - start;
        }

        public static float MeasureTracked(Graphics g, string text, Font f, float tracking)
        {
            float w = 0;
            using (var fmt = (StringFormat)StringFormat.GenericTypographic.Clone())
                for (int i = 0; i < text.Length; i++)
                    w += g.MeasureString(text[i].ToString(), f, PointF.Empty, fmt).Width + (i < text.Length - 1 ? tracking : 0);
            return w;
        }

        // ------------------------------------------------------------------ app icon

        /// <summary>The icon artwork at one pixel size.</summary>
        public static Bitmap RenderIcon(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float m = size <= 24 ? 0 : size * 0.02f;
                DrawPlanet(g, new RectangleF(m, m, size - 2 * m, size - 2 * m), false, size <= 32);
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
