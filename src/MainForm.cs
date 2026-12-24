using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CursoresGlow
{
    public class MainForm : Form
    {
        readonly Installer installer;
        readonly Preview preview = new Preview();
        readonly List<StylePick> styles = new List<StylePick>();
        readonly List<SizePick> sizes = new List<SizePick>();
        readonly List<ColorPick> colors = new List<ColorPick>();
        readonly Label colorName, status;
        readonly Button install, restore, remove;
        bool busy;

        public MainForm(Installer installer)
        {
            this.installer = installer;
            Text = "Cursores Glow";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9.75f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Theme.Px(908), Theme.Px(660));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (ArgumentException) { }

            AddLabel("Cursores Glow", 24, 16, 520, 38, new Font("Segoe UI Semibold", 18f), Theme.Text);
            AddLabel("Pasa el mouse por la muestra para probarlos antes de instalar.", 26, 54, 520, 24, Font, Theme.Muted);
            preview.Font = new Font("Segoe UI", 8.25f);
            Place(preview, 24, 88, 528, 548);

            AddLabel("Estilo", 580, 24, 300, 22, new Font("Segoe UI Semibold", 10.5f), Theme.Text);
            var stylePanel = new Panel();
            Place(stylePanel, 580, 50, 304, 96);
            foreach (Style s in Enum.GetValues(typeof(Style)))
            {
                var pick = new StylePick(s) { Checked = s == Style.Oscuro };
                pick.SetBounds(Theme.Px(styles.Count * 104), 0, Theme.Px(96), Theme.Px(96));
                pick.CheckedChanged += delegate { if (pick.Checked) Changed(); };
                styles.Add(pick);
                stylePanel.Controls.Add(pick);
            }

            AddLabel("Color", 580, 164, 60, 22, new Font("Segoe UI Semibold", 10.5f), Theme.Text);
            colorName = AddLabel("", 644, 164, 240, 22, Font, Theme.Muted);
            colorName.TextAlign = ContentAlignment.TopRight;
            var colorPanel = new Panel();
            Place(colorPanel, 575, 190, 314, 156);
            foreach (Swatch s in Look.Swatches) AddColor(colorPanel, new ColorPick(ColorPick.Kind.Fixed, s.Name, s.Color));
            AddColor(colorPanel, new ColorPick(ColorPick.Kind.Rainbow, Look.RainbowName, Color.White));
            AddColor(colorPanel, new ColorPick(ColorPick.Kind.Flow, Look.FlowName, Color.White));
            ColorPick custom = AddColor(colorPanel, new ColorPick(ColorPick.Kind.Custom, "Elegir otro color", Color.Empty));
            custom.Click += delegate { ChooseCustom(custom); };

            AddLabel("Tamaño", 580, 360, 300, 22, new Font("Segoe UI Semibold", 10.5f), Theme.Text);
            var sizePanel = new Panel();
            Place(sizePanel, 578, 386, 310, 40);
            foreach (float scale in PointerSize.Scales)
            {
                var pick = new SizePick(scale) { Checked = scale == 1 };
                pick.SetBounds(Theme.Px(sizes.Count * 52), 0, Theme.Px(48), Theme.Px(38));
                pick.CheckedChanged += delegate { if (pick.Checked) preview.Factor = pick.Factor; };
                sizes.Add(pick);
                sizePanel.Controls.Add(pick);
            }

            install = AddButton("Instalar y usar", 580, 446, 304, 46, true);
            install.Font = new Font("Segoe UI Semibold", 11.5f);
            install.Click += delegate { Install(); };
            restore = AddButton("Volver a mis cursores de antes", 580, 502, 304, 36, false);
            restore.Click += delegate { Do(delegate { installer.Restore(); }, "Listo: volvieron tus cursores de antes."); };
            remove = AddButton("Quitar todo lo instalado", 580, 546, 304, 30, false);
            remove.FlatAppearance.BorderSize = 0;
            remove.Click += delegate { Remove(); };
            status = AddLabel("Solo cambia tu usuario. Los cursores que ya tienes no se borran.", 580, 588, 304, 48, new Font("Segoe UI", 9f), Theme.Muted);

            colors[8].Checked = true;
            Refresh_();
            ActiveControl = install;
        }

        Look Current
        {
            get
            {
                Style style = styles.Find(delegate(StylePick s) { return s.Checked; }).Style;
                ColorPick c = colors.Find(delegate(ColorPick p) { return p.Checked; });
                if (c == null) return null;
                if (c.What == ColorPick.Kind.Rainbow) return Look.RainbowOf(style);
                if (c.What == ColorPick.Kind.Flow) return Look.FlowOf(style);
                return c.Value.IsEmpty ? null : new Look(style, c.Value);
            }
        }

        void Changed()
        {
            Look look = Current;
            if (look == null) return;
            colorName.Text = look.ColorName;
            preview.Look = look;
            foreach (StylePick s in styles) s.Look = look.Flow ? Look.FlowOf(s.Style) : look.Rainbow ? Look.RainbowOf(s.Style) : new Look(s.Style, look.Accent);
        }

        void ChooseCustom(ColorPick custom)
        {
            using (var dialog = new ColorDialog { FullOpen = true, Color = custom.Value.IsEmpty ? Color.OrangeRed : custom.Value })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) custom.Value = dialog.Color;
                else if (custom.Value.IsEmpty) { colors[8].Checked = true; return; }
            }
            custom.Invalidate();
            Changed();
        }

        void Install()
        {
            Look look = Current;
            if (look == null) return;
            float scale = sizes.Find(delegate(SizePick s) { return s.Checked; }).Factor;
            Do(delegate { installer.Install(look, scale); },
                "Listo: ya estás usando " + look.Style + " " + look.ColorName + " en " + PointerSize.Label(scale) + ".");
        }

        void Remove()
        {
            DialogResult answer = MessageBox.Show(this, "Se borrarán los cursores que instaló este programa. "
                + "Si estás usando uno, vuelves a los que tenías antes.", "Quitar todo", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.OK) Do(installer.Uninstall, "Listo: no queda nada instalado.");
        }

        async void Do(Action work, string done)
        {
            busy = true;
            Refresh_();
            status.Text = "Un momento…";
            string message = done;
            try { await Task.Factory.StartNew(work); }
            catch (Exception e) { message = "No se pudo: " + e.Message; }
            busy = false;
            status.Text = message;
            Refresh_();
        }

        void Refresh_()
        {
            install.Enabled = !busy;
            restore.Enabled = !busy && installer.HasBackup && installer.InUse;
            remove.Enabled = !busy && (installer.HasBackup || installer.HasFiles);
            UseWaitCursor = busy;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            base.OnFormClosing(e);
        }

        void Place(Control c, int x, int y, int w, int h)
        {
            c.SetBounds(Theme.Px(x), Theme.Px(y), Theme.Px(w), Theme.Px(h));
            Controls.Add(c);
        }

        Label AddLabel(string text, int x, int y, int w, int h, Font font, Color color)
        {
            var label = new Label { Text = text, Font = font, ForeColor = color };
            Place(label, x, y, w, h);
            return label;
        }

        ColorPick AddColor(Panel panel, ColorPick pick)
        {
            pick.SetBounds(Theme.Px(colors.Count % 6 * 52), Theme.Px(colors.Count / 6 * 52), Theme.Px(46), Theme.Px(46));
            pick.CheckedChanged += delegate { if (pick.Checked) Changed(); };
            colors.Add(pick);
            panel.Controls.Add(pick);
            return pick;
        }

        Button AddButton(string text, int x, int y, int w, int h, bool primary)
        {
            var b = new FlatButton { Text = text, FlatStyle = FlatStyle.Flat, BackColor = primary ? Theme.Text : Theme.Back,
                ForeColor = primary ? Theme.Back : Theme.Text };
            b.FlatAppearance.BorderColor = Theme.Line;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.White : Theme.Card;
            b.FlatAppearance.MouseDownBackColor = primary ? Theme.Muted : Theme.Line;
            Place(b, x, y, w, h);
            return b;
        }

        /// <summary>Windows draws disabled text in a color that cannot be read on this background.</summary>
        class FlatButton : Button
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Enabled) return;
                e.Graphics.Clear(BackColor == Theme.Text ? Theme.Line : BackColor);
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.FromArgb(110, 117, 134),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
