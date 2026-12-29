using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>Small windows that match the rest of the app: a message, a question with a text box, the shortcut list.</summary>
    internal static class Dialog
    {
        static int Pad { get { return Ui.S(24); } }

        /// <summary>An empty dialog with its title as a headline. y = where the content starts.</summary>
        static BaseForm New(string title, int width, out int y)
        {
            var f = new BaseForm
            {
                Soft = true,
                Text = title, QuietTitle = true, // the headline says it, so the bar above doesn't repeat it
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(Ui.S(width), Ui.S(100))
            };
            var head = Text(f, title, Ui.Title, Ui.Text, 0);
            y = head.Bottom + Ui.S(8);
            return f;
        }

        /// <summary>Wrapped text across the dialog, its first letter exactly on the left edge of the boxes and buttons.</summary>
        static Label Text(Form f, string text, Font font, Color color, int y)
        {
            int w = f.ClientSize.Width - Pad * 2;
            var l = new Label { Text = text, UseMnemonic = false, Font = font, ForeColor = color, Location = new Point(Pad - Ui.S(3), y), MaximumSize = new Size(w + Ui.S(6), 0), AutoSize = true };
            f.Controls.Add(l);
            l.Size = l.PreferredSize;
            return l;
        }

        static FlatButton Add(Form f, string text, ButtonKind kind, DialogResult r, ref int right, int y)
        {
            var b = new FlatButton(text, kind) { DialogResult = r, Height = Ui.S(34) };
            if (kind == ButtonKind.Primary || kind == ButtonKind.Danger) b.Font = Ui.BodyBold;
            b.Width = Math.Max(Ui.S(88), TextRenderer.MeasureText(text, b.Font).Width + Ui.S(28));
            b.Location = new Point(right - b.Width, y);
            right -= b.Width + Ui.S(8);
            f.Controls.Add(b);
            return b;
        }

        /// <param name="danger">Something gets closed or removed: the main button is red.</param>
        public static DialogResult Show(IWin32Window owner, string title, string message, string okText = "OK", string cancelText = null, string thirdText = null, bool danger = false)
        {
            int y;
            using (var f = New(title, 400, out y))
            {
                y = Text(f, message, Ui.Body, Ui.Muted, y).Bottom + Ui.S(24);
                int x = f.ClientSize.Width - Pad;
                FlatButton ok = Add(f, okText, danger ? ButtonKind.Danger : ButtonKind.Primary, DialogResult.OK, ref x, y);
                f.AcceptButton = ok;
                if (cancelText != null) f.CancelButton = Add(f, cancelText, ButtonKind.Secondary, DialogResult.Cancel, ref x, y);
                if (thirdText != null) Add(f, thirdText, ButtonKind.Secondary, DialogResult.No, ref x, y);
                if (cancelText == null) f.CancelButton = ok;
                f.ClientSize = new Size(f.ClientSize.Width, ok.Bottom + Ui.S(20));
                if (owner == null) { f.StartPosition = FormStartPosition.CenterScreen; f.ShowInTaskbar = true; f.Icon = Ui.AppIcon(); }
                return f.ShowDialog(owner);
            }
        }

        /// <summary>What each shortcut does on the left, its keys drawn as keycaps on the right.</summary>
        public static void Shortcuts(IWin32Window owner, string[][] rows, string footer)
        {
            int top;
            using (var f = New("Keyboard shortcuts", 420, out top))
            {
                int rowH = Ui.S(40), w = f.ClientSize.Width, end = top + rows.Length * rowH;
                var note = Text(f, footer, Ui.Small, Ui.Muted, end + Ui.S(14));
                f.Paint += (s, e) =>
                {
                    var g = e.Graphics;
                    Ui.Smooth(g);
                    for (int i = 0; i < rows.Length; i++)
                    {
                        int y = top + i * rowH, x = w - Pad;
                        Ui.DrawText(g, rows[i][1], Ui.Body, Ui.Text, new Rectangle(Pad - Ui.S(3), y, w / 2, rowH), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                        foreach (string k in rows[i][0].Split('+').Select(k => k.Trim()).Reverse())
                        {
                            int kw = Math.Max(Ui.S(30), TextRenderer.MeasureText(k, Ui.Small).Width + Ui.S(14));
                            x -= kw;
                            DrawKey(g, k, new Rectangle(x, y + (rowH - Ui.S(26)) / 2, kw, Ui.S(26)));
                            x -= Ui.S(5);
                        }
                        using (var p = new Pen(Ui.Line)) g.DrawLine(p, Pad, y + rowH, w - Pad, y + rowH);
                    }
                };
                int x0 = w - Pad;
                var ok = Add(f, "Got it", ButtonKind.Primary, DialogResult.OK, ref x0, note.Bottom + Ui.S(18));
                f.ClientSize = new Size(w, ok.Bottom + Ui.S(20));
                f.AcceptButton = ok;
                f.CancelButton = ok;
                f.ShowDialog(owner);
            }
        }

        static void DrawKey(Graphics g, string k, Rectangle r)
        {
            var cap = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
            using (var under = Ui.Round(cap, Ui.Sf(5)))
            using (var b = new SolidBrush(Ui.LineStrong)) g.FillPath(b, under); // the key's thicker lower edge
            using (var face = Ui.Round(new RectangleF(cap.X + 1, cap.Y + 1, cap.Width - 2, cap.Height - Ui.Sf(3)), Ui.Sf(4)))
            using (var b = new SolidBrush(Ui.Raised)) g.FillPath(b, face);
            r.Height -= Ui.S(2);
            Ui.DrawText(g, k, Ui.Small, Ui.Text, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        /// <param name="better">Looked up in the background; its answer replaces the starting text unless the user has typed.</param>
        public static string Ask(IWin32Window owner, string title, string label, string value, Func<string> better = null)
        {
            int y;
            using (var f = New(title, 400, out y))
            {
                y = Text(f, label, Ui.Body, Ui.Muted, y).Bottom + Ui.S(12);
                var tb = new TextField("") { Location = new Point(Pad, y), Size = new Size(f.ClientSize.Width - Pad * 2, Ui.S(38)), Text = value };
                f.Controls.Add(tb);
                int x = f.ClientSize.Width - Pad;
                var ok = Add(f, "Save", ButtonKind.Primary, DialogResult.OK, ref x, tb.Bottom + Ui.S(22));
                f.AcceptButton = ok;
                f.CancelButton = Add(f, "Cancel", ButtonKind.Secondary, DialogResult.Cancel, ref x, ok.Top);
                f.ClientSize = new Size(f.ClientSize.Width, ok.Bottom + Ui.S(20));
                f.Shown += delegate
                {
                    tb.Box.Focus(); tb.Box.SelectAll();
                    if (better == null) return;
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        string found = better();
                        if (string.IsNullOrEmpty(found)) return;
                        try { f.BeginInvoke((Action)(() => { if (!f.IsDisposed && tb.Text == value) { tb.Text = found; tb.Box.SelectAll(); } })); }
                        catch (InvalidOperationException) { } // already closed
                    });
                };
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }
    }
}
