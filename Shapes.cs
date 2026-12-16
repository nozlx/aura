// Farben aus dem Hintergrundbild und Formen für die Desktop-Symbole. Hier wird nur gerechnet.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

static class Palette
{
    public static Color Mix(Color a, Color b, double k)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
    }

    public static Color FromHsv(double h, double s, double v)
    {
        h = (h % 360 + 360) % 360 / 60;
        int i = (int)h;
        double f = h - i, p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
        double[][] m = { new double[] { v, t, p }, new double[] { q, v, p }, new double[] { p, v, t },
                         new double[] { p, q, v }, new double[] { t, p, v }, new double[] { v, p, q } };
        return Color.FromArgb((int)(m[i % 6][0] * 255), (int)(m[i % 6][1] * 255), (int)(m[i % 6][2] * 255));
    }

    static int[] Pixels(Bitmap img, int w, int h)
    {
        using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(b)) g.DrawImage(img, 0, 0, w, h);
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int[] px = new int[w * h];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            b.UnlockBits(d);
            return px;
        }
    }

    // Schwarz-weiße Bilder: Silber in genau dem Ton, den die hellen Stellen haben.
    static Color[] Silver(int[] px)
    {
        double r = 0, g = 0, b = 0;
        foreach (int c in px)
            if (Gray(c) > 110) { r += c >> 16 & 255; g += c >> 8 & 255; b += c & 255; }
        double top = Math.Max(r, Math.Max(g, b));
        if (top <= 0) { r = 0.97; g = 0.985; b = top = 1; }
        Color tone = Color.FromArgb((int)(r / top * 250), (int)(g / top * 250), (int)(b / top * 250));
        return new Color[] { tone, Mix(tone, Color.Black, 0.36), Mix(tone, Color.Black, 0.62) };
    }

    // Die kräftigsten Farben im Bild. Ist es fast grau, wird daraus ein silberner Verlauf.
    public static Color[] FromImage(Bitmap img)
    {
        const int bins = 36;
        double[] weight = new double[bins], sat = new double[bins];
        double all = 0;
        int[] px = Pixels(img, 160, 90);
        foreach (int c in px)
        {
            Color p = Color.FromArgb(c);
            double max = Math.Max(p.R, Math.Max(p.G, p.B)) / 255.0, min = Math.Min(p.R, Math.Min(p.G, p.B)) / 255.0;
            double s = max <= 0 ? 0 : (max - min) / max, k = s * s * max;
            if (max < 0.12 || s < 0.16) continue;
            int b = (int)(p.GetHue() / 360 * bins) % bins;
            weight[b] += k;
            sat[b] += s * k;
            all += k;
        }
        if (all < px.Length * 0.006)
            return Silver(px);

        List<Color> found = new List<Color>();
        List<int> used = new List<int>();
        while (found.Count < 3)
        {
            int best = -1;
            double top = all * 0.02;
            for (int b = 0; b < bins; b++)
            {
                bool near = used.Exists(u => Math.Min((b - u + bins) % bins, (u - b + bins) % bins) < 3);
                double v = weight[b] + 0.5 * (weight[(b + 1) % bins] + weight[(b + bins - 1) % bins]);
                if (!near && v > top) { top = v; best = b; }
            }
            if (best < 0) break;
            used.Add(best);
            double s = weight[best] > 0 ? sat[best] / weight[best] : 0.6;
            found.Add(FromHsv((best + 0.5) * 360 / bins, Math.Max(0.5, Math.Min(0.92, s * 1.25)), 0.95));
        }
        if (found.Count == 0) found.Add(Color.SlateGray);
        if (found.Count == 1) found.Add(Mix(found[0], Color.White, 0.55));
        if (found.Count == 2) found.Add(Mix(found[0], Color.Black, 0.4));
        return found.ToArray();
    }

    // Wie unruhig ist das Bild in jedem Feld? 0 = ruhig, 1 = viel los
    public static double[,] Busy(Bitmap img, int cols, int rows)
    {
        const int q = 8;
        int w = cols * q, h = rows * q;
        int[] px = Pixels(img, w, h);
        double[,] e = new double[cols, rows];
        double max = 0.0001;
        for (int y = 0; y < h - 1; y++)
            for (int x = 0; x < w - 1; x++)
                e[x / q, y / q] += Math.Abs(Gray(px[y * w + x]) - Gray(px[y * w + x + 1])) + Math.Abs(Gray(px[y * w + x]) - Gray(px[(y + 1) * w + x]));
        foreach (double v in e) max = Math.Max(max, v);
        for (int x = 0; x < cols; x++) for (int y = 0; y < rows; y++) e[x, y] /= max;
        return e;
    }

    static int Gray(int c) { return (((c >> 16) & 255) * 3 + ((c >> 8) & 255) * 6 + (c & 255)) / 10; }
}

static class Form2D
{
    public static readonly string[] Names = { "Aus dem Weg", "Stern", "Kreis", "Herz", "Blitz", "Rahmen", "So lassen" };

    static List<PointF> Outline(string name)
    {
        List<PointF> p = new List<PointF>();
        if (name == "Stern")
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5, r = i % 2 == 0 ? 1 : 0.45;
                p.Add(new PointF((float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r)));
            }
        else if (name == "Herz")
            for (int i = 0; i < 60; i++)
            {
                double a = i * Math.PI / 30, s = Math.Sin(a);
                p.Add(new PointF((float)(s * s * s), (float)(-(13 * Math.Cos(a) - 5 * Math.Cos(2 * a) - 2 * Math.Cos(3 * a) - Math.Cos(4 * a)) / 16)));
            }
        else if (name == "Blitz")
            foreach (float[] v in new float[][] { new float[] { 0.25f, -1 }, new float[] { -0.6f, 0.15f }, new float[] { -0.05f, 0.15f },
                                                  new float[] { -0.3f, 1 }, new float[] { 0.6f, -0.2f }, new float[] { 0.05f, -0.2f } })
                p.Add(new PointF(v[0], v[1]));
        else
            for (int i = 0; i < 72; i++) p.Add(new PointF((float)Math.Sin(i * Math.PI / 36), (float)-Math.Cos(i * Math.PI / 36)));
        return p;
    }

    static double Dist(PointF a, PointF b) { return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

    static bool Free(List<PointF> all, PointF p, double w, double h)
    {
        foreach (PointF q in all)
            if (Math.Abs(q.X - p.X) < w - 0.5 && Math.Abs(q.Y - p.Y) < h - 0.5) return false;
        return true;
    }

    // Setzt Symbole so dicht wie erlaubt auf die Linie: erst die Ecken, dann dazwischen.
    static List<PointF> Walk(List<PointF> line, double w, double h, bool corners)
    {
        List<PointF> all = new List<PointF>();
        if (corners) foreach (PointF p in line) if (Free(all, p, w, h)) all.Add(p);
        for (int i = 0; i < line.Count; i++)
        {
            PointF a = line[i], b = line[(i + 1) % line.Count];
            double len = Dist(a, b);
            if (!corners)
            {
                for (double at = 0; at < len; at += 2)
                {
                    PointF p = Between(a, b, at / len);
                    if (Free(all, p, w, h)) all.Add(p);
                }
                continue;
            }
            // Auf geraden Kanten gleichmäßig verteilen, so viele wie passen
            double need = Math.Min(Math.Abs(b.X - a.X) < 1 ? double.MaxValue : w * len / Math.Abs(b.X - a.X),
                                   Math.Abs(b.Y - a.Y) < 1 ? double.MaxValue : h * len / Math.Abs(b.Y - a.Y));
            int parts = (int)(len / need);
            for (int k = 1; k < parts; k++)
            {
                PointF p = Between(a, b, k / (double)parts);
                if (Free(all, p, w, h)) all.Add(p);
            }
        }
        return all;
    }

    static PointF Between(PointF a, PointF b, double k) { return new PointF((float)(a.X + (b.X - a.X) * k), (float)(a.Y + (b.Y - a.Y) * k)); }

    // Mittelpunkte für n Symbole. cell ist der Platz, den ein Symbol mit Namen braucht.
    public static List<PointF> Layout(string name, int n, Rectangle area, Size cell, PointF center, double size, Bitmap img)
    {
        List<PointF> all = new List<PointF>();
        if (n <= 0) return all;
        if (name == "Rahmen") return Frame(n, area, cell);
        if (name != "Aus dem Weg")
        {
            double rad = (Math.Min(area.Width, area.Height) / 2.0 - cell.Height * 0.55) * size;
            List<PointF> outline = Outline(name);
            float l = 9, r = -9, t = 9, b = -9;
            foreach (PointF p in outline) { l = Math.Min(l, p.X); r = Math.Max(r, p.X); t = Math.Min(t, p.Y); b = Math.Max(b, p.Y); }
            // Die Form bleibt immer ganz auf dem Bildschirm.
            double cx = Math.Max(area.Left + cell.Width / 2.0 - l * rad, Math.Min(area.Right - cell.Width / 2.0 - r * rad, center.X));
            double cy = Math.Max(area.Top + cell.Height / 2.0 - t * rad, Math.Min(area.Bottom - cell.Height / 2.0 - b * rad, center.Y));
            List<PointF> line = new List<PointF>();
            foreach (PointF p in outline) line.Add(new PointF((float)(cx + p.X * rad), (float)(cy + p.Y * rad)));
            bool corners = name == "Stern" || name == "Blitz";
            // Bei wenigen Symbolen den Abstand vergrößern, bis die Form rundum reicht
            for (double k = 1; k < 12; k *= 1.04)
            {
                all = Walk(line, cell.Width * k, cell.Height * k, corners);
                if (all.Count <= n) break;
            }
            if (all.Count > n) all.RemoveRange(n, all.Count - n);
        }
        Calm(all, n, area, cell, img);
        return all;
    }

    // Symbole rundherum am Rand, bei vielen kommt innen noch eine Reihe dazu.
    static List<PointF> Frame(int n, Rectangle area, Size cell)
    {
        int cols = Math.Max(1, area.Width / cell.Width), rows = Math.Max(1, area.Height / cell.Height);
        float sx = area.Width / (float)cols, sy = area.Height / (float)rows;
        List<PointF> all = new List<PointF>();
        for (int d = 0; all.Count < n && d * 2 < Math.Min(cols, rows); d++)
        {
            List<Point> ring = new List<Point>();
            int r = cols - 1 - d, b = rows - 1 - d;
            for (int x = d; x <= r; x++) ring.Add(new Point(x, d));
            for (int y = d + 1; y <= b; y++) ring.Add(new Point(r, y));
            if (b > d) for (int x = r - 1; x >= d; x--) ring.Add(new Point(x, b));
            if (r > d) for (int y = b - 1; y > d; y--) ring.Add(new Point(d, y));
            int take = Math.Min(ring.Count, n - all.Count);
            for (int i = 0; i < take; i++)
            {
                Point p = ring[(int)((long)i * ring.Count / take)];
                all.Add(new PointF(area.X + (p.X + 0.5f) * sx, area.Y + (p.Y + 0.5f) * sy));
            }
        }
        return all;
    }
    public static int Overlaps(List<PointF> p, Size cell)
    {
        int n = 0;
        for (int i = 0; i < p.Count; i++)
            for (int j = i + 1; j < p.Count; j++)
                if (cell.Width - Math.Abs(p[i].X - p[j].X) > 2 && cell.Height - Math.Abs(p[i].Y - p[j].Y) > 2) n++;
        return n;
    }

    // Füllt bis n auf: ruhige Stellen am Rand, damit Motiv und Form frei bleiben.
    static void Calm(List<PointF> all, int n, Rectangle area, Size cell, Bitmap img)
    {
        if (all.Count >= n) return;
        int cols = Math.Max(1, area.Width / cell.Width), rows = Math.Max(1, area.Height / cell.Height);
        double[,] busy = Palette.Busy(img, cols, rows);
        bool[,] used = new bool[cols, rows], blocked = new bool[cols, rows];
        float sx = area.Width / (float)cols, sy = area.Height / (float)rows;
        for (int x = 0; x < cols; x++)
            for (int y = 0; y < rows; y++)
                blocked[x, y] = !Free(all, new PointF(area.X + (x + 0.5f) * sx, area.Y + (y + 0.5f) * sy), cell.Width, cell.Height);
        while (all.Count < n)
        {
            int bx = -1, by = -1;
            double best = double.MaxValue;
            for (int x = 0; x < cols; x++)
                for (int y = 0; y < rows; y++)
                {
                    if (used[x, y] || blocked[x, y]) continue;
                    double edge = Math.Min(x, cols - 1 - x); // volle Spalten von außen nach innen
                    double cost = edge * 0.8 + busy[x, y] * 1.2;
                    if (y > 0 && used[x, y - 1] || y < rows - 1 && used[x, y + 1]) cost -= 0.25;
                    if (cost < best) { best = cost; bx = x; by = y; }
                }
            if (bx < 0) break;
            used[bx, by] = true;
            all.Add(new PointF(area.X + (bx + 0.5f) * sx, area.Y + (by + 0.5f) * sy));
        }
    }
}
