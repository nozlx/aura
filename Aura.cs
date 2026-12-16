// Aura: passt Farben, Taskleiste und Desktop-Symbole an den Hintergrund an.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.Run(new AuraForm());
    }
}

class Pack
{
    public string Name, Shape;
    public Color[] Colors; // null = aus dem Hintergrund
    public bool Split;

    static Pack Make(string name, string shape, bool split, int a, int b, int c)
    {
        Color[] colors = { Color.FromArgb(255, Color.FromArgb(a)), Color.FromArgb(255, Color.FromArgb(b)), Color.FromArgb(255, Color.FromArgb(c)) };
        return new Pack { Name = name, Shape = shape, Split = split, Colors = colors };
    }

    public static readonly Pack[] All =
    {
        new Pack { Name = "Dein Bild", Shape = "Aus dem Weg", Split = true },
        Make("Doom", "Rahmen", true, 0x5BE36A, 0x1F7A3D, 0xB9C4C9),
        Make("Silver Surfer", "Kreis", true, 0xF4F8FF, 0x9FB4D0, 0x5B6FA8),
        Make("Blutmond", "Kreis", true, 0xFF3B3B, 0xA10F2B, 0xFFB08A),
        Make("Synthwave", "Blitz", false, 0xFF2E9A, 0x8A2BFF, 0x24D8FF),
        Make("Goldrausch", "Stern", true, 0xFFE27A, 0xE5A823, 0x9C5A12),
        Make("Kirschblüte", "Herz", true, 0xFFC4DC, 0xFF7FAE, 0xC2456F),
        Make("Tiefsee", "Aus dem Weg", false, 0x4CF0E0, 0x1487C9, 0x0B2F73)
    };
}

class AuraForm : Form
{
    readonly Bitmap wall, backdrop;
    readonly Color[] fromWall;
    readonly Rectangle area = Screen.PrimaryScreen.WorkingArea, screen = Screen.PrimaryScreen.Bounds;
    readonly int count;
    readonly Size cell;
    readonly Rectangle preview = new Rectangle(28, 84, 704, 396);
    readonly List<Button> shapes = new List<Button>();
    readonly List<Bitmap> images = new List<Bitmap>();
    readonly CheckBox doTaskbar, doWindows;
    readonly Button apply, undo;
    readonly TrackBar size;
    readonly Label note;

    Pack pack = Pack.All[0];
    Color[] colors;
    string shape = "Aus dem Weg";
    PointF center;
    List<PointF> spots = new List<PointF>();

    public AuraForm()
    {
        wall = Wallpaper.Load();
        fromWall = Palette.FromImage(wall);
        colors = fromWall;
        center = new PointF(area.X + area.Width / 2f, area.Y + area.Height / 2f);
        string trouble = "";
        try { count = DesktopIcons.Count(); cell = DesktopIcons.Spacing(); images = DesktopIcons.Images(); }
        catch (Exception) { count = 0; cell = new Size(76, 100); trouble = "Desktop-Symbole sind gerade nicht erreichbar."; }

        Text = "Aura";
        Icon = MakeIcon();
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(1000, 700);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        ForeColor = Color.White;

        // Das Fenster trägt selbst den Hintergrund, stark abgedunkelt und unscharf
        backdrop = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        using (Bitmap tiny = new Bitmap(24, 16, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
        {
            using (Graphics g = Graphics.FromImage(tiny)) g.DrawImage(wall, 0, 0, 24, 16);
            using (Graphics g = Graphics.FromImage(backdrop))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (System.Drawing.Imaging.ImageAttributes edge = new System.Drawing.Imaging.ImageAttributes())
                {
                    edge.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(tiny, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), 0, 0, 24, 16, GraphicsUnit.Pixel, edge);
                }
                using (Brush dark = new SolidBrush(Color.FromArgb(188, 8, 9, 12))) g.FillRectangle(dark, 0, 0, backdrop.Width, backdrop.Height);
            }
        }

        for (int i = 0; i < Form2D.Names.Length; i++)
        {
            string name = Form2D.Names[i];
            Button b = Flat(name, 758 + i % 2 * 110, 112 + i / 2 * 44, i == 6 ? 214 : 104, 38);
            b.Click += delegate { shape = name; Changed(); };
            shapes.Add(b);
        }
        size = new TrackBar { Minimum = 40, Maximum = 100, Value = 90, TickStyle = TickStyle.None, AutoSize = false, Bounds = new Rectangle(752, 320, 226, 28), BackColor = Color.FromArgb(20, 21, 26), AccessibleName = "Größe der Form" };
        size.ValueChanged += delegate { Changed(); };
        Controls.Add(size);
        doTaskbar = Check("Taskleiste anpassen", 376, TaskbarLink.Folder() != null);
        doTaskbar.Enabled = doTaskbar.Checked;
        if (!doTaskbar.Enabled) doTaskbar.Text = "Nova Taskbar fehlt";
        doWindows = Check("Windows-Farbe anpassen", 404, true);
        apply = Flat("Anwenden", 758, 440, 214, 42);
        apply.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        apply.Click += delegate { Apply(); };
        undo = Flat("Alles wie vorher", 758, 646, 214, 36);
        undo.Click += delegate { Undo(); };
        note = new Label { AutoSize = false, BackColor = Color.Transparent, Bounds = new Rectangle(28, 652, 710, 24), Text = trouble };
        Controls.Add(note);
        Changed();
    }

    Button Flat(string text, int x, int y, int w, int h)
    {
        Button b = new Button { Text = text, FlatStyle = FlatStyle.Flat, Bounds = new Rectangle(x, y, w, h), BackColor = Color.FromArgb(34, 36, 43) };
        b.FlatAppearance.BorderSize = 0;
        Controls.Add(b);
        return b;
    }

    CheckBox Check(string text, int y, bool on)
    {
        CheckBox c = new CheckBox { Text = text, Checked = on, AutoSize = true, BackColor = Color.Transparent, Location = new Point(760, y) };
        c.CheckedChanged += delegate { Changed(); };
        Controls.Add(c);
        return c;
    }

    Icon MakeIcon()
    {
        using (Bitmap b = new Bitmap(32, 32))
        {
            using (Graphics g = Graphics.FromImage(b))
            using (GraphicsPath p = new GraphicsPath())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                p.AddPolygon(new PointF[] { new PointF(9, 2), new PointF(31, 2), new PointF(23, 30), new PointF(1, 30) });
                Gradient(g, p, fromWall, new RectangleF(0, 0, 32, 32), 60);
            }
            return Icon.FromHandle(b.GetHicon());
        }
    }

    static Color Ink(Color c) { return c.R * 3 + c.G * 6 + c.B > 1400 ? Color.Black : Color.White; }

    void Changed()
    {
        spots = shape == "So lassen" ? new List<PointF>() : Form2D.Layout(shape, count, area, cell, center, size.Value / 100.0, wall);
        for (int i = 0; i < shapes.Count; i++)
        {
            bool on = Form2D.Names[i] == shape;
            shapes[i].BackColor = on ? colors[1] : Color.FromArgb(34, 36, 43);
            shapes[i].ForeColor = on ? Ink(colors[1]) : Color.White;
        }
        size.Enabled = shape != "Aus dem Weg" && shape != "Rahmen" && shape != "So lassen";
        apply.BackColor = colors[0];
        apply.ForeColor = Ink(colors[0]);
        undo.Visible = Backup.Exists;
        Invalidate();
    }

    void Apply()
    {
        try
        {
            Backup.Make();
            if (spots.Count > 0)
            {
                List<Point> places = new List<Point>();
                foreach (PointF p in spots) places.Add(new Point((int)(p.X - cell.Width / 2f), (int)(p.Y - cell.Height / 2f)));
                DesktopIcons.Arrange(places);
            }
            if (doTaskbar.Checked) TaskbarLink.Set(colors, pack.Split);
            // Fast weiße Farben taugen nicht für Schalter und Knöpfe, dann die nächste nehmen
            if (doWindows.Checked) WindowsColor.Set(Array.Find(colors, c => c.R * 3 + c.G * 6 + c.B < 2100));
            note.Text = "Fertig. Mit „Alles wie vorher“ machst du es rückgängig.";
        }
        catch (Exception e) { note.Text = "Das hat nicht geklappt: " + e.Message; }
        Changed();
    }

    void Undo()
    {
        try { Backup.Restore(); note.Text = "Alles ist wieder wie vorher."; }
        catch (Exception e) { note.Text = "Zurücksetzen ging nicht: " + e.Message; }
        Changed();
    }

    // ---------- Maus: Form im Bild verschieben, Packs anklicken ----------

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Drag(e); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = PackAt(e.Location) >= 0 ? Cursors.Hand : preview.Contains(e.Location) && size.Enabled ? Cursors.SizeAll : Cursors.Default;
        if (e.Button == MouseButtons.Left) Drag(e);
    }

    void Drag(MouseEventArgs e)
    {
        if (!preview.Contains(e.Location) || !size.Enabled) return;
        center = new PointF(screen.X + (e.X - preview.X) * screen.Width / (float)preview.Width, screen.Y + (e.Y - preview.Y) * screen.Height / (float)preview.Height);
        Changed();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = PackAt(e.Location);
        if (i >= 0) Choose(i);
    }

    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        int now = Array.IndexOf(Pack.All, pack);
        if (k == Keys.F2 || k == Keys.F3) { Choose((now + (k == Keys.F3 ? 1 : Pack.All.Length - 1)) % Pack.All.Length); return true; }
        return base.ProcessCmdKey(ref m, k);
    }

    public void Choose(int i)
    {
        pack = Pack.All[i];
        colors = pack.Colors ?? fromWall;
        shape = pack.Shape;
        Changed();
    }

    // Die Packs sind schräg geschnittene Streifen wie Felder im Comic.
    static PointF[] Panel(int i)
    {
        const float w = 112, gap = 7, slant = 26, top = 512, bottom = 632;
        float x = 28 + i * (w + gap);
        bool first = i == 0, last = i == Pack.All.Length - 1;
        return new PointF[] { new PointF(x + (first ? 0 : slant), top), new PointF(x + w + (last ? 0 : slant), top), new PointF(x + w, bottom), new PointF(x, bottom) };
    }

    static int PackAt(Point p)
    {
        for (int i = 0; i < Pack.All.Length; i++)
            using (GraphicsPath g = new GraphicsPath()) { g.AddPolygon(Panel(i)); if (g.IsVisible(p)) return i; }
        return -1;
    }

    static void Gradient(Graphics g, GraphicsPath path, Color[] c, RectangleF r, float angle)
    {
        using (LinearGradientBrush b = new LinearGradientBrush(r, c[0], c[2], angle))
        {
            b.InterpolationColors = new ColorBlend { Colors = c, Positions = new float[] { 0, 0.5f, 1 } };
            g.FillPath(b, path);
        }
    }

    static GraphicsPath Round(RectangleF r, float d)
    {
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.DrawImageUnscaled(backdrop, 0, 0);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        using (Font title = new Font("Impact", 34))
        using (Font small = new Font("Segoe UI", 10))
        {
            g.DrawString("AURA", title, Brushes.White, 20, 12);
            g.DrawString(size.Enabled ? "So sieht dein Desktop gleich aus. Zieh die Form im Bild, wohin du willst." : "So sieht dein Desktop gleich aus.", small, Brushes.Gainsboro, 146, 44);
            g.DrawString("Deine " + count + " Symbole", small, Brushes.Gainsboro, 756, 86);
            g.DrawString("Größe der Form", small, Brushes.Gainsboro, 756, 294);
        }
        DrawPreview(g);

        for (int i = 0; i < Pack.All.Length; i++)
        {
            PointF[] p = Panel(i);
            Pack k = Pack.All[i];
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(p);
                Gradient(g, path, k.Colors ?? fromWall, new RectangleF(p[3].X, p[0].Y, 140, 120), 60);
                if (k == pack) using (Pen on = new Pen(Color.White, 4) { LineJoin = LineJoin.Miter }) g.DrawPath(on, path);
                Region old = g.Clip;
                g.SetClip(path);
                using (Brush shade = new SolidBrush(Color.FromArgb(175, 8, 9, 12))) g.FillRectangle(shade, p[3].X - 5, 598, 150, 40);
                using (Font f = new Font("Segoe UI", 10, FontStyle.Bold)) g.DrawString(k.Name, f, Brushes.White, p[3].X + 9, 605);
                g.Clip = old;
            }
        }
    }

    void DrawPreview(Graphics g)
    {
        g.DrawImage(wall, preview);
        float k = preview.Width / (float)screen.Width;
        for (int i = 0; i < spots.Count; i++)
        {
            RectangleF r = new RectangleF(preview.X + (spots[i].X - screen.X) * k - 9, preview.Y + (spots[i].Y - screen.Y) * k - 12, 18, 18);
            if (i < images.Count && images[i] != null) g.DrawImage(images[i], r);
            else using (GraphicsPath p = Round(r, 7)) using (Brush b = new SolidBrush(Color.Gainsboro)) g.FillPath(b, p);
            using (Brush b = new SolidBrush(Color.FromArgb(170, 255, 255, 255))) g.FillRectangle(b, r.X - 3, r.Bottom + 3, 24, 2);
        }        float y = preview.Bottom - 17;
        List<RectangleF> bars = new List<RectangleF>();
        if (doTaskbar.Checked && pack.Split) { bars.Add(new RectangleF(preview.X + 4, y, 170, 14)); bars.Add(new RectangleF(preview.Right - 164, y, 160, 14)); }
        else bars.Add(new RectangleF(preview.X + 4, y, preview.Width - 8, 14));
        foreach (RectangleF r in bars)
            using (GraphicsPath outer = Round(RectangleF.Inflate(r, 2, 2), 16))
            using (GraphicsPath inner = Round(r, 13))
            {
                if (doTaskbar.Checked) Gradient(g, outer, colors, RectangleF.Inflate(r, 4, 4), 0);
                using (Brush b = new SolidBrush(Color.FromArgb(28, 28, 32))) g.FillPath(b, inner);
            }
        using (Pen p = new Pen(Color.FromArgb(120, 255, 255, 255))) g.DrawRectangle(p, preview);
    }
}
