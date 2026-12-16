// Aura: Bild rein, und der ganze Desktop passt dazu.
// Farben, Hintergrund, Taskleiste und Symbole richten sich nach dem Bild.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        // Ein Bild, das man auf das Symbol von Aura zieht, kommt hier als Datei an.
        AuraForm form = new AuraForm();
        if (args.Length > 0) form.Shown += delegate { form.TakeFile(args[0]); };
        Application.Run(form);
    }
}

class Pack
{
    public string Name, Shape = "Aus dem Weg";
    public Color[] Colors; // null = aus dem Bild
    public bool Split = true, World; // World: Aura malt den Hintergrund selbst
    public float CenterY = 0.5f;
    public int Size = 90;

    static Color[] Three(int a, int b, int c)
    {
        return new Color[] { Color.FromArgb(255, Color.FromArgb(a)), Color.FromArgb(255, Color.FromArgb(b)), Color.FromArgb(255, Color.FromArgb(c)) };
    }

    public static readonly Pack[] All =
    {
        new Pack { Name = "Dein Bild" },
        new Pack { Name = "Nordlicht", World = true, Colors = Three(0x3DF5C0, 0x1C9E9A, 0x8C5BFF) },
        new Pack { Name = "Vulkan", World = true, Colors = Three(0xFF7A2A, 0xD8321E, 0xFFD27A) },
        new Pack { Name = "Wüstenmond", World = true, Shape = "Kreis", CenterY = 0.41f, Size = 78, Colors = Three(0xFFB98A, 0xD9567A, 0x7A4BB0) },
        new Pack { Name = "Neonstadt", World = true, Shape = "Rahmen", Split = false, Colors = Three(0xFF3FA8, 0x8A35FF, 0x35F0FF) },
        new Pack { Name = "Tiefsee", World = true, Colors = Three(0x5FE3DC, 0x1487C9, 0xFF9AD5) },
        new Pack { Name = "Papierwelt", World = true, Shape = "Herz", Size = 92, Colors = Three(0xFF7A59, 0xD96C75, 0xF6C08C) },
        new Pack { Name = "Orbit", World = true, Shape = "Kreis", CenterY = 0.48f, Size = 98, Colors = Three(0xF2A873, 0xC9654E, 0x7FA8E8) },
        new Pack { Name = "Doom", Shape = "Rahmen", Colors = Three(0x5BE36A, 0x1F7A3D, 0xB9C4C9) },
        new Pack { Name = "Silver Surfer", Shape = "Kreis", Colors = Three(0xF4F8FF, 0x9FB4D0, 0x5B6FA8) }
    };
}

class AuraForm : Form
{
    const int PackWidth = 88, PackGap = 6, PackSlant = 22, PackTop = 506, PackBottom = 622;

    readonly Rectangle area = Screen.PrimaryScreen.WorkingArea, screen = Screen.PrimaryScreen.Bounds;
    readonly Rectangle preview = new Rectangle(28, 84, 704, 396);
    readonly int count, icon = 48;
    readonly Size cell;
    readonly List<Bitmap> images = new List<Bitmap>(), art = new List<Bitmap>();
    readonly Dictionary<string, Bitmap> worlds = new Dictionary<string, Bitmap>();
    readonly List<Button> shapes = new List<Button>();
    readonly CheckBox doWall, doTaskbar, doWindows;
    readonly Button apply, undo, pick;
    readonly TrackBar size;
    readonly Label note;

    Bitmap own, wall, backdrop, small; // own = dein Bild, wall = was gerade gezeigt wird
    Color[] ownColors, colors;
    Bitmap applied; // liegt gerade wirklich auf dem Desktop
    bool filling, working;
    Pack pack = Pack.All[0];
    string shape = "Aus dem Weg";
    PointF center;
    List<PointF> spots = new List<PointF>();

    public AuraForm()
    {
        string trouble = "";
        try { count = DesktopIcons.Count(); cell = DesktopIcons.Spacing(); icon = DesktopIcons.IconSize(); images = DesktopIcons.Images(); }
        catch (Exception) { cell = new Size(76, 100); trouble = "Desktop-Symbole sind gerade nicht erreichbar."; }

        Text = "Aura";
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(1000, 690);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        ForeColor = Color.White;
        BackColor = Color.FromArgb(12, 13, 17);
        AllowDrop = true;

        for (int i = 0; i < Form2D.Names.Length; i++)
        {
            string name = Form2D.Names[i];
            Button b = Flat(name, 758 + i % 2 * 110, 108 + i / 2 * 42, i == 6 ? 214 : 104, 36);
            b.Click += delegate { shape = name; Changed(); };
            shapes.Add(b);
        }
        size = new TrackBar { Minimum = 40, Maximum = 100, Value = 90, TickStyle = TickStyle.None, AutoSize = false, Bounds = new Rectangle(752, 302, 226, 28), BackColor = Color.FromArgb(20, 21, 26), AccessibleName = "Größe der Form" };
        size.ValueChanged += delegate { Changed(); };
        Controls.Add(size);
        doWall = Check("Hintergrund ändern", 344, true);
        doTaskbar = Check("Taskleiste anpassen", 370, TaskbarLink.Folder() != null);
        doTaskbar.Enabled = doTaskbar.Checked;
        if (!doTaskbar.Enabled) doTaskbar.Text = "Nova Taskbar fehlt";
        doWindows = Check("Windows-Farbe anpassen", 396, true);
        apply = Flat("Anwenden", 758, 438, 214, 42);
        apply.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        apply.Click += delegate { Apply(); };
        pick = Flat("Bild aussuchen, reinziehen oder mit Strg + V einfügen", 28, 638, 400, 38);
        pick.Click += delegate { PickFile(); };
        undo = Flat("Alles wie vorher", 758, 638, 214, 38);
        undo.Click += delegate { Undo(); };
        note = new Label { AutoSize = false, BackColor = Color.Transparent, Bounds = new Rectangle(440, 636, 310, 42), TextAlign = ContentAlignment.MiddleLeft, Text = trouble };
        Controls.Add(note);

        foreach (Pack p in Pack.All) art.Add(p.World ? Worlds.Paint(p.Name, 320, 180) : null);
        bool same;
        UseOwn(Wallpaper.LoadOwn(out same));
        if (same) applied = own;
        Icon = MakeIcon();
        Choose(0);
    }

    // ---------- Eigenes Bild ----------

    void UseOwn(Bitmap picture)
    {
        own = picture;
        ownColors = Palette.FromImage(own);
    }

    // Der eigentliche Trick: Bild rein, alles andere passiert von allein.
    public void TakePicture(Image picture, bool applyNow)
    {
        if (working) return;
        int w = picture.Width, h = picture.Height;
        UseOwn(Wallpaper.Fill(picture));
        if (applyNow) Wallpaper.KeepOwn(own);
        // Die Farben kommen aus dem ganzen Bild, nicht nur aus dem sichtbaren Ausschnitt
        using (Bitmap all = new Bitmap(picture, 320, 180)) ownColors = Palette.FromImage(all);
        Choose(0);
        if (applyNow) Apply();
        if (w < screen.Width * 0.6 && h < screen.Height * 0.6)
            note.Text = "Dein Bild ist klein (" + w + " x " + h + "). Ein größeres wird schärfer.";
    }

    public void TakeFile(string file)
    {
        try { using (Bitmap b = Wallpaper.Decode(File.ReadAllBytes(file))) TakePicture(b, true); }
        catch (Exception) { note.Text = "Das Bild kann ich nicht lesen. Nimm ein JPG, PNG oder WebP."; }
    }

    void PickFile()
    {
        using (OpenFileDialog d = new OpenFileDialog { Title = "Bild für deinen Desktop", Filter = "Bilder|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif;*.jfif;*.avif|Alle Dateien|*.*" })
            if (d.ShowDialog(this) == DialogResult.OK) TakeFile(d.FileName);
    }

    bool TakeData(IDataObject data)
    {
        string[] files = data.GetData(DataFormats.FileDrop) as string[];
        if (files != null && files.Length > 0) { TakeFile(files[0]); return true; }
        Image img = data.GetData(DataFormats.Bitmap, true) as Image;
        if (img == null) return false;
        using (img) TakePicture(img, true);
        return true;
    }

    protected override void OnDragEnter(DragEventArgs e) { e.Effect = DragDropEffects.Copy; base.OnDragEnter(e); }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        if (!TakeData(e.Data)) note.Text = "Mach im Browser Rechtsklick, Bild kopieren, und drück hier Strg + V.";
    }

    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (k == (Keys.Control | Keys.V))
        {
            IDataObject data = Clipboard.GetDataObject();
            if (data == null || !TakeData(data)) note.Text = "In der Zwischenablage ist kein Bild.";
            return true;
        }
        int now = Array.IndexOf(Pack.All, pack);
        if (k == Keys.F2 || k == Keys.F3) { Choose((now + (k == Keys.F3 ? 1 : Pack.All.Length - 1)) % Pack.All.Length); return true; }
        return base.ProcessCmdKey(ref m, k);
    }

    // ---------- Auswahl ----------

    public void Choose(int i)
    {
        filling = true;
        pack = Pack.All[i];
        if (pack.World)
        {
            if (!worlds.ContainsKey(pack.Name))
            {
                Cursor = Cursors.WaitCursor;
                worlds[pack.Name] = Worlds.Paint(pack.Name, screen.Width, screen.Height);
                Cursor = Cursors.Default;
            }
            ShowPicture(worlds[pack.Name]);
        }
        else ShowPicture(own);
        colors = pack.Colors ?? ownColors;
        shape = pack.Shape;
        size.Value = pack.Size;
        center = new PointF(screen.X + screen.Width / 2f, screen.Y + screen.Height * pack.CenterY);
        filling = false;
        Changed();
    }

    void ShowPicture(Bitmap picture)
    {
        if (wall == picture) return;
        wall = picture;
        if (small != null) small.Dispose();
        small = new Bitmap(preview.Width, preview.Height, PixelFormat.Format24bppRgb);
        using (Graphics g = Graphics.FromImage(small))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(wall, 0, 0, small.Width, small.Height);
        }
        // Das Fenster trägt selbst das Bild, stark abgedunkelt und unscharf
        Bitmap back = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format24bppRgb);
        using (Bitmap tiny = new Bitmap(24, 16, PixelFormat.Format24bppRgb))
        using (ImageAttributes edge = new ImageAttributes())
        {
            using (Graphics g = Graphics.FromImage(tiny)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(small, 0, 0, 24, 16); }
            using (Graphics g = Graphics.FromImage(back))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                edge.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(tiny, new Rectangle(0, 0, back.Width, back.Height), 0, 0, 24, 16, GraphicsUnit.Pixel, edge);
                using (Brush dark = new SolidBrush(Color.FromArgb(176, 8, 9, 12))) g.FillRectangle(dark, 0, 0, back.Width, back.Height);
            }
        }
        if (backdrop != null) backdrop.Dispose();
        backdrop = back;
    }

    static Color Ink(Color c) { return c.R * 3 + c.G * 6 + c.B > 1400 ? Color.Black : Color.White; }

    void Changed()
    {
        if (filling || wall == null) return;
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

    // Muss der Hintergrund gewechselt werden, oder ist dieses Bild schon drauf?
    public bool NeedsWall { get { return doWall.Checked && wall != applied; } }

    public List<Point> Places()
    {
        List<Point> places = new List<Point>();
        foreach (PointF p in spots) places.Add(new Point((int)(p.X - icon / 2f), (int)(p.Y - cell.Height / 2f)));
        return places;
    }

    void Apply()
    {
        Bitmap shown = wall, copy = NeedsWall ? new Bitmap(wall) : null;
        List<Point> places = Places();
        Color[] use = (Color[])colors.Clone();
        bool split = pack.Split, bar = doTaskbar.Checked, windows = doWindows.Checked;
        Work("Moment, ich passe alles an ...", "Fertig, alles passt zusammen. Rechts geht es wieder zurück.", delegate
        {
            Backup.Make();
            if (places.Count > 0) DesktopIcons.Arrange(places);
            if (copy != null) using (copy) Wallpaper.Set(copy);
            if (bar) TaskbarLink.Set(use, split);
            // Fast weiße Farben taugen nicht für Schalter und Knöpfe, dann die nächste nehmen
            if (windows) WindowsColor.Set(Array.Find(use, c => c.R * 3 + c.G * 6 + c.B < 2100));
        }, delegate { if (copy != null) applied = shown; });
    }

    void Undo()
    {
        Work("Moment, ich stelle alles zurück ...", "Alles ist wieder wie vorher.", delegate { Backup.Restore(); Wallpaper.ForgetOwn(); }, delegate
        {
            UseOwn(Wallpaper.Load());
            applied = own;
            Choose(0);
        });
    }

    // Windows braucht für manches ein paar Sekunden. Im Hintergrund bleibt das Fenster dabei benutzbar.
    void Work(string busy, string done, Action job, Action after)
    {
        if (working) return;
        working = true;
        note.Text = busy;
        apply.Enabled = undo.Enabled = pick.Enabled = false;
        System.Threading.Thread t = new System.Threading.Thread(delegate()
        {
            string trouble = null;
            try { job(); } catch (Exception e) { trouble = e.Message; }
            MethodInvoker finish = delegate
            {
                working = false;
                apply.Enabled = undo.Enabled = pick.Enabled = true;
                if (trouble == null) after();
                note.Text = trouble == null ? done : "Das hat nicht geklappt: " + trouble;
                Changed();
            };
            try { BeginInvoke(finish); } catch (InvalidOperationException) { } // Fenster ist schon zu
        });
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start(); // kein Hintergrund-Thread: wird auch beim Schließen sauber fertig
    }
    // ---------- Maus ----------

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

    // Die Packs sind schräg geschnittene Streifen wie Felder im Comic.
    static PointF[] Panel(int i)
    {
        float x = 28 + i * (PackWidth + PackGap);
        bool first = i == 0, last = i == Pack.All.Length - 1;
        return new PointF[] { new PointF(x + (first ? 0 : PackSlant), PackTop), new PointF(x + PackWidth + (last ? 10 : PackSlant), PackTop),
                              new PointF(x + PackWidth + (last ? 10 : 0), PackBottom), new PointF(x, PackBottom) };
    }

    static int PackAt(Point p)
    {
        for (int i = 0; i < Pack.All.Length; i++)
            using (GraphicsPath g = new GraphicsPath()) { g.AddPolygon(Panel(i)); if (g.IsVisible(p)) return i; }
        return -1;
    }

    // ---------- Malen ----------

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
                Gradient(g, p, ownColors, new RectangleF(0, 0, 32, 32), 60);
            }
            return Icon.FromHandle(b.GetHicon());
        }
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
        if (backdrop == null) return;
        g.DrawImageUnscaled(backdrop, 0, 0);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        using (Font title = new Font("Impact", 34))
        using (Font text = new Font("Segoe UI", 10))
        {
            g.DrawString("AURA", title, Brushes.White, 20, 12);
            g.DrawString(size.Enabled ? "So sieht dein Desktop gleich aus. Zieh die Form im Bild, wohin du willst." : "So sieht dein Desktop gleich aus.", text, Brushes.Gainsboro, 146, 44);
            g.DrawString("Deine " + count + " Symbole", text, Brushes.Gainsboro, 756, 82);
            g.DrawString("Größe der Form", text, Brushes.Gainsboro, 756, 278);
        }
        // Die drei Farben, die Aura gerade benutzt
        for (int i = 0; i < 3; i++)
            using (Brush b = new SolidBrush(colors[i]))
                g.FillPolygon(b, new PointF[] { new PointF(652 + i * 28, 44), new PointF(676 + i * 28, 44), new PointF(670 + i * 28, 66), new PointF(646 + i * 28, 66) });
        DrawPreview(g);
        for (int i = 0; i < Pack.All.Length; i++) DrawPack(g, i);
    }

    void DrawPack(Graphics g, int i)
    {
        PointF[] p = Panel(i);
        Pack k = Pack.All[i];
        using (GraphicsPath path = new GraphicsPath())
        {
            path.AddPolygon(p);
            RectangleF box = path.GetBounds();
            Region old = g.Clip;
            g.SetClip(path);
            Bitmap picture = i == 0 ? own : art[i];
            if (picture == null) Gradient(g, path, k.Colors, box, 60);
            else
            {
                float w = box.Height * picture.Width / picture.Height;
                g.DrawImage(picture, box.X + (box.Width - w) / 2, box.Y, w, box.Height);
            }
            using (LinearGradientBrush shade = new LinearGradientBrush(new RectangleF(box.X, PackBottom - 50, box.Width, 51), Color.FromArgb(0, 8, 9, 12), Color.FromArgb(225, 8, 9, 12), 90f))
                g.FillRectangle(shade, box.X - 1, PackBottom - 49, box.Width + 2, 50);
            using (Font f = new Font("Segoe UI", 8.5f, FontStyle.Bold)) g.DrawString(k.Name, f, Brushes.White, p[3].X + 5, PackBottom - 21);
            g.Clip = old;
            if (k == pack) using (Pen on = new Pen(Color.White, 3.5f) { LineJoin = LineJoin.Miter }) g.DrawPath(on, path);
        }
    }

    void DrawPreview(Graphics g)
    {
        g.DrawImageUnscaled(small, preview.X, preview.Y);
        float k = preview.Width / (float)screen.Width;
        for (int i = 0; i < spots.Count; i++)
        {
            RectangleF r = new RectangleF(preview.X + (spots[i].X - screen.X) * k - 9, preview.Y + (spots[i].Y - screen.Y) * k - 12, 18, 18);
            if (i < images.Count && images[i] != null) g.DrawImage(images[i], r);
            else using (GraphicsPath p = Round(r, 7)) using (Brush b = new SolidBrush(Color.Gainsboro)) g.FillPath(b, p);
            using (Brush b = new SolidBrush(Color.FromArgb(170, 255, 255, 255))) g.FillRectangle(b, r.X - 3, r.Bottom + 3, 24, 2);
        }
        float y = preview.Bottom - 17;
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
