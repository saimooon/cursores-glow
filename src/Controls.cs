using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CursoresGlow
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(15, 17, 23), Card = Color.FromArgb(27, 30, 39),
            Line = Color.FromArgb(52, 57, 71), Text = Color.FromArgb(240, 242, 247), Muted = Color.FromArgb(160, 167, 184),
            Paper = Color.FromArgb(247, 248, 251), Ink = Color.FromArgb(90, 97, 112);

        static float scale;
        public static float Scale
        {
            get
            {
                if (scale == 0) using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
                return scale;
            }
        }
        public static int Px(float v) { return (int)Math.Round(v * Scale); }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            float d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>A radio button drawn by us: keyboard and screen readers work as in any other.</summary>
    abstract class Pick : RadioButton
    {
        protected Pick()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            AutoSize = false;
            BackColor = Theme.Back;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Draw(e.Graphics);
        }

        protected abstract void Draw(Graphics g);
    }

    class StylePick : Pick
    {
        public readonly Style Style;
        Look look;
        public Look Look { set { look = value; Invalidate(); } }

        public StylePick(Style style) { Style = style; Text = AccessibleName = style.ToString(); }

        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(1.5f, 1.5f, Width - 4, Height - 4);
            using (GraphicsPath p = Theme.Round(r, Theme.Px(10)))
            using (var fill = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Checked ? Theme.Text : Theme.Line, Theme.Px(Checked || Focused ? 2 : 1)))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
            }
            int size = Theme.Px(48);
            if (look != null)
                using (Bitmap b = Renderer.Draw("Arrow", look, size, 0.95f)) g.DrawImage(b, new Rectangle((Width - size) / 2, Theme.Px(9), size, size));
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, Height - Theme.Px(31), Width, Theme.Px(24)),
                Checked ? Theme.Text : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    class SizePick : Pick
    {
        public readonly float Factor;

        public SizePick(float scale) { Factor = scale; Text = PointerSize.Label(scale); AccessibleName = "Tamaño " + Text; }

        protected override void Draw(Graphics g)
        {
            using (GraphicsPath p = Theme.Round(new RectangleF(1.5f, 1.5f, Width - 4, Height - 4), Theme.Px(7)))
            using (var fill = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Checked ? Theme.Text : Theme.Line, Theme.Px(Checked || Focused ? 2 : 1)))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Checked ? Theme.Text : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    class ColorPick : Pick
    {
        public enum Kind { Fixed, Rainbow, Flow, Custom }
        public readonly Kind What;
        public Color Value { get; set; }

        public ColorPick(Kind what, string name, Color value) { What = what; AccessibleName = name; Value = value; }

        protected override void Draw(Graphics g)
        {
            float gap = Theme.Px(5);
            var dot = new RectangleF(gap, gap, Width - 2 * gap - 1, Height - 2 * gap - 1);
            if (What == Kind.Rainbow || What == Kind.Flow) // the second one shows its few neighboring colors, there and back
                for (int i = 0; i < 60; i++)
                    using (var b = new SolidBrush(FromHue(What == Kind.Rainbow ? i * 6 : 190 + 4 * Math.Min(i, 59 - i)))) g.FillPie(b, dot.X, dot.Y, dot.Width, dot.Height, i * 6 - 90, 7);
            else
                using (var b = new SolidBrush(What == Kind.Custom && Value.IsEmpty ? Theme.Card : Value)) g.FillEllipse(b, dot);
            using (var pen = new Pen(Theme.Line, 1)) g.DrawEllipse(pen, dot);
            if (What == Kind.Custom)
            {
                float c = Width / 2f - 0.5f, a = Theme.Px(6);
                bool pale = !Value.IsEmpty && new Look(Style.Claro, Value).Luminance > 0.6f;
                using (var pen = new Pen(pale ? Color.Black : Color.White, Theme.Px(2))) { g.DrawLine(pen, c - a, c, c + a, c); g.DrawLine(pen, c, c - a, c, c + a); }
            }
            if (Checked || Focused)
                using (var pen = new Pen(Checked ? Theme.Text : Theme.Muted, Theme.Px(2))) g.DrawEllipse(pen, 1.5f, 1.5f, Width - 4, Height - 4);
        }

        static Color FromHue(int h)
        {
            float x = 1 - Math.Abs(h / 60f % 2 - 1);
            int hi = 255, mid = (int)(40 + 215 * x), lo = 40;
            switch (h / 60)
            {
                case 0: return Color.FromArgb(hi, mid, lo);
                case 1: return Color.FromArgb(mid, hi, lo);
                case 2: return Color.FromArgb(lo, hi, mid);
                case 3: return Color.FromArgb(lo, mid, hi);
                case 4: return Color.FromArgb(mid, lo, hi);
                default: return Color.FromArgb(hi, lo, mid);
            }
        }
    }

    /// <summary>All the cursors of a look. The mouse becomes the cursor it is over, without installing anything.</summary>
    class Preview : Control
    {
        const int Columns = 6;
        static readonly string[] OnDark = { "Arrow", "Hand", "IBeam", "Wait", "SizeAll", "Crosshair" };

        readonly string temp = Path.Combine(Path.GetTempPath(), "CursoresGlow-" + Guid.NewGuid().ToString("N"));
        readonly Dictionary<string, Bitmap> frames = new Dictionary<string, Bitmap>();
        readonly Dictionary<string, Cursor> cursors = new Dictionary<string, Cursor>();
        readonly HashSet<string> building = new HashSet<string>();
        readonly Timer timer = new Timer { Interval = 50 };
        Look look;
        float scale = 1;
        int frame, turn;
        string over;

        public Preview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Back;
            AccessibleName = "Muestra de los cursores";
            timer.Tick += delegate { Advance(); };
            timer.Start();
        }

        void Advance()
        {
            if (look == null) return;
            frame = (frame + 1) % CursorFile.FramesOf(look);
            Invalidate();
        }

        /// <summary>Only for the cursor under the mouse and the strip at real size.</summary>
        public float Factor { set { scale = value; if (look != null) Look = look; } }

        public Look Look
        {
            set
            {
                look = value;
                timer.Interval = look.Traced ? 66 : 50;
                frame = 0;
                turn++;
                Forget();
                Invalidate();
                Hover();
            }
        }

        void Forget()
        {
            Cursor = Cursors.Default;
            foreach (Bitmap b in frames.Values) b.Dispose();
            foreach (Cursor c in cursors.Values) { IntPtr h = c.Handle; c.Dispose(); DestroyCursor(h); }
            frames.Clear();
            cursors.Clear();
            building.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                turn++;
                timer.Dispose();
                Forget();
                try { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            base.Dispose(disposing);
        }

        int Tile { get { return Width / Columns; } }
        int LightHeight { get { return Tile * 3 + Theme.Px(16); } }
        int DarkTop { get { return LightHeight + Theme.Px(12); } }

        IEnumerable<KeyValuePair<string, Rectangle>> Tiles()
        {
            for (int i = 0; i < Role.All.Length; i++)
                yield return new KeyValuePair<string, Rectangle>(Role.All[i].Key,
                    new Rectangle(i % Columns * Tile, Theme.Px(8) + i / Columns * Tile, Tile, Tile));
            for (int i = 0; i < OnDark.Length; i++)
                yield return new KeyValuePair<string, Rectangle>(OnDark[i], new Rectangle(i * Tile, DarkTop + Theme.Px(8), Tile, Tile));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Theme.Round(new RectangleF(0, 0, Width - 1, LightHeight), Theme.Px(14)))
            using (var b = new SolidBrush(Theme.Paper)) g.FillPath(b, p);
            using (GraphicsPath p = Theme.Round(new RectangleF(0, DarkTop, Width - 1, Tile + Theme.Px(16)), Theme.Px(14)))
            using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
            if (look == null) return;

            int size = Theme.Px(48);
            DrawRealSize(g);
            foreach (KeyValuePair<string, Rectangle> t in Tiles())
            {
                bool dark = t.Value.Y >= DarkTop;
                g.DrawImage(FrameOf(t.Key, size), new Rectangle(t.Value.X + (Tile - size) / 2, t.Value.Y + Theme.Px(6), size, size));
                TextRenderer.DrawText(g, LabelOf(t.Key), Font, new Rectangle(t.Value.X, t.Value.Bottom - Theme.Px(24), Tile, Theme.Px(20)),
                    dark ? Theme.Muted : Theme.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        int RealTop { get { return DarkTop + Tile + Theme.Px(16 + 12); } }

        /// <summary>The most used ones, as large as they will be on the screen.</summary>
        void DrawRealSize(Graphics g)
        {
            var strip = new RectangleF(0, RealTop, Width - 1, Height - RealTop - 1);
            using (GraphicsPath p = Theme.Round(strip, Theme.Px(14)))
            using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
            TextRenderer.DrawText(g, "Tamaño real", Font, new Rectangle(Theme.Px(16), RealTop, Theme.Px(90), (int)strip.Height), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            int side = Theme.Px(PointerSize.Base * scale), step = (Width - Theme.Px(120)) / 4;
            for (int i = 0; i < 4; i++)
                g.DrawImage(FrameOf(OnDark[i], side), new Rectangle(Theme.Px(108) + i * step + (step - side) / 2, RealTop + ((int)strip.Height - side) / 2, side, side));
        }

        static string LabelOf(string key)
        {
            foreach (Role r in Role.All) if (r.Key == key) return r.Label;
            return key;
        }

        Bitmap FrameOf(string role, int size)
        {
            int f = CursorFile.Moves(role, look) ? frame : 0;
            string id = role + f + "/" + size;
            Bitmap b;
            if (!frames.TryGetValue(id, out b)) frames[id] = b = Renderer.Draw(role, look, size, f / (float)CursorFile.FramesOf(look));
            return b;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string now = null;
            foreach (KeyValuePair<string, Rectangle> t in Tiles()) if (t.Value.Contains(e.Location)) { now = t.Key; break; }
            if (now == over) return;
            over = now;
            Hover();
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = null; }

        void Hover()
        {
            if (over == null || look == null) { Cursor = Cursors.Default; return; }
            Cursor ready;
            if (cursors.TryGetValue(over, out ready)) { Cursor = ready; return; }
            if (!IsHandleCreated || !building.Add(over)) return;

            string role = over;
            Look wanted = look;
            float size = scale;
            int mine = turn;
            Task.Factory.StartNew(delegate
            {
                string file = Path.Combine(temp, mine + "-" + CursorFile.FileName(role, wanted));
                try
                {
                    Directory.CreateDirectory(temp);
                    File.WriteAllBytes(file, CursorFile.Build(role, wanted, size));
                    BeginInvoke((Action)delegate { Loaded(role, file, mine, size); });
                }
                catch (IOException) { }                  // no trial cursor: the drawing is still there
                catch (UnauthorizedAccessException) { }
                catch (InvalidOperationException) { }    // the window closed meanwhile
            });
        }

        void Loaded(string role, string file, int mine, float size)
        {
            if (mine != turn) return;
            const uint cursor = 2, fromFile = 0x10;
            int side = Theme.Px(PointerSize.Base * size);
            IntPtr handle = LoadImage(IntPtr.Zero, file, cursor, side, side, fromFile);
            if (handle == IntPtr.Zero) return;
            cursors[role] = new Cursor(handle);
            if (over == role) Cursor = cursors[role];
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr module, string file, uint type, int w, int h, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);
    }
}
