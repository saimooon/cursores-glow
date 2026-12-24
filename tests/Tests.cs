using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using CursoresGlow;
using Microsoft.Win32;

/// <summary>Runs against a throwaway registry key and folder: the real cursors are never touched.</summary>
static class Tests
{
    const string Key = @"Software\CursoresGlowPruebas";
    static int failed;

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FALLA ") + what);
        if (!ok) failed++;
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "sheet") { Sheet(args[1]); return 0; }
        if (args.Length == 2 && args[0] == "icon") { File.WriteAllBytes(args[1], CursorFile.Icon(Look.RainbowOf(Style.Gamer))); return 0; }
        if (args.Length == 2 && args[0] == "light") { Light(args[1]); return 0; }
        if (args.Length == 2 && args[0] == "trace") { Trace(args[1]); return 0; }
        if (args.Length == 2 && args[0] == "shapes") { Shapes(args[1]); return 0; }
        if (args.Length == 2 && args[0] == "window") { Window(args[1]); return 0; }
        string dir = Path.Combine(Path.GetTempPath(), "CursoresGlowPruebas-" + Guid.NewGuid().ToString("N"));
        try { Files(dir); Sizes(dir); Names(); Registry_(dir); }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(Key, false);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        Console.WriteLine(failed == 0 ? "Todo bien" : failed + " fallas");
        return failed == 0 ? 0 : 1;
    }

    static void Files(string dir)
    {
        Directory.CreateDirectory(dir);
        foreach (Style style in Enum.GetValues(typeof(Style)))
            foreach (Look look in new[] { new Look(style, Color.Red), Look.RainbowOf(style), Look.FlowOf(style) })
            {
                bool all = true;
                foreach (Role role in Role.All)
                {
                    string file = Path.Combine(dir, CursorFile.FileName(role.Key, look));
                    File.WriteAllBytes(file, CursorFile.Build(role.Key, look, 1));
                    IntPtr cursor = LoadCursorFromFile(file);
                    IconInfo info;
                    if (cursor == IntPtr.Zero || !GetIconInfo(cursor, out info) || info.IsIcon) { all = false; Console.WriteLine("  " + file); continue; }
                    DeleteObject(info.Mask); DeleteObject(info.Color);
                    // A second frame exists only when Windows really read it as an animation.
                    uint rate, steps;
                    if (CursorFile.Moves(role.Key, look) && (GetCursorFrameInfo(cursor, 0, 1, out rate, out steps) == IntPtr.Zero || steps != CursorFile.FramesOf(look)))
                    { all = false; Console.WriteLine("  animación " + file); }
                    DestroyCursor(cursor);
                    using (Bitmap bmp = Renderer.Draw(role.Key, look, 32, 0))
                    {
                        int solid = 0;
                        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) if (bmp.GetPixel(x, y).A > 200) solid++;
                        if (solid < 20) { all = false; Console.WriteLine("  casi vacío " + file); }
                    }
                }
                Check(all, "Windows abre los 17 cursores: " + look.SchemeName);
            }
    }

    static void Sizes(string dir)
    {
        foreach (float scale in PointerSize.Scales)
        {
            bool all = true;
            foreach (string role in new[] { "Arrow", "Wait" })
            {
                var look = new Look(Style.Gamer, Color.Red);
                int side = PointerSize.Pixels(scale);
                string file = Path.Combine(dir, CursorFile.FileName(role, look));
                File.WriteAllBytes(file, CursorFile.Build(role, look, scale));
                IntPtr cursor = LoadImage(IntPtr.Zero, file, 2, side, side, 0x10);
                IconInfo info;
                if (cursor == IntPtr.Zero || !GetIconInfo(cursor, out info)) { all = false; continue; }
                using (Bitmap b = Image.FromHbitmap(info.Color)) all &= b.Width == side;
                int hot = role == "Arrow" ? 4 : 16;
                all &= Math.Abs(info.X - hot * scale) <= 1;
                DeleteObject(info.Mask); DeleteObject(info.Color); DestroyCursor(cursor);
            }
            Check(all, "tamaño " + PointerSize.Label(scale) + ": medida y punta correctas");
        }
        Check(PointerSize.Parse("1,75") == 1.75f && PointerSize.Parse("2.5") == 2.5f && PointerSize.Parse("9") == 0 && PointerSize.Parse("x") == 0, "tamaño por texto");
    }

    static void Names()
    {
        Check(Look.Parse("gamer", "indigo").ColorName == "Índigo", "color por nombre, sin tilde");
        Check(Look.Parse("CLARO", "#12ab34").Slug == "claro-12ab34", "color hexadecimal");
        Check(Look.Parse("oscuro", "arcoiris").Rainbow && !Look.Parse("oscuro", "RGB 1").Flow && Look.Parse("claro", "rgb2").Flow, "RGB 1 y RGB 2");
        Check(Look.Parse("nada", "rojo") == null && Look.Parse("claro", "../x") == null && Look.Parse("7", "rojo") == null, "rechaza lo desconocido");
    }

    static void Registry_(string dir)
    {
        string root = Path.Combine(dir, "raiz");
        var installer = new Installer(Key + @"\Cursors", Key + @"\Propio", root, root, false);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key + @"\Cursors"))
        {
            k.SetValue("", "Mi set");
            k.SetValue("Arrow", @"%SystemRoot%\cursors\mio.cur", RegistryValueKind.ExpandString);
            k.SetValue("Hand", @"C:\otro\mano.cur", RegistryValueKind.String);
            k.SetValue("Scheme Source", 2, RegistryValueKind.DWord);
            k.SetValue("CursorBaseSize", 48, RegistryValueKind.DWord);
        }
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key + @"\Cursors\Schemes")) k.SetValue("Mi set", "a,b,c");
        string before = Dump();

        installer.Install(new Look(Style.Oscuro, Color.Lime), 1);
        installer.Install(new Look(Style.Gamer, Color.Red), 1.75f);
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + @"\Cursors"))
        {
            bool exist = true;
            foreach (Role r in Role.All) exist &= File.Exists((string)k.GetValue(r.Key));
            Check((int)k.GetValue("CursorBaseSize") == 56, "guarda el tamaño elegido");
            Check(exist, "cada cursor registrado existe en disco");
            using (RegistryKey s = k.OpenSubKey("Schemes"))
            {
                Check(s.ValueCount == 3 && (string)s.GetValue("Mi set") == "a,b,c", "los esquemas ajenos siguen iguales");
                Check(((string)s.GetValue(new Look(Style.Gamer, Color.Red).SchemeName)).Split(',').Length == 17, "el esquema lista 17 cursores");
            }
        }
        Check(installer.InUse && installer.HasBackup, "detecta que están en uso");
        installer.Uninstall();
        Check(Dump() == before, "desinstalar deja el registro idéntico, incluso tras dos instalaciones");
        Check(!Directory.Exists(root) && !installer.HasBackup, "desinstalar borra lo propio");

        // Someone who installed 1.1, which did not keep the size, and then this version
        installer.Install(new Look(Style.Claro, Color.Red), 1);
        using (RegistryKey own = Registry.CurrentUser.OpenSubKey(Key + @"\Propio", true)) own.DeleteValue("TamanoGuardado");
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + @"\Propio\Anterior", true)) k.DeleteValue("CursorBaseSize");
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + @"\Cursors", true)) k.SetValue("CursorBaseSize", 48, RegistryValueKind.DWord);
        installer.Install(new Look(Style.Claro, Color.Red), 3);
        installer.Install(new Look(Style.Claro, Color.Red), 2);
        installer.Uninstall();
        Check(Dump() == before, "actualizar desde 1.1 también recupera el tamaño de antes");

        installer.Install(new Look(Style.Claro, Color.Blue), 1);
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + @"\Cursors", true))
            foreach (Role r in Role.All) k.SetValue(r.Key, @"C:\nuevo\" + r.Key + ".cur");
        installer.Uninstall();
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + @"\Cursors"))
            Check((string)k.GetValue("Arrow") == @"C:\nuevo\Arrow.cur", "si la persona eligió otros después, se respetan");
    }

    static string Dump()
    {
        var text = new System.Text.StringBuilder();
        foreach (string path in new[] { @"\Cursors", @"\Cursors\Schemes" })
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + path))
            {
                string[] names = k.GetValueNames();
                Array.Sort(names, StringComparer.Ordinal);
                foreach (string n in names)
                    text.AppendLine(path + "|" + n + "|" + k.GetValueKind(n) + "|" + k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
            }
        return text.ToString();
    }

    /// <summary>Picture of the window, taken off screen.</summary>
    static void Window(string file)
    {
        System.Windows.Forms.Application.EnableVisualStyles();
        using (var form = new MainForm(new Installer(Key, Key, "x", "x", false)))
        {
            form.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            form.Location = new Point(-5000, -5000);
            form.ShowInTaskbar = false;
            form.Show();
            System.Windows.Forms.Application.DoEvents();
            using (var bmp = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bmp, new Rectangle(Point.Empty, form.Size));
                Point corner = form.PointToScreen(Point.Empty);
                var client = new Rectangle(corner.X - form.Left, corner.Y - form.Top, form.ClientSize.Width, form.ClientSize.Height);
                using (Bitmap inside = bmp.Clone(client, bmp.PixelFormat)) inside.Save(file);
            }
        }
    }

    /// <summary>The shapes as data for the web page, in hundredths of a unit: it draws the same cursors.</summary>
    static void Shapes(string file)
    {
        var js = new System.Text.StringBuilder("/* Generado por build.ps1 de cursores-glow. No editar a mano. */\nself.GLOW_SHAPES={");
        foreach (Style style in new[] { Style.Oscuro, Style.Gamer })
        {
            js.Append(style == Style.Gamer ? "},\nangular:{" : "\nround:{");
            for (int i = 0; i < Role.All.Length; i++)
                using (Glyph g = Glyph.For(Role.All[i].Key, style))
                {
                    js.Append(i == 0 ? "\n" : ",\n").Append(Role.All[i].Key).Append(":{h:[" + N(g.Hot.X) + "," + N(g.Hot.Y) + "],p:[");
                    for (int k = 0; k < g.Parts.Count; k++)
                    {
                        Part p = g.Parts[k];
                        bool closed = p.Width == 0 || (p.Path.PathTypes[p.Path.PointCount - 1] & 0x80) != 0;
                        p.Path.Flatten(null, 0.03f);
                        js.Append((k == 0 ? "[" : ",[") + (int)p.Kind + "," + N(p.Width) + "," + (closed ? 1 : 0) + ",").Append(Flat(p.Path.PathPoints)).Append("]");
                    }
                    js.Append("]");
                    if (g.Spins) js.Append(",s:[" + N(g.SpinCenter.X) + "," + N(g.SpinCenter.Y) + "," + N(g.SpinRadius) + "," + N(g.SpinWidth) + "]");
                    if (style == Style.Gamer)
                    {
                        js.Append(",c:[");
                        var lines = Contour.Of(Role.All[i].Key, style, Renderer.TraceGrow);
                        for (int k = 0; k < lines.Count; k++) js.Append(k == 0 ? "" : ",").Append(Flat(lines[k]));
                        js.Append("]");
                    }
                    js.Append("}");
                }
        }
        File.WriteAllText(file, js.Append("}};\n").ToString());
    }

    static string N(float v) { return ((int)Math.Round(v * 100)).ToString(); }

    static string Flat(PointF[] points)
    {
        var text = new System.Text.StringBuilder("[");
        for (int i = 0; i < points.Length; i++) text.Append(i == 0 ? "" : ",").Append(N(points[i].X)).Append(",").Append(N(points[i].Y));
        return text.Append("]").ToString();
    }

    /// <summary>The light going around, on both backgrounds, large and at real size.</summary>
    static void Trace(string file)
    {
        const int cell = 136;
        string[] roles = { "Arrow", "Hand", "Wait", "SizeAll" };
        using (var bmp = new Bitmap(cell * 8, cell * roles.Length * 2))
        {
            using (Graphics g = Graphics.FromImage(bmp))
                for (int y = 0; y < roles.Length * 2; y++)
                    for (int x = 0; x < 8; x++)
                    {
                        Look look = y < roles.Length ? Look.RainbowOf(Style.Gamer) : Look.FlowOf(Style.Gamer);
                        string role = roles[y % roles.Length];
                        using (var bg = new SolidBrush(x % 2 == 0 ? Color.White : Color.FromArgb(24, 26, 32))) g.FillRectangle(bg, x * cell, y * cell, cell, cell);
                        using (Bitmap c = Renderer.Draw(role, look, 96, x / 8f)) g.DrawImage(c, new Rectangle(x * cell + 4, y * cell + 4, 96, 96));
                        using (Bitmap c = Renderer.Draw(role, look, 32, x / 8f)) g.DrawImage(c, new Rectangle(x * cell + 102, y * cell + 102, 32, 32));
                    }
            bmp.Save(file);
        }
    }

    /// <summary>The light style in every color, on both backgrounds, large and at real size.</summary>
    static void Light(string file)
    {
        string[] colors = { "verde", "amarillo", "lima", "ambar", "cian", "turquesa", "azul", "rojo", "blanco", "negro", "arcoiris" };
        string[] roles = { "Arrow", "Hand", "IBeam", "Wait" };
        using (var bmp = new Bitmap(colors.Length * 104, 2 * 4 * 72))
        {
            using (Graphics g = Graphics.FromImage(bmp))
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < colors.Length; x++)
                    {
                        using (var bg = new SolidBrush(y < 4 ? Color.White : Color.FromArgb(12, 13, 19))) g.FillRectangle(bg, x * 104, y * 72, 104, 72);
                        Look look = Look.Parse("claro", colors[x]);
                        using (Bitmap c = Renderer.Draw(roles[y % 4], look, 64, 0.1f)) g.DrawImage(c, new Rectangle(x * 104 + 2, y * 72 + 4, 64, 64));
                        using (Bitmap c = Renderer.Draw(roles[y % 4], look, 32, 0.1f)) g.DrawImage(c, new Rectangle(x * 104 + 68, y * 72 + 20, 32, 32));
                    }
            bmp.Save(file);
        }
    }

    /// <summary>One image with the three styles on light and dark backgrounds.</summary>
    static void Sheet(string file)
    {
        const int cell = 72, size = 64;
        var looks = new[] { Look.Parse("claro", "azul"), Look.Parse("oscuro", "azul"), Look.Parse("gamer", "azul"),
            Look.Parse("claro", "amarillo"), Look.Parse("oscuro", "rojo"), Look.Parse("gamer", "verde"),
            Look.RainbowOf(Style.Claro), Look.RainbowOf(Style.Oscuro), Look.RainbowOf(Style.Gamer), Look.Parse("claro", "negro"), Look.Parse("oscuro", "blanco"), Look.Parse("oscuro", "negro") };
        using (var bmp = new Bitmap(cell * 17, cell * looks.Length))
        {
            using (Graphics g = Graphics.FromImage(bmp))
                for (int y = 0; y < looks.Length; y++)
                {
                    using (var bg = new SolidBrush(y / 3 % 2 == 0 ? Color.White : Color.FromArgb(24, 26, 32))) g.FillRectangle(bg, 0, y * cell, bmp.Width, cell);
                    for (int x = 0; x < 17; x++)
                        using (Bitmap c = Renderer.Draw(Role.All[x].Key, looks[y], size, 0.1f)) g.DrawImage(c, new Rectangle(x * cell + 4, y * cell + 4, size, size));
                }
            bmp.Save(file);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct IconInfo { public bool IsIcon; public int X, Y; public IntPtr Mask, Color; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr module, string file, uint type, int w, int h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadCursorFromFile(string file);
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr icon, out IconInfo info);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);
    [DllImport("user32.dll")] static extern IntPtr GetCursorFrameInfo(IntPtr cursor, uint reserved, uint step, out uint rate, out uint steps);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
}
