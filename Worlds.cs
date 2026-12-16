// Sieben eigene Hintergrund-Welten. Jede wird in der Größe des Bildschirms gemalt,
// es stecken keine fremden Bilder drin.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

static class Worlds
{
    public static readonly string[] Names = { "Nordlicht", "Vulkan", "Wüstenmond", "Neonstadt", "Tiefsee", "Papierwelt", "Orbit" };

    public static Bitmap Paint(string name, int w, int h)
    {
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (name == "Nordlicht") Aurora(b, g, w, h);
            else if (name == "Vulkan") Volcano(b, g, w, h);
            else if (name == "Wüstenmond") Desert(g, w, h);
            else if (name == "Neonstadt") City(b, g, w, h);
            else if (name == "Tiefsee") Sea(g, w, h);
            else if (name == "Papierwelt") Paper(g, w, h);
            else Orbit(b, g, w, h);
        }
        return b;
    }

    // ---------- Werkzeug ----------

    static Color C(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }
    static Color A(int alpha, int rgb) { return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), Color.FromArgb(rgb)); }

    static double Hash(int x, int y)
    {
        unchecked
        {
            uint n = (uint)(x * 374761393 + y * 668265263);
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0xFFFFFF) / 16777215.0;
        }
    }

    static double Noise(double x, double y)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
        double fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        double a = Hash(ix, iy) * (1 - fx) + Hash(ix + 1, iy) * fx, b = Hash(ix, iy + 1) * (1 - fx) + Hash(ix + 1, iy + 1) * fx;
        return a * (1 - fy) + b * fy;
    }

    static double Cloud(double x, double y)
    {
        return 0.5 * Noise(x, y) + 0.27 * Noise(x * 2.1 + 5, y * 2.1) + 0.15 * Noise(x * 4.3, y * 4.3 + 9) + 0.08 * Noise(x * 8.7, y * 8.7);
    }

    delegate void Shader(double u, double v, double[] rgb);

    // Berechnet jeden Pixel. u und v laufen von 0 bis 1, ein leichtes Rauschen verhindert Streifen.
    static void Pixels(Bitmap b, Shader shader)
    {
        int w = b.Width, h = b.Height;
        int[] px = new int[w * h];
        double[] c = new double[3];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                shader((x + 0.5) / w, (y + 0.5) / h, c);
                double grain = (Hash(x, y) - 0.5) * 1.6;
                px[y * w + x] = 255 << 24 | Byte(c[0] + grain) << 16 | Byte(c[1] + grain) << 8 | Byte(c[2] + grain);
            }
        BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        Marshal.Copy(px, 0, d.Scan0, px.Length);
        b.UnlockBits(d);
    }

    static int Byte(double v) { return v < 0 ? 0 : v > 255 ? 255 : (int)v; }

    static void Ramp(double[] c, double t, int[] colors)
    {
        t = Math.Max(0, Math.Min(0.9999, t)) * (colors.Length - 1);
        int i = (int)t;
        double k = t - i;
        for (int n = 0; n < 3; n++)
        {
            int s = 16 - n * 8;
            c[n] = ((colors[i] >> s) & 255) * (1 - k) + ((colors[i + 1] >> s) & 255) * k;
        }
    }

    static void Sky(Graphics g, int w, int h, int[] colors, float[] at)
    {
        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, -1, w, h + 2), Color.Black, Color.White, 90f))
        {
            b.InterpolationColors = new ColorBlend { Colors = Array.ConvertAll(colors, C), Positions = at };
            g.FillRectangle(b, 0, 0, w, h);
        }
    }

    static void Light(Graphics g, double x, double y, double rx, double ry, Color inner)
    {
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse((float)(x - rx), (float)(y - ry), (float)(rx * 2), (float)(ry * 2));
            using (PathGradientBrush b = new PathGradientBrush(p))
            {
                b.InterpolationColors = new ColorBlend
                {
                    Colors = new Color[] { Color.FromArgb(0, inner), Color.FromArgb(inner.A / 5, inner), Color.FromArgb(inner.A / 2, inner), inner },
                    Positions = new float[] { 0, 0.4f, 0.72f, 1 }
                };
                g.FillPath(b, p);
            }
        }
    }

    static void Disc(Graphics g, Color c, double x, double y, double r)
    {
        using (Brush b = new SolidBrush(c)) g.FillEllipse(b, (float)(x - r), (float)(y - r), (float)(r * 2), (float)(r * 2));
    }

    static void Stars(Graphics g, int w, int h, int n, double bottom, int seed)
    {
        Random r = new Random(seed);
        for (int i = 0; i < n; i++)
        {
            double x = r.NextDouble() * w, y = Math.Pow(r.NextDouble(), 1.3) * bottom * h, k = Math.Pow(r.NextDouble(), 6);
            double size = (0.7 + k * 1.9) * h / 1080;
            if (k > 0.5) Light(g, x, y, size * 6, size * 6, A(90, 0xCFE4FF));
            Disc(g, A(90 + (int)(k * 160) + r.Next(50), 0xF2F7FF), x, y, size);
        }
    }

    // Eine Hügelkette von links nach rechts
    static GraphicsPath Ridge(int w, int h, double level, double height, double scale, int seed, bool sharp)
    {
        GraphicsPath p = new GraphicsPath();
        List<PointF> pts = new List<PointF> { new PointF(-5, h + 5) };
        for (int i = 0; i <= 400; i++)
        {
            double u = i / 400.0, n = Cloud(u * scale + seed * 17.3, seed * 3.1);
            if (sharp) n = 1 - Math.Abs(n * 2 - 1) * 1.15;
            pts.Add(new PointF((float)(u * (w + 10) - 5), (float)((level - (n - 0.5) * height) * h)));
        }
        pts.Add(new PointF(w + 5, h + 5));
        p.AddPolygon(pts.ToArray());
        return p;
    }

    static void Fill(Graphics g, GraphicsPath p, Color top, Color bottom)
    {
        RectangleF r = p.GetBounds();
        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), top, bottom, 90f)) g.FillPath(b, p);
    }

    // ---------- Welten ----------

    static void Aurora(Bitmap b, Graphics g, int w, int h)
    {
        int[] sky = { 0x040817, 0x07132B, 0x0C2A40, 0x164A52 };
        Pixels(b, delegate(double u, double v, double[] c)
        {
            Ramp(c, v / 0.85, sky);
            for (int i = 0; i < 3; i++)
            {
                double x = u * 1.78 + i * 2.7, bend = Cloud(x * 1.1, i * 7.7);
                double line = 0.46 + i * 0.07 + (bend - 0.5) * 0.5 + 0.05 * Math.Sin(x * 3.1 + i);
                double rays = 0.35 + 0.95 * Math.Pow(Noise(x * 34 + bend * 22, i * 5), 1.6) + 0.35 * Noise(x * 9, i + 40);
                double d = line - v, glow = d > 0 ? Math.Exp(-d / (0.1 + 0.16 * bend)) : Math.Exp(d / 0.014);
                double k = glow * rays * (i == 0 ? 0.95 : i == 1 ? 0.7 : 0.45), high = Math.Min(1, Math.Max(0, d * 4.2));
                c[0] += k * (40 + 130 * high); c[1] += k * (235 - 150 * high); c[2] += k * (140 + 75 * high);
            }
        });
        Stars(g, w, h, 420, 0.6, 4);
        using (GraphicsPath p = Ridge(w, h, 0.80, 0.22, 3.2, 3, true)) Fill(g, p, C(0x1F4C5C), C(0x0B2030));
        using (GraphicsPath p = Ridge(w, h, 0.865, 0.1, 4.5, 8, false)) Fill(g, p, C(0x9CC9CC), C(0x3A6A7C));
        Trees(g, w, h, 0.90, 90, 0.055, 0x0C2732, 21);
        using (GraphicsPath p = Ridge(w, h, 0.935, 0.05, 3, 12, false)) Fill(g, p, C(0x6FA7B0), C(0x1B3F52));
        Trees(g, w, h, 0.985, 46, 0.125, 0x04121B, 5);
    }

    static void Trees(Graphics g, int w, int h, double ground, int n, double size, int color, int seed)
    {
        Random r = new Random(seed);
        using (Brush b = new SolidBrush(C(color)))
            for (int i = 0; i < n; i++)
            {
                double x = (i + r.NextDouble() * 0.9) / n, mid = Math.Abs(x - 0.5) * 2, t = size * h * (0.45 + 0.4 * r.NextDouble() + 0.5 * mid * mid);
                double cx = x * w, base0 = (ground + 0.02 * r.NextDouble()) * h;
                for (int k = 0; k < 6; k++)
                {
                    double top = base0 - t + k * t * 0.145, half = t * (0.055 + 0.032 * k), low = top + t * 0.27;
                    g.FillPolygon(b, new PointF[] { new PointF((float)cx, (float)top), new PointF((float)(cx + half), (float)low),
                                                    new PointF((float)cx, (float)(low - t * 0.035)), new PointF((float)(cx - half), (float)low) });
                }
                g.FillRectangle(b, (float)(cx - t * 0.015), (float)(base0 - t * 0.1), (float)(t * 0.03), (float)(t * 0.16));
            }
    }

    static void Volcano(Bitmap b, Graphics g, int w, int h)
    {
        int[] sky = { 0x120409, 0x2B0A12, 0x6B1A1A, 0xC2441F, 0xF08A3C };
        double aspect = w / (double)h;
        Pixels(b, delegate(double u, double v, double[] c)
        {
            Ramp(c, v / 0.8, sky);
            // Rauchwolke, unten vom Krater angeleuchtet
            double dx = (u - 0.5 - (0.36 - v) * 0.22) * aspect, up = 0.37 - v, wide = 0.05 + Math.Max(0, up) * 0.75;
            if (up < -0.02) return;
            double puff = Cloud(u * aspect * 5 + 3, v * 5 - 2), body = Math.Exp(-dx * dx / (wide * wide)) * (0.35 + puff * 1.5);
            double k = Math.Min(1, Math.Max(0, (body - 0.42) * 2.6)), lit = Math.Exp(-up * 7) * (0.5 + puff);
            c[0] = c[0] * (1 - k) + k * (34 + 240 * lit); c[1] = c[1] * (1 - k) + k * (20 + 110 * lit); c[2] = c[2] * (1 - k) + k * (27 + 34 * lit);
        });
        Light(g, w * 0.5, h * 0.37, h * 0.42, h * 0.3, A(170, 0xFF7A2A));
        using (GraphicsPath p = Ridge(w, h, 0.72, 0.14, 4, 6, true)) Fill(g, p, C(0x5A1B1E), C(0x2A0C14));

        // Der Berg
        List<PointF> left = new List<PointF>(), right = new List<PointF>();
        for (int i = 0; i <= 40; i++)
        {
            double t = i / 40.0, half = 0.052 + Math.Pow(t, 1.55) * 0.5, jag = (Noise(i * 0.8, 3) - 0.5) * 0.014, jag2 = (Noise(i * 0.8, 9) - 0.5) * 0.014;
            left.Add(new PointF((float)((0.5 * aspect - half + jag) * h), (float)((0.365 + t * 0.56) * h)));
            right.Add(new PointF((float)((0.5 * aspect + half + jag2) * h), (float)((0.365 + t * 0.56) * h)));
        }
        right.Reverse();
        using (GraphicsPath m = new GraphicsPath())
        {
            List<PointF> all = new List<PointF>(left);
            all.AddRange(right);
            m.AddPolygon(all.ToArray());
            Fill(g, m, C(0x431319), C(0x14060B));
            Region old = g.Clip;
            g.SetClip(m);
            using (Brush shade = new SolidBrush(A(95, 0x08030A)))
                g.FillPolygon(shade, new PointF[] { new PointF(w * 0.5f, h * 0.36f), new PointF(w * 0.505f, h * 0.55f), new PointF(w * 0.47f, h * 0.75f), new PointF(w * 0.52f, h), new PointF(w, h), new PointF(w * 0.6f, h * 0.36f) });
            // Lavaströme, außen dunkel und innen fast weiß
            for (int s = 0; s < 6; s++)
            {
                double x = 0.5 * aspect + (s - 2.5) * 0.017, drift = (s - 2.5) * 0.11;
                List<PointF> flow = new List<PointF>();
                double end = 0.5 + 0.42 * Hash(s, 77);
                for (int i = 0; i <= 30; i++)
                {
                    double t = i / 30.0 * end;
                    flow.Add(new PointF((float)((x + drift * Math.Pow(t, 1.3) + (Noise(t * 9, s * 5) - 0.5) * 0.07 * t) * h), (float)((0.362 + t * 0.6) * h)));
                }
                float big = (float)(h * 0.001 * (5 + 7 * Hash(s, 4)));
                int[] col = { 0xB3230F, 0xFF5A1E, 0xFFB04A, 0xFFF0C0 };
                float[] wide = { 4.5f, 2.3f, 1.2f, 0.45f };
                int[] alpha = { 70, 190, 240, 255 };
                for (int k = 0; k < 4; k++)
                    using (Pen pen = new Pen(A(alpha[k], col[k]), big * wide[k]) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawCurve(pen, flow.ToArray());
            }
            g.Clip = old;
        }
        Light(g, w * 0.5, h * 0.363, h * 0.12, h * 0.045, A(255, 0xFFE2A0));
        using (GraphicsPath p = Ridge(w, h, 0.88, 0.12, 5, 14, true)) Fill(g, p, C(0x2A0B12), C(0x0E0408));
        using (GraphicsPath p = Ridge(w, h, 0.96, 0.08, 4, 23, true)) Fill(g, p, C(0x12050A), C(0x060204));
        Random r = new Random(9);
        for (int i = 0; i < 150; i++)
        {
            double a = r.NextDouble() * 2 - 1, up = Math.Pow(r.NextDouble(), 0.8), x = w * 0.5 + a * h * (0.1 + up * 0.75), y = h * (0.4 - up * 0.4 + r.NextDouble() * 0.35);
            double s = h * (0.0008 + 0.002 * r.NextDouble());
            Light(g, x, y, s * 5, s * 5, A(110, 0xFF7A2A));
            Disc(g, A(235, 0xFFD79A), x, y, s);
        }
    }

    static void Desert(Graphics g, int w, int h)
    {
        Sky(g, w, h, new int[] { 0x1B1440, 0x4A2766, 0xA6456F, 0xF08A6A, 0xFFD3A0 }, new float[] { 0, 0.28f, 0.5f, 0.68f, 1 });
        Stars(g, w, h, 160, 0.35, 11);
        double mx = w * 0.5, my = h * 0.4, mr = h * 0.2;
        Light(g, mx, my, mr * 2.4, mr * 2.4, A(150, 0xFFE3C2));
        Disc(g, C(0xFFF1DC), mx, my, mr);
        using (GraphicsPath m = new GraphicsPath())
        {
            m.AddEllipse((float)(mx - mr), (float)(my - mr), (float)(mr * 2), (float)(mr * 2));
            Region old = g.Clip;
            g.SetClip(m);
            double[][] crater = { new double[] { -0.35, -0.3, 0.26 }, new double[] { 0.25, -0.45, 0.14 }, new double[] { 0.38, 0.1, 0.3 }, new double[] { -0.12, 0.35, 0.2 }, new double[] { -0.6, 0.2, 0.12 }, new double[] { 0.05, -0.05, 0.09 } };
            foreach (double[] k in crater) Disc(g, A(120, 0xF3CDAE), mx + k[0] * mr, my + k[1] * mr, k[2] * mr);
            Disc(g, A(46, 0xB0526C), mx + mr * 0.5, my + mr * 0.45, mr * 1.25);
            g.Clip = old;
        }
        // Dünen mit Licht- und Schattenseite
        int[][] tone = { new int[] { 0xD9705F, 0xB24A5C }, new int[] { 0xC2554F, 0x8C3350 }, new int[] { 0x9C3A49, 0x5E2046 }, new int[] { 0x5F2143, 0x2B1034 } };
        double[] level = { 0.69, 0.76, 0.85, 0.96 }, high = { 0.1, 0.16, 0.2, 0.2 }, wide = { 2.2, 1.9, 1.5, 1.2 };
        for (int i = 0; i < 4; i++)
            using (GraphicsPath p = Ridge(w, h, level[i], high[i], wide[i], 31 + i * 5, false))
            {
                Fill(g, p, C(tone[i][0]), C(tone[i][1]));
                Region old = g.Clip;
                g.SetClip(p);
                g.TranslateTransform(0, h * 0.03f);
                using (Brush b = new SolidBrush(A(70, tone[i][1]))) g.FillPath(b, p);
                g.ResetTransform();
                using (Pen rim = new Pen(A(150, 0xFFC79A), h * 0.0028f)) g.DrawPath(rim, p);
                g.Clip = old;
            }
        // Ein paar Kakteen vorn, ganz dunkel
        double[][] cactus = { new double[] { 0.13, 0.94, 0.15 }, new double[] { 0.2, 0.965, 0.08 }, new double[] { 0.86, 0.95, 0.18 }, new double[] { 0.79, 0.98, 0.09 } };
        foreach (double[] c in cactus)
        {
            float x = (float)(c[0] * w), y = (float)(c[1] * h), s = (float)(c[2] * h);
            using (Pen p = new Pen(C(0x1E0B29), s * 0.15f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLine(p, x, y + s * 0.3f, x, y - s * 0.8f);
                p.Width = s * 0.11f;
                g.DrawLines(p, new PointF[] { new PointF(x, y - s * 0.22f), new PointF(x - s * 0.28f, y - s * 0.27f), new PointF(x - s * 0.28f, y - s * 0.56f) });
                g.DrawLines(p, new PointF[] { new PointF(x, y - s * 0.08f), new PointF(x + s * 0.27f, y - s * 0.14f), new PointF(x + s * 0.27f, y - s * 0.46f) });
            }
        }
    }

    static void City(Bitmap b, Graphics g, int w, int h)
    {
        Sky(g, w, h, new int[] { 0x0A0A22, 0x2A1250, 0x7A1F78, 0xF0508A, 0xFFA27A }, new float[] { 0, 0.3f, 0.5f, 0.69f, 1 });
        Light(g, w * 0.5, h * 0.66, h * 0.8, h * 0.34, A(150, 0xFF6FA0));
        double ground = 0.74;
        int[] body = { 0x5B2070, 0x34164F, 0x150B2B };
        for (int layer = 0; layer < 3; layer++)
        {
            Random r = new Random(40 + layer);
            double x = -0.02, s = layer == 0 ? 0.6 : layer == 1 ? 0.85 : 1.15;
            while (x < 1.02)
            {
                double bw = (0.022 + 0.034 * r.NextDouble()) * s, edge = Math.Abs(x + bw / 2 - 0.5) * 2;
                double bh = (0.1 + 0.2 * r.NextDouble() + (layer == 2 ? 0.34 * Math.Pow(edge, 1.6) : 0.13 * (1 - edge))) * (layer == 2 ? 1 : 1.05);
                float px = (float)(x * w), pw = (float)(bw * w), ph = (float)(bh * h), py = (float)(ground * h) - ph;
                using (LinearGradientBrush f = new LinearGradientBrush(new RectangleF(px, py - 1, pw, ph + 2), C(body[layer]), A(255, Darker(body[layer])), 90f)) g.FillRectangle(f, px, py, pw + 1, ph);
                if (r.Next(3) == 0) using (Pen p = new Pen(C(body[layer]), h * 0.002f)) g.DrawLine(p, px + pw / 2, py, px + pw / 2, py - h * 0.035f);
                if (layer > 0)
                {
                    float cell = h * (layer == 1 ? 0.0105f : 0.0155f), win = cell * 0.55f;
                    int[] lamp = { 0xFFD98A, 0xFF8AC2, 0x6FE9FF, 0xFFF3D0 };
                    int tone = lamp[r.Next(4)];
                    for (float yy = py + cell; yy < ground * h - cell; yy += cell)
                        for (float xx = px + cell * 0.6f; xx < px + pw - win - cell * 0.3f; xx += cell)
                            if (r.NextDouble() < 0.36) using (Brush l = new SolidBrush(A(110 + r.Next(140), r.Next(6) == 0 ? lamp[r.Next(4)] : tone))) g.FillRectangle(l, xx, yy, win, win * 1.15f);
                }
                // Leuchtreklame an manchen Hochhäusern
                if (layer == 2 && r.Next(3) == 0 && ph > h * 0.2)
                {
                    int neon = r.Next(2) == 0 ? 0x35F0FF : 0xFF3FA8;
                    float nx = px + pw * 0.5f, ny = py + ph * 0.16f, nh = ph * 0.34f, nw = h * 0.017f;
                    Light(g, nx, ny + nh / 2, h * 0.09, nh * 0.85, A(130, neon));
                    using (Pen p = new Pen(A(255, neon), h * 0.0035f)) g.DrawRectangle(p, nx - nw / 2, ny, nw, nh);
                    for (int k = 0; k < 5; k++) using (Brush l = new SolidBrush(A(255, 0xF4FDFF))) g.FillRectangle(l, nx - nw * 0.25f, ny + nh * (0.09f + k * 0.18f), nw * 0.5f, nh * 0.085f);
                }
                x += bw + (layer == 2 ? 0.004 : 0.0015);
            }
        }
        // Nasse Straße: alles spiegelt sich verwischt nach unten
        int top = (int)(ground * h), depth = h - top;
        using (Bitmap copy = new Bitmap(Math.Max(1, w / 3), Math.Max(1, depth / 9)))
        {
            using (Graphics c = Graphics.FromImage(copy))
            {
                c.InterpolationMode = InterpolationMode.HighQualityBilinear;
                c.DrawImage(b, new Rectangle(0, 0, copy.Width, copy.Height), new Rectangle(0, top - depth, w, depth), GraphicsUnit.Pixel);
            }
            copy.RotateFlip(RotateFlipType.RotateNoneFlipY);
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(copy, new Rectangle(0, top, w, depth), 0, 0, copy.Width, copy.Height, GraphicsUnit.Pixel, ia);
            }
        }
        using (LinearGradientBrush dark = new LinearGradientBrush(new Rectangle(0, top - 1, w, depth + 2), A(90, 0x0A0820), A(225, 0x070614), 90f)) g.FillRectangle(dark, 0, top, w, depth);
        Random q = new Random(3);
        for (int i = 0; i < 110; i++)
        {
            double y = top + depth * Math.Pow(q.NextDouble(), 1.5), x = q.NextDouble() * w, l = h * (0.02 + 0.09 * q.NextDouble());
            using (Pen p = new Pen(A(16 + q.Next(34), q.Next(2) == 0 ? 0xFF9AC8 : 0x8AF0FF), h * 0.0016f)) g.DrawLine(p, (float)x, (float)y, (float)(x + l), (float)y);
        }
        for (int i = 0; i < 420; i++)
        {
            double x = q.NextDouble() * w * 1.1, y = q.NextDouble() * h, l = h * (0.02 + 0.035 * q.NextDouble());
            using (Pen p = new Pen(A(14 + q.Next(34), 0xDDEBFF), h * 0.0011f)) g.DrawLine(p, (float)x, (float)y, (float)(x - l * 0.22), (float)(y + l));
        }
    }

    static int Darker(int rgb) { return ((rgb >> 16 & 255) * 5 / 10) << 16 | ((rgb >> 8 & 255) * 5 / 10) << 8 | ((rgb & 255) * 6 / 10); }

    static void Sea(Graphics g, int w, int h)
    {
        Sky(g, w, h, new int[] { 0x5FE3DC, 0x1C9FBF, 0x0D5C92, 0x07305F, 0x04163A }, new float[] { 0, 0.16f, 0.4f, 0.7f, 1 });
        Light(g, w * 0.42, -h * 0.04, h * 0.8, h * 0.45, A(190, 0xE6FFF4));
        Random r = new Random(5);
        for (int i = 0; i < 13; i++)
        {
            float x = (float)(w * (0.08 + 0.7 * i / 12.0 + 0.03 * r.NextDouble())), wide = (float)(h * (0.02 + 0.06 * r.NextDouble())), lean = (x - w * 0.42f) * 0.75f, len = h * (0.6f + 0.35f * (float)r.NextDouble());
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, -2, w, len + 4), A(58, 0xE9FFF6), A(0, 0xE9FFF6), 90f))
                g.FillPolygon(b, new PointF[] { new PointF(x, 0), new PointF(x + wide, 0), new PointF(x + lean + wide * 3.2f, len), new PointF(x + lean, len) });
        }
        using (GraphicsPath p = Ridge(w, h, 0.88, 0.22, 3.5, 44, true)) Fill(g, p, A(150, 0x0A4272), A(220, 0x05224B));
        Kelp(g, w, h, 26, 0.34, 0x0B3C62, 61);
        Jelly(g, w * 0.5, h * 0.42, h * 0.17, 0xFF9AD5, 0xFFE3F5, 1);
        Jelly(g, w * 0.235, h * 0.6, h * 0.085, 0x8AB8FF, 0xE4F0FF, 2);
        Jelly(g, w * 0.76, h * 0.28, h * 0.07, 0xB79AFF, 0xF0E8FF, 3);
        Jelly(g, w * 0.69, h * 0.68, h * 0.05, 0x7FF0E0, 0xE0FFFA, 4);
        using (GraphicsPath p = Ridge(w, h, 0.97, 0.13, 4.5, 52, true)) Fill(g, p, C(0x052347), C(0x020C22));
        Kelp(g, w, h, 22, 0.5, 0x03162F, 17);
        for (int i = 0; i < 120; i++)
        {
            double x = r.NextDouble() * w, y = r.NextDouble() * h, s = h * (0.0012 + 0.006 * Math.Pow(r.NextDouble(), 4));
            using (Pen p = new Pen(A(120, 0xE8FFFF), (float)(h * 0.0011))) g.DrawEllipse(p, (float)(x - s), (float)(y - s), (float)(s * 2), (float)(s * 2));
            Disc(g, A(150, 0xFFFFFF), x - s * 0.35, y - s * 0.35, s * 0.25);
        }
    }

    static void Kelp(Graphics g, int w, int h, int n, double size, int color, int seed)
    {
        Random r = new Random(seed);
        for (int i = 0; i < n; i++)
        {
            double x = r.NextDouble(), side = Math.Abs(x - 0.5) * 2, t = size * h * (0.15 + 0.85 * side * side) * (0.6 + 0.5 * r.NextDouble());
            List<PointF> stem = new List<PointF>();
            double phase = r.NextDouble() * 6;
            for (int k = 0; k <= 12; k++) stem.Add(new PointF((float)(x * w + Math.Sin(phase + k * 0.55) * h * 0.0022 * k), (float)(h + 4 - t * k / 12)));
            using (Pen p = new Pen(C(color), h * 0.005f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawCurve(p, stem.ToArray());
            using (Brush b = new SolidBrush(C(color)))
                for (int k = 1; k <= 12; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float l = (float)(h * 0.034 * (1.15 - k / 14.0)), lx = stem[k].X, ly = stem[k].Y;
                        g.FillClosedCurve(b, new PointF[] { new PointF(lx, ly), new PointF(lx + s * l * 0.6f, ly - l * 0.62f), new PointF(lx + s * l * 1.15f, ly - l * 0.95f), new PointF(lx + s * l * 0.75f, ly - l * 0.2f) });
                    }
        }
    }

    static void Jelly(Graphics g, double x, double y, double r, int color, int light, int seed)
    {
        Random q = new Random(seed);
        Light(g, x, y + r * 0.2, r * 2.5, r * 2.5, A(95, color));
        for (int i = 0; i < 13; i++)
        {
            double t = (i - 6) / 6.5, len = r * (2.1 + 1.5 * q.NextDouble()), phase = q.NextDouble() * 6;
            List<PointF> p = new List<PointF>();
            for (int k = 0; k <= 14; k++) p.Add(new PointF((float)(x + t * r * 0.86 * (1 - k * 0.022) + Math.Sin(phase + k * 0.6) * r * 0.012 * k), (float)(y + r * 0.2 + len * k / 14)));
            for (int k = 0; k < 14; k++)
                using (Pen pen = new Pen(A((int)((i % 3 == 0 ? 190 : 110) * (1 - k / 14.0)), i % 3 == 0 ? light : color), (float)(r * (i % 3 == 0 ? 0.05 : 0.022) * (1 - k / 20.0))))
                    g.DrawLine(pen, p[k], p[k + 1]);
        }
        using (GraphicsPath bell = new GraphicsPath())
        {
            bell.AddArc((float)(x - r), (float)(y - r * 0.9), (float)(r * 2), (float)(r * 2), 180, 180);
            List<PointF> hem = new List<PointF>();
            for (int i = 0; i <= 24; i++) hem.Add(new PointF((float)(x + r - i * r / 12), (float)(y + r * 0.1 + Math.Abs(Math.Sin(i * Math.PI / 4)) * r * 0.13)));
            bell.AddLines(hem.ToArray());
            bell.CloseFigure();
            using (PathGradientBrush b = new PathGradientBrush(bell))
            {
                b.CenterPoint = new PointF((float)(x - r * 0.25), (float)(y - r * 0.45));
                b.CenterColor = A(235, light);
                b.SurroundColors = new Color[] { A(165, color) };
                g.FillPath(b, bell);
            }
            using (Pen p = new Pen(A(210, light), (float)(r * 0.025))) g.DrawPath(p, bell);
            for (int i = 0; i < 4; i++) Disc(g, A(90, light), x + (i - 1.5) * r * 0.3, y - r * 0.2 - (i == 1 || i == 2 ? r * 0.14 : 0), r * 0.12);
        }
    }

    // Ausgeschnittene Papierschichten, hinten in der Mitte geht die Sonne auf
    static void Paper(Graphics g, int w, int h)
    {
        Sky(g, w, h, new int[] { 0xFFE9C9, 0xFFC9A0 }, new float[] { 0, 1 });
        Light(g, w * 0.5, h * 0.5, h * 0.5, h * 0.5, A(220, 0xFFF8E6));
        Disc(g, C(0xFF7A59), w * 0.5, h * 0.49, h * 0.135);
        Disc(g, A(60, 0xFFD0A8), w * 0.5 - h * 0.03, h * 0.46, h * 0.085);
        using (GraphicsPath p = Ridge(w, h, 0.63, 0.1, 3, 71, false)) Cut(g, p, C(0xF2A68B), h);
        using (GraphicsPath p = Ridge(w, h, 0.7, 0.12, 3.4, 78, false)) Cut(g, p, C(0xD9776F), h);
        foreach (double[] b in new double[][] { new double[] { 0.43, 0.3, 1 }, new double[] { 0.46, 0.27, 0.7 }, new double[] { 0.57, 0.33, 0.85 } })
            using (Pen p = new Pen(C(0x7D3B52), h * 0.004f * (float)b[2]) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float x = (float)(b[0] * w), y = (float)(b[1] * h), s = h * 0.02f * (float)b[2];
                g.DrawCurve(p, new PointF[] { new PointF(x - s * 1.7f, y - s * 0.5f), new PointF(x - s * 0.8f, y - s * 0.75f), new PointF(x, y) });
                g.DrawCurve(p, new PointF[] { new PointF(x, y), new PointF(x + s * 0.8f, y - s * 0.75f), new PointF(x + s * 1.7f, y - s * 0.5f) });
            }
        int[] sheets = { 0xF6C08C, 0xEE9A78, 0xD96C75, 0xA64A73, 0x6B3A6E, 0x3A2A5C };
        for (int i = 0; i < sheets.Length; i++)
            using (GraphicsPath p = new GraphicsPath())
            {
                p.FillMode = FillMode.Alternate;
                p.AddRectangle(new RectangleF(-h, -h, w + 2 * h, 3 * h));
                List<PointF> hole = new List<PointF>();
                double grow = 0.44 + i * 0.098;
                for (int k = 0; k < 120; k++)
                {
                    double a = k * Math.PI / 60, wave = 1 + 0.085 * Math.Sin(a * 3 + i * 1.3) + 0.055 * Math.Sin(a * 5 - i * 2.1) + 0.03 * Math.Sin(a * 8 + i);
                    hole.Add(new PointF((float)(w * 0.5 + Math.Cos(a) * wave * grow * h * 1.42), (float)(h * 0.5 + Math.Sin(a) * wave * grow * h * 0.86)));
                }
                p.AddClosedCurve(hole.ToArray(), 0.5f);
                Cut(g, p, C(sheets[i]), h);
            }
    }

    static void Cut(Graphics g, GraphicsPath p, Color c, int h)
    {
        for (int i = 6; i >= 1; i--)
            using (Pen s = new Pen(Color.FromArgb(13, 40, 10, 40), h * 0.0062f * i) { LineJoin = LineJoin.Round })
            {
                g.TranslateTransform(0, h * 0.004f);
                g.DrawPath(s, p);
                g.ResetTransform();
            }
        using (Brush b = new SolidBrush(c)) g.FillPath(b, p);
        using (Pen e = new Pen(Color.FromArgb(70, 255, 255, 255), h * 0.0016f)) g.DrawPath(e, p);
    }

    static void Orbit(Bitmap b, Graphics g, int w, int h)
    {
        double aspect = w / (double)h;
        Pixels(b, delegate(double u, double v, double[] c)
        {
            double x = u * aspect, n = Cloud(x * 1.9 + 4, v * 1.9), m = Cloud(x * 2.6 + n * 1.6 + 20, v * 2.6 + 7), band = Math.Exp(-Math.Pow((v - 0.5 + (u - 0.5) * 0.55) / 0.3, 2));
            double k = Math.Max(0, n - 0.38) * 2.2 * band, q = Math.Max(0, m - 0.42) * 2.1 * band;
            c[0] = 7 + 150 * q + 42 * k; c[1] = 9 + 62 * q + 96 * k; c[2] = 24 + 66 * q + 150 * k;
        });
        Stars(g, w, h, 900, 1, 2);
        double px = w * 0.5, py = h * 0.47, r = h * 0.2;
        Ring(g, px, py, r, true);
        Light(g, px, py, r * 1.5, r * 1.5, A(90, 0xFFB98A));
        using (GraphicsPath ball = new GraphicsPath())
        {
            ball.AddEllipse((float)(px - r), (float)(py - r), (float)(r * 2), (float)(r * 2));
            Region old = g.Clip;
            g.SetClip(ball);
            Disc(g, C(0xFFD9A8), px, py, r);
            int[] bands = { 0xFFD9A8, 0xF2A873, 0xFFE6C4, 0xE0845C, 0xF7BE8C, 0xC9654E, 0xF0A06E, 0xFFD3A0, 0xB9574C, 0xE89468 };
            g.TranslateTransform((float)px, (float)py);
            g.RotateTransform(-17);
            float y = (float)-r;
            for (int i = 0; i < bands.Length; i++)
            {
                float t = (float)(r * 2 * (0.06 + 0.08 * Hash(i, 12)));
                List<PointF> s = new List<PointF> { new PointF((float)(-r * 1.2), (float)(r * 1.3)) };
                for (int k = 0; k <= 40; k++) s.Add(new PointF((float)(-r * 1.2 + k * r * 0.06), y + (float)((Noise(k * 0.35, i * 9) - 0.5) * r * 0.07 + (k - 20) * (k - 20) * r * -0.00035)));
                s.Add(new PointF((float)(r * 1.2), (float)(r * 1.3)));
                using (Brush f = new SolidBrush(C(bands[i]))) g.FillPolygon(f, s.ToArray());
                y += t * 1.65f;
            }
            g.ResetTransform();
            using (GraphicsPath night = new GraphicsPath())
            {
                night.AddEllipse((float)(px - r * 1.95), (float)(py - r * 1.95), (float)(r * 3.1), (float)(r * 3.1));
                using (PathGradientBrush f = new PathGradientBrush(night))
                {
                    f.InterpolationColors = new ColorBlend { Colors = new Color[] { A(225, 0x0A0820), A(120, 0x1A0E30), A(0, 0x1A0E30), A(0, 0x1A0E30) }, Positions = new float[] { 0, 0.2f, 0.5f, 1 } };
                    g.FillPath(f, night);
                }
                using (Region rest = new Region(ball)) { rest.Exclude(night); using (Brush f = new SolidBrush(A(225, 0x0A0820))) g.FillRegion(f, rest); }
            }
            g.Clip = old;
        }
        Ring(g, px, py, r, false);
        Moon(g, w * 0.2, h * 0.24, h * 0.034, 0xBFD4F0, 0x2B3A66);
        Moon(g, w * 0.82, h * 0.72, h * 0.055, 0x9AE0D0, 0x124050);
        Moon(g, w * 0.71, h * 0.2, h * 0.014, 0xFFC7B0, 0x5A2A40);
    }

    // Erst die hintere Hälfte, nach dem Planeten die vordere
    static void Ring(Graphics g, double x, double y, double r, bool back)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform((float)x, (float)y);
        g.RotateTransform(-17);
        int[] col = { 0xFFE2BF, 0xE8A77E, 0xFFF0DA, 0xB9776A, 0xF6C9A0, 0x8F5B66, 0xEBB48E };
        for (int i = 0; i < 42; i++)
        {
            double k = 1.42 + i * 0.018;
            if (i == 17 || i == 18 || i == 33) continue;
            using (Pen p = new Pen(A(120 + (int)(110 * Hash(i, 3)), col[i % col.Length]), (float)(r * 0.0165)))
                g.DrawArc(p, (float)(-r * k), (float)(-r * k * 0.24), (float)(r * k * 2), (float)(r * k * 0.48), back ? 180 : 0, 180);
        }
        g.Restore(s);
    }

    static void Moon(Graphics g, double x, double y, double r, int light, int dark)
    {
        Light(g, x, y, r * 2.2, r * 2.2, A(60, light));
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse((float)(x - r), (float)(y - r), (float)(r * 2), (float)(r * 2));
            using (PathGradientBrush b = new PathGradientBrush(p))
            {
                b.CenterPoint = new PointF((float)(x - r * 0.45), (float)(y - r * 0.45));
                b.CenterColor = C(light);
                b.SurroundColors = new Color[] { C(dark) };
                g.FillPath(b, p);
            }
        }
    }
}
