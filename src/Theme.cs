using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Color themes. Each one is a blend of four colors (the moving outline around playing accounts), and the
    /// app itself is the original violet design turned to that blend's main hue, so the shades and contrast
    /// stay identical in every theme.
    /// Matte turns off every gradient, glow and sheen. Changes apply live to all open windows.
    /// </summary>
    internal static class Theme
    {
        public static readonly string[] Presets = { "Aurora", "Ocean", "Sunset", "Northern lights", "Grape", "Cherry blossom", "Ember", "Moonlight" };
        // hue and saturation of the app colors (NaN = the original violet, untouched)
        static readonly float[] Hues = { 234, 208, 12, 156, float.NaN, 336, 33, 218 };
        static readonly float[] Sats = { 1, 1, 1, 0.92f, 1, 1, 1, 0.18f };
        // the four colors of each blend
        static readonly int[][] Blends =
        {
            new[] { 0x5EE7FF, 0x6A7BFF, 0xC56BFF, 0xFF7AC6 },
            new[] { 0x7CF5E6, 0x2FC4F5, 0x2F7BFF, 0x4B4DE0 },
            new[] { 0xFFD36B, 0xFF8F5A, 0xFF5478, 0xB44BE0 },
            new[] { 0xB8FF8A, 0x3FE6A0, 0x25C4C9, 0x6F7BFF },
            new[] { 0xF0B8FF, 0xC77BFF, 0x8A5BFF, 0x5A3FE0 },
            new[] { 0xFFE3EC, 0xFFA9C9, 0xFF6FA8, 0xC98BFF },
            new[] { 0xFFE08A, 0xFFA43D, 0xFF5A36, 0xB3263F },
            new[] { 0xFFFFFF, 0xC3CCDC, 0x7C889E, 0x3E4658 },
        };

        public const string Default = "Grape";
        public static string Current = Default;
        public static bool Matte;

        /// <summary>Raised after a change has been applied (caches drop and repaint).</summary>
        public static event Action Changed;

        // The violet design every theme is derived from.
        static readonly Color B_Bg = Color.FromArgb(11, 9, 22), B_Surface = Color.FromArgb(20, 16, 37),
            B_Raised = Color.FromArgb(29, 24, 54), B_Hover = Color.FromArgb(40, 32, 76), B_Line = Color.FromArgb(36, 30, 64),
            B_LineStrong = Color.FromArgb(74, 62, 128), B_Text = Color.FromArgb(243, 241, 252), B_Muted = Color.FromArgb(166, 160, 196),
            B_Faint = Color.FromArgb(110, 103, 146), B_Accent = Color.FromArgb(124, 92, 246), B_AccentHi = Color.FromArgb(170, 146, 255),
            B_Pill = Color.FromArgb(48, 37, 96), B_PillLine = Color.FromArgb(104, 84, 186), B_Deep = Color.FromArgb(7, 5, 15),
            B_Star = Color.FromArgb(190, 170, 255);

        /// <summary>The theme a saved name stands for. Names from before the blends map to their closest one.</summary>
        static int IndexOf(string name)
        {
            switch (name)
            {
                case "Mint": name = "Northern lights"; break;
                case "Rose": name = "Cherry blossom"; break;
                case "Graphite": name = "Moonlight"; break;
            }
            int i = Array.IndexOf(Presets, name);
            return i >= 0 ? i : Array.IndexOf(Presets, Default);   // Violet, a custom color, or nothing saved
        }

        /// <summary>The four colors of a theme's blend.</summary>
        public static Color[] Blend(string name)
        {
            return Array.ConvertAll(Blends[IndexOf(name)], v => Color.FromArgb(255, Color.FromArgb(v)));
        }

        /// <summary>A blend's color at t (0..1 is one full loop: out through the four colors and back again).</summary>
        public static Color BlendAt(Color[] blend, float t, int alpha)
        {
            t -= (float)Math.Floor(t);
            float p = t * 6;                       // 0..3 out, 3..6 back
            if (p > 3) p = 6 - p;
            int i = Math.Min(2, (int)p);
            float f = p - i;
            Color a = blend[i], b = blend[i + 1];
            return Color.FromArgb(alpha, (int)(a.R + (b.R - a.R) * f), (int)(a.G + (b.G - a.G) * f), (int)(a.B + (b.B - a.B) * f));
        }

        /// <summary>Sets the theme. Call once before any window exists, then again to change it live.</summary>
        public static void Apply(string name, bool matte)
        {
            int theme = IndexOf(name);
            Current = Presets[theme];
            Matte = matte;

            float h = Hues[theme], s = Sats[theme];
            var old = Snapshot();

            Ui.Bg = Rehue(B_Bg, h, s); Ui.Surface = Rehue(B_Surface, h, s); Ui.Raised = Rehue(B_Raised, h, s);
            Ui.Hover = Rehue(B_Hover, h, s); Ui.Line = Rehue(B_Line, h, s); Ui.LineStrong = Rehue(B_LineStrong, h, s);
            Ui.Text = Rehue(B_Text, h, s); Ui.Muted = Rehue(B_Muted, h, s); Ui.Faint = Rehue(B_Faint, h, s);
            Ui.Accent = Rehue(B_Accent, h, s); Ui.AccentHi = Rehue(B_AccentHi, h, s);
            Ui.Pill = Rehue(B_Pill, h, s); Ui.PillLine = Rehue(B_PillLine, h, s); Ui.Deep = Rehue(B_Deep, h, s);
            Brand.StarTint = Rehue(B_Star, h, s);
            Brand.Matte = matte;

            // live change: swap the old palette colors for the new ones on every control, then repaint
            var now = Snapshot();
            var map = new Dictionary<int, Color>();
            for (int i = 0; i < old.Length; i++) map[old[i].ToArgb()] = now[i];
            foreach (Form f in Application.OpenForms)
            {
                Recolor(f, map);
                if (f.IsHandleCreated) Ui.StyleTitleBar(f);
                f.Invalidate(true);
            }
            if (Changed != null) Changed();
        }

        static Color[] Snapshot()
        {
            return new[] { Ui.Bg, Ui.Surface, Ui.Raised, Ui.Hover, Ui.Line, Ui.LineStrong, Ui.Text, Ui.Muted, Ui.Faint,
                           Ui.Accent, Ui.AccentHi, Ui.Pill, Ui.PillLine, Ui.Deep };
        }

        static void Recolor(Control c, Dictionary<int, Color> map)
        {
            Color n;
            if (c.BackColor.A == 255 && map.TryGetValue(c.BackColor.ToArgb(), out n)) c.BackColor = n;
            if (map.TryGetValue(c.ForeColor.ToArgb(), out n)) c.ForeColor = n;
            var ts = c as ToolStrip;
            if (ts != null)
                foreach (ToolStripItem it in ts.Items)
                    if (map.TryGetValue(it.ForeColor.ToArgb(), out n)) it.ForeColor = n;
            foreach (Control child in c.Controls) Recolor(child, map);
        }

        // ---------------------------------------------------------------- color math (HSL)

        static Color Rehue(Color c, float hue, float satMul)
        {
            if (float.IsNaN(hue)) return c;
            float h, s, l;
            ToHsl(c, out h, out s, out l);
            return FromHsl(c.A, hue, Math.Min(1f, s * satMul), l);
        }

        static void ToHsl(Color c, out float h, out float s, out float l)
        {
            float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            l = (max + min) / 2f;
            h = c.GetHue();
            float d = max - min;
            s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));
        }

        static Color FromHsl(int a, float h, float s, float l)
        {
            float c = (1 - Math.Abs(2 * l - 1)) * s;
            float hp = (h % 360) / 60f;
            float x = c * (1 - Math.Abs(hp % 2 - 1));
            float r = 0, g = 0, b = 0;
            if (hp < 1) { r = c; g = x; }
            else if (hp < 2) { r = x; g = c; }
            else if (hp < 3) { g = c; b = x; }
            else if (hp < 4) { g = x; b = c; }
            else if (hp < 5) { r = x; b = c; }
            else { r = c; b = x; }
            float m = l - c / 2;
            Func<float, int> k = v => Math.Max(0, Math.Min(255, (int)Math.Round((v + m) * 255)));
            return Color.FromArgb(a, k(r), k(g), k(b));
        }
    }
}
