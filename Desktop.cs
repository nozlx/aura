// Zugriff auf Windows: Hintergrundbild, Desktop-Symbole, Windows-Farbe und Nova Taskbar.
// Symbole werden nur verschoben, es werden keine Dateien bewegt oder gelöscht.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface IShellWindows
{
    int Count { get; }
    [return: MarshalAs(UnmanagedType.IDispatch)] object Item(object index);
    [return: MarshalAs(UnmanagedType.IUnknown)] object NewEnum();
    void Register(object a, int b, int c, out int d);
    void RegisterPending(int a, ref object b, ref object c, int d, out int e);
    void Revoke(int a);
    void OnNavigate(int a, ref object b);
    void OnActivated(int a, bool b);
    [return: MarshalAs(UnmanagedType.IDispatch)]
    object FindWindowSW([In] ref object where, [In] ref object root, int kind, out int handle, int options);
}

[ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IServiceProviderCom
{
    [return: MarshalAs(UnmanagedType.IUnknown)] object QueryService(ref Guid service, ref Guid type);
}

[ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellBrowser
{
    void GetWindow(); void ContextSensitiveHelp(); void InsertMenusSB(); void SetMenuSB(); void RemoveMenusSB();
    void SetStatusTextSB(); void EnableModelessSB(); void TranslateAcceleratorSB(); void BrowseObject();
    void GetViewStateStream(); void GetControlWindow(); void SendControlMsg();
    [return: MarshalAs(UnmanagedType.IUnknown)] object QueryActiveShellView();
}

[ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellFolder
{
    void ParseDisplayName(); void EnumObjects(); void BindToObject(); void BindToStorage(); void CompareIDs();
    void CreateViewObject(); void GetAttributesOf(); void GetUIObjectOf();
    void GetDisplayNameOf(IntPtr item, uint flags, IntPtr strret);
}

[StructLayout(LayoutKind.Sequential)]
struct XY { public int X, Y; }

[ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IFolderView2
{
    void GetCurrentViewMode(); void SetCurrentViewMode();
    [return: MarshalAs(UnmanagedType.IUnknown)] object GetFolder(ref Guid type);
    IntPtr Item(int index);
    int ItemCount(uint flags);
    void Items(); void GetSelectionMarkedItem(); void GetFocusedItem();
    XY GetItemPosition(IntPtr item);
    XY GetSpacing();
    void GetDefaultSpacing(); void GetAutoArrange(); void SelectItem();
    void SelectAndPositionItems(uint count, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] items, [MarshalAs(UnmanagedType.LPArray)] XY[] places, uint flags);
    void SetGroupBy(); void GetGroupBy(); void SetViewProperty(); void GetViewProperty(); void SetTileViewProperties();
    void SetExtendedTileViewProperties(); void SetText();
    void SetCurrentFolderFlags(uint mask, uint flags);
    uint GetCurrentFolderFlags();
}

static class DesktopIcons
{
    const uint AutoArrange = 1, SnapToGrid = 4;

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int StrRetToBufW(IntPtr strret, IntPtr item, StringBuilder buffer, int size);

    static IFolderView2 View()
    {
        IShellWindows all = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
        object desktop = 0, none = null;
        int handle;
        object window = all.FindWindowSW(ref desktop, ref none, 8, out handle, 1);
        Guid service = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), type = typeof(IShellBrowser).GUID;
        IShellBrowser browser = (IShellBrowser)((IServiceProviderCom)window).QueryService(ref service, ref type);
        return (IFolderView2)browser.QueryActiveShellView();
    }

    public static Size Spacing()
    {
        XY s = View().GetSpacing();
        return new Size(Math.Max(60, s.X), Math.Max(60, s.Y));
    }

    static string Name(IShellFolder folder, IntPtr item)
    {
        IntPtr buffer = Marshal.AllocCoTaskMem(600);
        try
        {
            folder.GetDisplayNameOf(item, 0x8001, buffer);
            StringBuilder name = new StringBuilder(520);
            StrRetToBufW(buffer, item, name, 520);
            return name.ToString();
        }
        finally { Marshal.FreeCoTaskMem(buffer); }
    }

    public static int Count() { return View().ItemCount(2); }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileInfoW
    {
        public IntPtr Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attributes, ref FileInfoW info, uint size, uint flags);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    // Die echten Bilder der Symbole, in derselben Reihenfolge wie auf dem Desktop. Nur für die Vorschau.
    public static List<Bitmap> Images()
    {
        string[] folders = { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                             Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) };
        List<Bitmap> list = new List<Bitmap>();
        foreach (string line in Read().GetRange(1, Count()))
        {
            string name = line.Split('\t')[0], path = name;
            foreach (string f in folders)
                if (File.Exists(Path.Combine(f, name)) || Directory.Exists(Path.Combine(f, name))) { path = Path.Combine(f, name); break; }
            FileInfoW info = new FileInfoW();
            Bitmap image = null;
            if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(typeof(FileInfoW)), 0x100) != IntPtr.Zero && info.Icon != IntPtr.Zero)
            {
                using (Icon i = Icon.FromHandle(info.Icon)) image = i.ToBitmap();
                DestroyIcon(info.Icon);
            }
            list.Add(image);
        }
        return list;
    }

    // Name, X und Y von jedem Symbol. Die erste Zeile merkt sich die Anordnungs-Einstellung.
    public static List<string> Read()
    {
        IFolderView2 view = View();
        Guid type = typeof(IShellFolder).GUID;
        IShellFolder folder = (IShellFolder)view.GetFolder(ref type);
        List<string> list = new List<string>();
        list.Add("flags\t" + (view.GetCurrentFolderFlags() & (AutoArrange | SnapToGrid)));
        int n = view.ItemCount(2);
        for (int i = 0; i < n; i++)
        {
            IntPtr item = view.Item(i);
            XY p = view.GetItemPosition(item);
            list.Add(Name(folder, item) + "\t" + p.X + "\t" + p.Y);
            Marshal.FreeCoTaskMem(item);
        }
        return list;
    }

    public static void Arrange(List<Point> places)
    {
        IFolderView2 view = View();
        view.SetCurrentFolderFlags(AutoArrange | SnapToGrid, 0);
        int n = Math.Min(places.Count, view.ItemCount(2));
        IntPtr[] items = new IntPtr[n];
        XY[] xy = new XY[n];
        for (int i = 0; i < n; i++)
        {
            items[i] = view.Item(i);
            xy[i].X = places[i].X;
            xy[i].Y = places[i].Y;
        }
        Place(view, items, xy);
    }

    public static void Restore(List<string> saved)
    {
        IFolderView2 view = View();
        Guid type = typeof(IShellFolder).GUID;
        IShellFolder folder = (IShellFolder)view.GetFolder(ref type);
        Dictionary<string, XY> old = new Dictionary<string, XY>();
        uint flags = 0;
        foreach (string line in saved)
        {
            string[] p = line.Split('\t');
            if (p.Length == 2) flags = uint.Parse(p[1]);
            else if (p.Length == 3) old[p[0]] = new XY { X = int.Parse(p[1]), Y = int.Parse(p[2]) };
        }
        view.SetCurrentFolderFlags(AutoArrange | SnapToGrid, 0);
        List<IntPtr> items = new List<IntPtr>();
        List<XY> xy = new List<XY>();
        int n = view.ItemCount(2);
        for (int i = 0; i < n; i++)
        {
            IntPtr item = view.Item(i);
            XY p;
            if (old.TryGetValue(Name(folder, item), out p)) { items.Add(item); xy.Add(p); }
            else Marshal.FreeCoTaskMem(item); // neu dazugekommen: bleibt, wo es ist
        }
        Place(view, items.ToArray(), xy.ToArray());
        view.SetCurrentFolderFlags(AutoArrange | SnapToGrid, flags);
    }

    static void Place(IFolderView2 view, IntPtr[] items, XY[] xy)
    {
        if (items.Length > 0) view.SelectAndPositionItems((uint)items.Length, items, xy, 0x80);
        foreach (IntPtr i in items) Marshal.FreeCoTaskMem(i);
    }
}

static class Wallpaper
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool SystemParametersInfo(uint action, uint size, StringBuilder text, uint flags);

    public static Bitmap Load()
    {
        StringBuilder path = new StringBuilder(600);
        SystemParametersInfo(0x73, 600, path, 0);
        string copy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                   "Microsoft\\Windows\\Themes\\TranscodedWallpaper");
        foreach (string file in new string[] { path.ToString(), copy })
        {
            try
            {
                if (file.Length == 0 || !File.Exists(file)) continue;
                using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(file)))
                using (Image img = Image.FromStream(ms)) return Fill(img, Screen.PrimaryScreen.Bounds.Size);
            }
            catch (Exception) { } // Format nicht lesbar: Kopie von Windows probieren
        }
        Bitmap plain = new Bitmap(Screen.PrimaryScreen.Bounds.Width, Screen.PrimaryScreen.Bounds.Height);
        using (Graphics g = Graphics.FromImage(plain)) g.Clear(SystemColors.Desktop);
        return plain;
    }

    // So zugeschnitten, wie Windows es mit "Ausfüllen" zeigt
    static Bitmap Fill(Image img, Size screen)
    {
        Bitmap b = new Bitmap(screen.Width, screen.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        float k = Math.Max(screen.Width / (float)img.Width, screen.Height / (float)img.Height);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, (screen.Width - img.Width * k) / 2, (screen.Height - img.Height * k) / 2, img.Width * k, img.Height * k);
        }
        return b;
    }
}

// Die Akzentfarbe von Windows (Startmenü, Fensterränder, Schalter)
static class WindowsColor
{
    const string Accent = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Accent", Dwm = "Software\\Microsoft\\Windows\\DWM",
                 Desk = "Control Panel\\Desktop";
    static readonly string[][] Values =
    {
        new string[] { Accent, "AccentColorMenu" }, new string[] { Accent, "StartColorMenu" }, new string[] { Accent, "AccentPalette" },
        new string[] { Dwm, "AccentColor" }, new string[] { Dwm, "ColorizationColor" }, new string[] { Dwm, "ColorizationAfterglow" },
        new string[] { Desk, "AutoColorization" }
    };

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint time, out IntPtr result);

    public static void Set(Color c)
    {
        int abgr = unchecked((int)0xFF000000) | c.B << 16 | c.G << 8 | c.R;
        int argb = unchecked((int)0xC4000000) | c.R << 16 | c.G << 8 | c.B;
        byte[] palette = new byte[32];
        double[] light = { 0.65, 0.45, 0.22, 0, -0.2, -0.4, -0.6, 0 };
        for (int i = 0; i < 8; i++)
        {
            Color s = Palette.Mix(c, light[i] > 0 ? Color.White : Color.Black, Math.Abs(light[i]));
            palette[i * 4] = s.R; palette[i * 4 + 1] = s.G; palette[i * 4 + 2] = s.B; palette[i * 4 + 3] = 255;
        }
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Accent))
        {
            k.SetValue("AccentColorMenu", abgr, RegistryValueKind.DWord);
            k.SetValue("StartColorMenu", abgr, RegistryValueKind.DWord);
            k.SetValue("AccentPalette", palette, RegistryValueKind.Binary);
        }
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Dwm))
        {
            k.SetValue("AccentColor", abgr, RegistryValueKind.DWord);
            k.SetValue("ColorizationColor", argb, RegistryValueKind.DWord);
            k.SetValue("ColorizationAfterglow", argb, RegistryValueKind.DWord);
        }
        // Sonst überschreibt Windows die Farbe beim nächsten Hintergrundwechsel
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Desk)) k.SetValue("AutoColorization", 0, RegistryValueKind.DWord);
        Tell();
    }

    public static List<string> Read()
    {
        List<string> list = new List<string>();
        foreach (string[] v in Values)
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(v[0]))
            {
                object o = k == null ? null : k.GetValue(v[1]);
                byte[] bytes = o as byte[];
                list.Add(v[0] + "|" + v[1] + "|" + (o == null ? "-" : bytes != null ? "B" + Convert.ToBase64String(bytes) : o is int ? "D" + o : "S" + o));
            }
        return list;
    }

    public static void Restore(List<string> saved)
    {
        foreach (string line in saved)
        {
            string[] p = line.Split('|');
            if (p.Length != 3 || Array.FindIndex(Values, v => v[0] == p[0] && v[1] == p[1]) < 0) continue;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(p[0]))
            {
                string rest = p[2].Substring(1);
                if (p[2] == "-") k.DeleteValue(p[1], false);
                else if (p[2][0] == 'B') k.SetValue(p[1], Convert.FromBase64String(rest), RegistryValueKind.Binary);
                else if (p[2][0] == 'D') k.SetValue(p[1], int.Parse(rest), RegistryValueKind.DWord);
                else k.SetValue(p[1], rest);
            }
        }
        Tell();
    }

    static void Tell()
    {
        IntPtr r;
        SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 300, out r);
    }
}

// Gibt Farben und Form an Nova Taskbar weiter. Ohne Nova Taskbar passiert hier nichts.
static class TaskbarLink
{
    public static string Folder()
    {
        foreach (Process p in Process.GetProcessesByName("NovaTaskbar"))
            using (p)
                try { return Path.GetDirectoryName(p.MainModule.FileName); }
                catch (Exception) { }
        string next = Path.Combine(Path.GetDirectoryName(Application.StartupPath) ?? "", "Nova Taskbar");
        return File.Exists(Path.Combine(next, "NovaTaskbar.exe")) ? next : null;
    }

    public static string[] Read()
    {
        string f = Folder();
        if (f == null || !File.Exists(Path.Combine(f, "Einstellungen.txt"))) return new string[0];
        return File.ReadAllLines(Path.Combine(f, "Einstellungen.txt"));
    }

    public static bool Set(Color[] colors, bool split)
    {
        string f = Folder();
        if (f == null) return false;
        Dictionary<string, string> all = new Dictionary<string, string>();
        foreach (string line in Read()) { string[] p = line.Split('='); if (p.Length == 2) all[p[0]] = p[1]; }
        for (int i = 0; i < 3; i++) all["Farbe" + (i + 1)] = (colors[i].ToArgb() & 0xFFFFFF).ToString();
        all["Einzeln"] = split ? "1" : "0";
        List<string> lines = new List<string>();
        foreach (KeyValuePair<string, string> p in all) lines.Add(p.Key + "=" + p.Value);
        File.WriteAllLines(Path.Combine(f, "Einstellungen.txt"), lines.ToArray());
        if (Process.GetProcessesByName("NovaTaskbar").Length == 0)
            Process.Start(new ProcessStartInfo(Path.Combine(f, "NovaTaskbar.exe"), "/leise") { UseShellExecute = true });
        return true;
    }

    public static void Restore(string[] lines)
    {
        string f = Folder();
        if (f != null && lines.Length > 0) File.WriteAllLines(Path.Combine(f, "Einstellungen.txt"), lines);
    }
}

// Merkt sich den Zustand vor dem ersten Anwenden.
static class Backup
{
    static string File1 { get { return Path.Combine(Application.StartupPath, "Vorher.txt"); } }
    public static bool Exists { get { return File.Exists(File1); } }

    public static void Make()
    {
        if (Exists) return; // der erste Zustand zählt, auch nach mehreren Stilen
        List<string> all = new List<string>();
        all.Add("[Symbole]"); all.AddRange(DesktopIcons.Read());
        all.Add("[Farbe]"); all.AddRange(WindowsColor.Read());
        all.Add("[Taskleiste]"); all.AddRange(TaskbarLink.Read());
        File.WriteAllLines(File1, all.ToArray());
    }

    public static void Restore()
    {
        Dictionary<string, List<string>> parts = new Dictionary<string, List<string>>();
        List<string> now = null;
        foreach (string line in File.ReadAllLines(File1))
            if (line.StartsWith("[") && line.EndsWith("]")) parts[line] = now = new List<string>();
            else if (now != null) now.Add(line);
        DesktopIcons.Restore(parts["[Symbole]"]);
        WindowsColor.Restore(parts["[Farbe]"]);
        TaskbarLink.Restore(parts["[Taskleiste]"].ToArray());
        File.Delete(File1);
    }
}
