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
    /// Orbit Manager brand art, drawn in code so it is sharp at every size and DPI:
    /// the ringed-planet mark and app tile, the ORBIT / MANAGER wordmark, starfields and soft glows.
    /// Self-contained (no other app types) so build.ps1 can also use it to write the .ico file.
    /// </summary>
    public static class Brand
    {
        public static readonly Color Violet = Color.FromArgb(124, 92, 246);
        public static readonly Color VioletHi = Color.FromArgb(170, 146, 255);
        public static readonly Color VioletDeep = Color.FromArgb(70, 42, 168);
        public static readonly Color Space = Color.FromArgb(11, 9, 22);

        public static readonly Color Ink = Color.FromArgb(244, 242, 255);   // the near-white of the mark

        // Theme-able art colors (the app's Theme menu sets these; defaults are the violet brand, which
        // build.ps1 also uses for the .ico). Matte = flat fills only: no gradients, glows or sheen.
        public static Color TileTop = Color.FromArgb(138, 106, 255);
        public static Color TileBottom = Color.FromArgb(92, 58, 222);
        public static Color MarkPlanet = Color.FromArgb(140, 110, 255);
        public static Color StarTint = Color.FromArgb(190, 170, 255);
        public static bool Matte;

        const float Tilt = -21f;

        /// <summary>
        /// The Orbit Manager mark: a flat planet, a tilted ring and a small moon riding on the ring.
        /// Where the ring passes in front of the planet (and around the moon) it cuts a real gap, so the
        /// mark reads cleanly on any background, the icon tile included. No gradients, no glow.
        /// weight > 1 thickens everything for tiny sizes.
        /// </summary>
        public static void DrawMark(Graphics g, RectangleF r, Color planet, Color ring, float weight = 1f, bool moon = true)
        {
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height);
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float pr = s * 0.29f * (weight > 1 ? 1.05f : 1f);
            float a = s * 0.49f, b = s * (weight > 1 ? 0.15f : 0.128f);
            float t = Math.Max(1f, s * 0.068f * weight);
            float gap = Math.Max(0.8f, s * 0.042f * Math.Min(weight, 1.25f));
            a -= t / 2f; // keep the stroke inside r

            using (var m = new Matrix())
            using (var back = new GraphicsPath())
            using (var front = new GraphicsPath())
            using (var planetCut = new GraphicsPath())
            using (var frontCut = new GraphicsPath())
            using (var ringPen = new Pen(ring, t))
            using (var pb = new SolidBrush(planet))
            using (var rb = new SolidBrush(ring))
            {
                m.Translate(cx, cy);
                m.Rotate(Tilt);
                var e = new RectangleF(-a, -b, a * 2, b * 2);
                back.AddArc(e, 176, 188);   // overlaps the front a little so the joins never show a seam
                front.AddArc(e, 0, 180);
                back.Transform(m);
                front.Transform(m);

                // back of the ring: hidden behind the planet, with a gap around it
                planetCut.AddEllipse(cx - pr - gap, cy - pr - gap, (pr + gap) * 2, (pr + gap) * 2);
                var st = g.Save();
                g.SetClip(planetCut, CombineMode.Exclude);
                g.DrawPath(ringPen, back);
                g.Restore(st);

                // the planet, cut where the front of the ring crosses it
                frontCut.AddPath(front, false);
                using (var widen = new Pen(Color.Black, t + gap * 2)) frontCut.Widen(widen);
                st = g.Save();
                g.SetClip(frontCut, CombineMode.Exclude);
                g.FillEllipse(pb, cx - pr, cy - pr, pr * 2, pr * 2);
                g.Restore(st);

                // the moon sits on the front of the ring, lower right; the ring breaks around it
                PointF mc = PointF.Empty;
                float mr = s * 0.072f * Math.Max(1f, weight * 0.9f);
                if (moon)
                {
                    double th = 38 * Math.PI / 180;
                    var pts = new[] { new PointF((float)(a * Math.Cos(th)), (float)(b * Math.Sin(th))) };
                    m.TransformPoints(pts);
                    mc = pts[0];
                }
                st = g.Save();
                if (moon)
                    using (var mp = new GraphicsPath())
                    {
                        mp.AddEllipse(mc.X - mr - gap, mc.Y - mr - gap, (mr + gap) * 2, (mr + gap) * 2);
                        g.SetClip(mp, CombineMode.Exclude);
                    }
                g.DrawPath(ringPen, front);
                g.Restore(st);
                if (moon) g.FillEllipse(rb, mc.X - mr, mc.Y - mr, mr * 2, mr * 2);
            }
            g.SmoothingMode = oldSmooth;
        }

        /// <summary>The app tile: a rounded violet square with the mark knocked out in white.</summary>
        public static void DrawTile(Graphics g, RectangleF r, float weight = 1f)
        {
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height);
            var box = new RectangleF(r.X + (r.Width - s) / 2f, r.Y + (r.Height - s) / 2f, s, s);
            using (var path = RoundedSquare(box, s * 0.25f))
            {
                if (Matte)
                    using (var b = new SolidBrush(Mix(TileTop, TileBottom, 0.55f))) g.FillPath(b, path);
                else
                    using (var lg = new LinearGradientBrush(new RectangleF(box.X, box.Y - 1, box.Width, box.Height + 2),
                               TileTop, TileBottom, LinearGradientMode.Vertical))
                        g.FillPath(lg, path);
                if (s >= 28 && !Matte)
                {
                    // a hairline of light along the top edge: the tile reads as an object, not a sticker
                    using (var fade = new LinearGradientBrush(new RectangleF(box.X, box.Y - 1, box.Width, box.Height * 0.4f),
                               Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
                    {
                        fade.WrapMode = WrapMode.TileFlipY;
                        var st = g.Save();
                        g.SetClip(new RectangleF(box.X - 1, box.Y - 1, box.Width + 2, box.Height * 0.4f));
                        using (var p = new Pen(fade, Math.Max(1f, s / 64f)))
                        using (var inner = RoundedSquare(RectangleF.Inflate(box, -s / 128f, -s / 128f), s * 0.25f))
                            g.DrawPath(p, inner);
                        g.Restore(st);
                    }
                }
            }
            float ms = s * (s <= 20 ? 0.80f : 0.70f);
            DrawMark(g, new RectangleF(box.X + (s - ms) / 2f, box.Y + (s - ms) / 2f, ms, ms), Ink, Ink, weight, s >= 20);
            g.SmoothingMode = oldSmooth;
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

        /// <summary>The mark in brand colors for dark backgrounds (violet planet, near-white ring and moon).</summary>
        public static void DrawPlanet(Graphics g, RectangleF r, bool glow = false, bool bold = false, int alpha = 255)
        {
            DrawMark(g, r, Color.FromArgb(alpha, MarkPlanet), Color.FromArgb(alpha, Ink), bold ? 1.4f : 1f);
        }

        static readonly Dictionary<int, Bitmap> glowCache = new Dictionary<int, Bitmap>();

        /// <summary>
        /// Soft round glow (behind the logo, in the window corners). Rendered once per color as a smooth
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

        public const string Name = "Orbit Manager";

        static string wordFamily;
        static FontStyle wordStyle;
        /// <summary>
        /// The wordmark face: Bahnschrift Bold, a squared-off DIN-style grotesk (blocky, thick, very legible),
        /// falling back to Segoe UI Black.
        /// </summary>
        public static Font WordmarkFont(float size)
        {
            if (wordFamily == null)
            {
                wordFamily = "Segoe UI Black"; wordStyle = FontStyle.Regular;
                using (var f = new Font("Bahnschrift", 10f, FontStyle.Bold))
                    if (string.Equals(f.Name, "Bahnschrift", StringComparison.OrdinalIgnoreCase)) { wordFamily = "Bahnschrift"; wordStyle = FontStyle.Bold; }
            }
            return new Font(wordFamily, size, wordStyle, GraphicsUnit.Pixel);
        }

        /// <summary>
        /// The full logo: app tile, then ORBIT in heavy capitals with MANAGER spaced out underneath to the
        /// exact same width. h = tile height in px. Returns the total width drawn.
        /// </summary>
        /// <summary>Width of the lockup drawn at tile height h.</summary>
        public static float LockupWidth(Graphics g, float h)
        {
            using (var big = WordmarkFont(h * 0.56f))
                return h * 1.34f + MeasureTracked(g, "ORBIT", big, h * 0.035f);
        }

        /// <summary>The tile height at which the lockup is exactly w wide.</summary>
        public static float LockupHeightForWidth(float w)
        {
            using (var bmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bmp))
                return w / (LockupWidth(g, 100f) / 100f);
        }

        public static float DrawLockup(Graphics g, float x, float y, float h, Color word, Color sub)
        {
            DrawTile(g, new RectangleF(x, y, h, h));
            float tx = x + h * 0.34f + h;
            using (var big = WordmarkFont(h * 0.56f))
            using (var small = WordmarkFont(h * 0.25f))
            {
                float bigTrack = h * 0.035f;
                float wBig = MeasureTracked(g, "ORBIT", big, bigTrack);
                float wSmallBare = MeasureTracked(g, "MANAGER", small, 0);
                float smallTrack = Math.Max(0, (wBig - wSmallBare) / 6f);
                // optical alignment: cap tops line up with the tile's top, MANAGER's baseline with its bottom
                DrawTracked(g, "ORBIT", big, word, tx, y - h * 0.075f, bigTrack);
                DrawTracked(g, "MANAGER", small, sub, tx + h * 0.01f, y + h * 0.62f, smallTrack);
                return tx + wBig - x;
            }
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
                float m = size <= 24 ? 0 : size * 0.04f; // Windows icons sit on a small margin
                DrawTile(g, new RectangleF(m, m, size - 2 * m, size - 2 * m), size <= 20 ? 1.6f : size <= 32 ? 1.3f : 1f);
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
