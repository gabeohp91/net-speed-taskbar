// Tốc độ mạng (TocDoMang) - hiển thị tốc độ mạng ngay trên taskbar, cạnh nút mở rộng ^.
//
// Một cửa sổ con nền trong suốt gắn vào taskbar (Shell_TrayWnd), đặt sát bên trái khay hệ thống,
// vẽ 2 dòng "↑: 12.3 KB/s" / "↓: 1.25 MB/s", cập nhật mỗi giây (cách làm giống TrafficMonitor).
// Bấm chuột trái: bảng theo dõi (tốc độ, đồ thị 60 lần đo, tổng lưu lượng, đỉnh).
// Nhấp đúp: cửa sổ tuỳ chỉnh (dòng, nhãn, phông, màu, căn, vị trí, đơn vị, card, chu kỳ, khởi động).
// Bấm chuột phải: đơn vị (byte/bit), chọn card mạng, khởi động cùng Windows, thoát.
// Không gắn được vào taskbar (taskbar lạ, Explorer chưa sẵn sàng): tạm hiện icon khay dự phòng.
//
// Biên dịch: build.cmd (csc.exe có sẵn trong Windows, C# 5, kèm app.manifest).
// Số phiên bản: duy nhất ở AssemblyVersion bên dưới.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Tốc độ mạng")]
[assembly: AssemblyDescription("Hiển thị tốc độ mạng trên taskbar")]
[assembly: AssemblyProduct("TocDoMang")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace TocDoMang
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight; public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref SIZE size, IntPtr hdcSrc,
            ref POINT pptSrc, int key, ref BLENDFUNCTION blend, int flags);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public const int SM_CXSMICON = 49;
        public static readonly IntPtr HWND_TOP = IntPtr.Zero;
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
    }

    static class Program
    {
        public static string Version
        {
            get { Version v = Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; }
        }

        [STAThread]
        static void Main(string[] args)
        {
            try { Native.SetProcessDPIAware(); } catch { }
            if (args.Length == 2 && args[0] == "--tu-kiem") { SelfTest.Run(args[1]); return; }
            bool created;
            using (Mutex m = new Mutex(true, @"Local\TocDoMang_TrayApp", out created))
            {
                if (!created) return; // đã có một bản đang chạy
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp());
            }
        }

        // Icon riêng của app, nhúng trong exe (build.cmd: /resource:TocDoMang.ico)
        static Icon appIcon;
        public static Icon AppIcon
        {
            get
            {
                if (appIcon == null)
                {
                    try
                    {
                        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TocDoMang.ico"))
                            appIcon = s != null ? new Icon(s) : SystemIcons.Application;
                    }
                    catch { appIcon = SystemIcons.Application; }
                }
                return appIcon;
            }
        }

        public static float Scale()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }
    }

    // ---------- Cài đặt lưu trong HKCU\Software\TocDoMang ----------
    static class Settings
    {
        const string Key = @"Software\TocDoMang";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static bool Bits;
        public static string Card = "";
        public static string FontName;
        public static float FontSize;           // pt
        public static bool FontBold;
        public static bool CustomColor;         // false = tự trắng/đen theo taskbar
        public static Color ColorUp, ColorDown;
        public static bool DownFirst;           // false = dòng tải lên ở trên (như TrafficMonitor)
        public static string PrefixUp, PrefixDown;
        public static int Lines;                // 0 = cả hai, 1 = chỉ tải xuống, 2 = chỉ tải lên
        public static bool AlignRight;
        public static int Offset;               // khoảng cách tới nút ^, px ở 100%
        public static int Interval;             // ms
        public static int Revision;             // tăng mỗi lần đổi, để vẽ lại

        static Settings() { Defaults(); }

        public static void Defaults()
        {
            FontName = "Segoe UI"; FontSize = 9f; FontBold = false;
            CustomColor = false; ColorUp = Color.FromArgb(255, 185, 79); ColorDown = Color.FromArgb(92, 208, 255);
            DownFirst = false; PrefixUp = "↑: "; PrefixDown = "↓: ";
            Lines = 0; AlignRight = false; Offset = 2; Interval = 1000;
            Revision++;
        }

        public static void Load()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    if (k == null) return;
                    Bits = Str(k, "DonVi", "byte") == "bit";
                    Card = Str(k, "Card", "");
                    FontName = Str(k, "Font", FontName);
                    float f;
                    if (float.TryParse(Str(k, "CoChu", ""), NumberStyles.Float, Inv, out f) && f >= 5 && f <= 24) FontSize = f;
                    FontBold = Int(k, "ChuDam", 0) == 1;
                    CustomColor = Int(k, "MauTuyChon", 0) == 1;
                    ColorUp = Color.FromArgb(Int(k, "MauTaiLen", ColorUp.ToArgb()));
                    ColorDown = Color.FromArgb(Int(k, "MauTaiXuong", ColorDown.ToArgb()));
                    DownFirst = Int(k, "TaiXuongTren", 0) == 1;
                    PrefixUp = Str(k, "NhanTaiLen", PrefixUp);
                    PrefixDown = Str(k, "NhanTaiXuong", PrefixDown);
                    Lines = Math.Max(0, Math.Min(2, Int(k, "SoDong", 0)));
                    AlignRight = Int(k, "CanPhai", 0) == 1;
                    Offset = Math.Max(-200, Math.Min(400, Int(k, "KhoangCach", Offset)));
                    Interval = Math.Max(250, Math.Min(10000, Int(k, "ChuKy", Interval)));
                }
            }
            catch { }
            Revision++;
        }

        static string Str(RegistryKey k, string n, string def) { string s = k.GetValue(n) as string; return s ?? def; }
        static int Int(RegistryKey k, string n, int def) { object v = k.GetValue(n); return v is int ? (int)v : def; }

        public static void Save()
        {
            Revision++;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    k.SetValue("DonVi", Bits ? "bit" : "byte");
                    k.SetValue("Card", Card ?? "");
                    k.SetValue("Font", FontName);
                    k.SetValue("CoChu", FontSize.ToString(Inv));
                    k.SetValue("ChuDam", FontBold ? 1 : 0);
                    k.SetValue("MauTuyChon", CustomColor ? 1 : 0);
                    k.SetValue("MauTaiLen", ColorUp.ToArgb());
                    k.SetValue("MauTaiXuong", ColorDown.ToArgb());
                    k.SetValue("TaiXuongTren", DownFirst ? 1 : 0);
                    k.SetValue("NhanTaiLen", PrefixUp);
                    k.SetValue("NhanTaiXuong", PrefixDown);
                    k.SetValue("SoDong", Lines);
                    k.SetValue("CanPhai", AlignRight ? 1 : 0);
                    k.SetValue("KhoangCach", Offset);
                    k.SetValue("ChuKy", Interval);
                }
            }
            catch { }
        }
    }

    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "TocDoMang";

        public static bool IsOn()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue(Name) != null;
            }
            catch { return false; }
        }

        public static void Set(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue(Name, "\"" + Application.ExecutablePath + "\"");
                    else if (k.GetValue(Name) != null) k.DeleteValue(Name);
                }
            }
            catch { }
        }
    }

    static class Theme
    {
        static int Read(string name, int def)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k == null) return def;
                    object v = k.GetValue(name);
                    return v is int ? (int)v : def;
                }
            }
            catch { return def; }
        }
        public static bool TaskbarDark { get { return Read("SystemUsesLightTheme", 0) == 0; } }
        public static bool AppsDark { get { return Read("AppsUseLightTheme", 1) == 0; } }

        public static Color Down(bool dark) { return dark ? Color.FromArgb(0x5C, 0xD0, 0xFF) : Color.FromArgb(0x00, 0x5F, 0xB8); }
        public static Color Up(bool dark) { return dark ? Color.FromArgb(0xFF, 0xB9, 0x4F) : Color.FromArgb(0xB8, 0x52, 0x00); }
    }

    // ---------- Định dạng số ----------
    static class Fmt
    {
        public static bool Bits;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string Three(double v)
        {
            if (v < 9.995) return v.ToString("0.00", Inv);
            if (v < 99.95) return v.ToString("0.0", Inv);
            return Math.Round(v).ToString("0", Inv);
        }

        // Cho taskbar: thấp nhất là KB/s (Kbps), luôn 3 chữ số có nghĩa: "0.00 KB/s", "12.3 KB/s", "1.25 MB/s".
        public static string Bar(double bytesPerSec)
        {
            double b = Bits ? 1000.0 : 1024.0;
            string[] u = Bits ? new[] { "Kbps", "Mbps", "Gbps" } : new[] { "KB/s", "MB/s", "GB/s" };
            double v = (Bits ? bytesPerSec * 8 : bytesPerSec) / b;
            int i = 0;
            while (v >= 999.5 && i < u.Length - 1) { v /= b; i++; }
            return Three(v) + " " + u[i];
        }

        // Tối đa 4 ký tự cho icon khay dự phòng: "512K", "1.2M", "45M", "1.1G".
        public static string Short(double bytesPerSec)
        {
            double b = Bits ? 1000.0 : 1024.0;
            double v = (Bits ? bytesPerSec * 8 : bytesPerSec) / b;
            if (v < 999.5) return Math.Round(v).ToString("0", Inv) + "K";
            v /= b;
            if (v < 9.95) return v.ToString("0.0", Inv) + "M";
            if (v < 999.5) return Math.Round(v).ToString("0", Inv) + "M";
            v /= b;
            if (v < 9.95) return v.ToString("0.0", Inv) + "G";
            return Math.Round(v).ToString("0", Inv) + "G";
        }

        public static string Speed(double bytesPerSec)
        {
            double v = Bits ? bytesPerSec * 8 : bytesPerSec;
            double b = Bits ? 1000.0 : 1024.0;
            string[] u = Bits ? new[] { "bps", "Kbps", "Mbps", "Gbps" } : new[] { "B/s", "KB/s", "MB/s", "GB/s" };
            int i = 0;
            while (v >= 999.5 && i < u.Length - 1) { v /= b; i++; }
            return (i == 0 ? Math.Round(v).ToString("0", Inv) : Three(v)) + " " + u[i];
        }

        public static string Size(double bytes)
        {
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (bytes >= 999.5 && i < u.Length - 1) { bytes /= 1024; i++; }
            return (i == 0 ? Math.Round(bytes).ToString("0", Inv) : Three(bytes)) + " " + u[i];
        }
    }

    // ---------- Đo lưu lượng (chạy ở luồng nền; mọi truy cập khoá bằng lock(meter)) ----------
    class Meter
    {
        public const int HistoryLength = 60;
        public string Selected = ""; // "" = tự động
        public double Down, Up, PeakDown, PeakUp;
        public long TotalDown, TotalUp;
        public string ActiveNames = "";
        public readonly List<double> HistDown = new List<double>();
        public readonly List<double> HistUp = new List<double>();

        Dictionary<string, long[]> prev = new Dictionary<string, long[]>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        double lastT = -1;

        public static List<NetworkInterface> Candidates()
        {
            List<NetworkInterface> list = new List<NetworkInterface>();
            NetworkInterface[] all;
            try { all = NetworkInterface.GetAllNetworkInterfaces(); } catch { return list; }
            foreach (NetworkInterface n in all)
            {
                if (n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                if (n.OperationalStatus != OperationalStatus.Up) continue;
                list.Add(n);
            }
            return list;
        }

        static bool HasGateway(NetworkInterface n)
        {
            try
            {
                foreach (GatewayIPAddressInformation g in n.GetIPProperties().GatewayAddresses)
                {
                    IPAddress a = g.Address;
                    if (a == null || a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any)) continue;
                    return true;
                }
            }
            catch { }
            return false;
        }

        // Bộ đếm có thể là 32 bit và quay vòng ở 4 GB: xử lý quay vòng, còn lại (card khởi động lại) tính 0.
        static long Delta(long a, long b)
        {
            if (b >= a) return b - a;
            const long W = 1L << 32;
            if (a < W && b < W)
            {
                long d = b + W - a;
                if (d < (1L << 31)) return d;
            }
            return 0;
        }

        public void Select(string id)
        {
            lock (this) { Selected = id; prev.Clear(); lastT = -1; }
        }

        public void Sample()
        {
            string sel;
            lock (this) sel = Selected;
            // Phần chậm (hỏi hệ thống) làm ngoài khoá
            List<NetworkInterface> cands = Candidates();
            List<NetworkInterface> use;
            if (sel != "") use = cands.Where(n => n.Id == sel).ToList();
            else
            {
                use = cands.Where(HasGateway).ToList();
                if (use.Count == 0) use = cands;
            }
            List<string> ids = new List<string>(), names = new List<string>();
            List<long[]> counters = new List<long[]>();
            foreach (NetworkInterface n in use)
            {
                try
                {
                    IPInterfaceStatistics s = n.GetIPStatistics();
                    counters.Add(new long[] { s.BytesReceived, s.BytesSent });
                    ids.Add(n.Id); names.Add(n.Name);
                }
                catch { }
            }
            double t = clock.Elapsed.TotalSeconds;

            lock (this)
            {
                if (sel != Selected) return; // vừa đổi card trong lúc đo
                long dDown = 0, dUp = 0;
                Dictionary<string, long[]> next = new Dictionary<string, long[]>();
                for (int i = 0; i < ids.Count; i++)
                {
                    long[] p;
                    if (prev.TryGetValue(ids[i], out p)) { dDown += Delta(p[0], counters[i][0]); dUp += Delta(p[1], counters[i][1]); }
                    next[ids[i]] = counters[i];
                }
                prev = next;
                ActiveNames = names.Count == 0 ? "Không có kết nối" : string.Join(", ", names.ToArray());

                double dt = lastT < 0 ? 0 : t - lastT;
                lastT = t;
                if (dt < 0.05) { Down = 0; Up = 0; }
                else { Down = dDown / dt; Up = dUp / dt; }
                TotalDown += dDown; TotalUp += dUp;
                if (Down > PeakDown) PeakDown = Down;
                if (Up > PeakUp) PeakUp = Up;

                HistDown.Add(Down); HistUp.Add(Up);
                if (HistDown.Count > HistoryLength) { HistDown.RemoveAt(0); HistUp.RemoveAt(0); }
            }
        }
    }

    // ---------- Vẽ chữ tốc độ (dùng chung cho taskbar và tự kiểm) ----------
    static class BarPainter
    {
        static Font font;
        static string fontKey = "";

        public static Font GetFont(float k)
        {
            string key = Settings.FontName + "|" + Settings.FontSize + "|" + Settings.FontBold + "|" + k;
            if (font == null || fontKey != key)
            {
                if (font != null) font.Dispose();
                float px = Settings.FontSize * 96f / 72f * k;
                try { font = new Font(Settings.FontName, px, Settings.FontBold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
                catch { font = new Font("Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel); }
                fontKey = key;
            }
            return font;
        }

        // Các dòng cần vẽ theo cài đặt: mỗi phần tử { chữ, true nếu là tải lên }
        static List<KeyValuePair<string, bool>> LinesOf(string upText, string downText)
        {
            List<KeyValuePair<string, bool>> res = new List<KeyValuePair<string, bool>>();
            KeyValuePair<string, bool> u = new KeyValuePair<string, bool>(Settings.PrefixUp + upText, true);
            KeyValuePair<string, bool> d = new KeyValuePair<string, bool>(Settings.PrefixDown + downText, false);
            if (Settings.Lines == 1) res.Add(d);
            else if (Settings.Lines == 2) res.Add(u);
            else if (Settings.DownFirst) { res.Add(d); res.Add(u); }
            else { res.Add(u); res.Add(d); }
            return res;
        }

        // Bề rộng cố định theo chuỗi dài nhất có thể, để chữ không nhảy vị trí.
        public static int Width(float k)
        {
            Font f = GetFont(k);
            float w = 0;
            using (Bitmap b = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(b))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                foreach (string s in new[] { "99.9 MB/s", "999 MB/s", "99.9 Mbps", "999 Kbps", "9.99 GB/s" })
                    foreach (KeyValuePair<string, bool> line in LinesOf(s, s))
                        w = Math.Max(w, g.MeasureString(line.Key, f, PointF.Empty, StringFormat.GenericTypographic).Width);
            }
            return (int)Math.Ceiling(w + 6 * k);
        }

        public static void Draw(Graphics g, int w, int h, float k, string upText, string downText, bool dark)
        {
            Font f = GetFont(k);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            List<KeyValuePair<string, bool>> lines = LinesOf(upText, downText);
            float lh = f.GetHeight(g);
            float gapLine = -1 * k;                         // các dòng sát nhau như TrafficMonitor
            float total = lh * lines.Count + gapLine * (lines.Count - 1);
            float y = (float)Math.Round((h - total) / 2f);
            Color auto = dark ? Color.White : Color.Black;
            for (int i = 0; i < lines.Count; i++)
            {
                Color c = Settings.CustomColor ? (lines[i].Value ? Settings.ColorUp : Settings.ColorDown) : auto;
                using (SolidBrush br = new SolidBrush(c))
                {
                    float x = 2 * k;
                    if (Settings.AlignRight)
                        x = w - 3 * k - g.MeasureString(lines[i].Key, f, PointF.Empty, StringFormat.GenericTypographic).Width;
                    g.DrawString(lines[i].Key, f, br, x, y, StringFormat.GenericTypographic);
                }
                y += lh + gapLine;
            }
        }
    }

    // ---------- Cửa sổ con gắn vào taskbar ----------
    class TaskbarWindow : NativeWindow
    {
        const int WS_CHILD = 0x40000000, WS_CLIPSIBLINGS = 0x04000000;
        const int WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        const int WM_LBUTTONUP = 0x202, WM_LBUTTONDBLCLK = 0x203, WM_RBUTTONUP = 0x205, WM_MOUSEACTIVATE = 0x21;
        const int CS_DBLCLKS = 0x8;

        // Nhấp đơn chờ hết thời gian nhấp đúp của Windows rồi mới chạy, để nhấp đúp không mở nhầm bảng.
        public event EventHandler SingleClick, DoubleClick, RightClick;
        readonly System.Windows.Forms.Timer clickTimer = new System.Windows.Forms.Timer();
        bool skipNextUp;
        IntPtr taskbar = IntPtr.Zero;

        public TaskbarWindow()
        {
            clickTimer.Interval = SystemInformation.DoubleClickTime;
            clickTimer.Tick += delegate { clickTimer.Stop(); if (SingleClick != null) SingleClick(this, EventArgs.Empty); };
        }
        string lastKey = "";
        Rectangle lastRect;

        public bool Attached
        {
            get
            {
                return Handle != IntPtr.Zero && Native.IsWindow(Handle) && Native.IsWindow(taskbar)
                    && Native.FindWindow("Shell_TrayWnd", null) == taskbar && Native.GetParent(Handle) == taskbar;
            }
        }

        public bool Attach()
        {
            Detach();
            IntPtr tb = Native.FindWindow("Shell_TrayWnd", null);
            if (tb == IntPtr.Zero) return false;
            CreateParams cp = new CreateParams();
            cp.Caption = "TocDoMang";
            cp.Parent = tb;
            cp.Style = WS_CHILD | WS_CLIPSIBLINGS;
            cp.ClassStyle = CS_DBLCLKS;
            cp.ExStyle = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            cp.Width = 1; cp.Height = 1;
            try { CreateHandle(cp); } catch { return false; }
            if (Handle == IntPtr.Zero) return false;
            taskbar = tb;
            lastKey = "";
            lastRect = Rectangle.Empty;
            return true;
        }

        public void Detach()
        {
            if (Handle == IntPtr.Zero) return;
            if (Native.IsWindow(Handle)) DestroyHandle(); else ReleaseHandle();
        }

        // Vị trí: bên trái khay hệ thống (TrayNotifyWnd bắt đầu từ nút ^), giữa theo chiều cao taskbar.
        public void Render(string upText, string downText, bool dark)
        {
            if (Handle == IntPtr.Zero) return;
            Native.RECT tb, tn;
            if (!Native.GetWindowRect(taskbar, out tb)) return;
            IntPtr notify = Native.FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            int trayLeft = (notify != IntPtr.Zero && Native.GetWindowRect(notify, out tn)) ? tn.Left : tb.Right;
            float k = Program.Scale();
            int w = BarPainter.Width(k), h = tb.Bottom - tb.Top;
            int x = trayLeft - tb.Left - w - (int)Math.Round(Settings.Offset * k);
            Rectangle r = new Rectangle(x, 0, w, h);

            // Luôn nằm trên các cửa sổ con khác của taskbar (lớp XAML của Windows 11)
            if (r != lastRect)
            {
                Native.SetWindowPos(Handle, Native.HWND_TOP, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
                lastRect = r;
            }
            else Native.SetWindowPos(Handle, Native.HWND_TOP, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);

            string key = upText + "|" + downText + "|" + dark + "|" + w + "x" + h + "|" + Settings.Revision;
            if (key == lastKey) return;
            lastKey = key;

            Native.BITMAPINFOHEADER bi = new Native.BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr bits;
            IntPtr dib = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) return;
            IntPtr mem = Native.CreateCompatibleDC(IntPtr.Zero);
            IntPtr old = Native.SelectObject(mem, dib);
            try
            {
                using (Bitmap bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    // Nền gần như trong suốt (alpha 1) để vẫn nhận chuột trên cả vùng chữ
                    g.Clear(Color.FromArgb(1, 0, 0, 0));
                    BarPainter.Draw(g, w, h, k, upText, downText, dark);
                }
                Native.SIZE sz = new Native.SIZE { W = w, H = h };
                Native.POINT src = new Native.POINT();
                Native.BLENDFUNCTION bf = new Native.BLENDFUNCTION { Op = 0, Flags = 0, Alpha = 255, Format = 1 };
                Native.UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref sz, mem, ref src, 0, ref bf, 2 /*ULW_ALPHA*/);
            }
            finally
            {
                Native.SelectObject(mem, old);
                Native.DeleteObject(dib);
                Native.DeleteDC(mem);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)3; return; } // MA_NOACTIVATE
            if (m.Msg == WM_LBUTTONUP)
            {
                if (skipNextUp) skipNextUp = false; // nhả chuột của lần nhấp thứ hai trong nhấp đúp
                else { clickTimer.Stop(); clickTimer.Start(); }
            }
            else if (m.Msg == WM_LBUTTONDBLCLK)
            {
                clickTimer.Stop();
                skipNextUp = true;
                if (DoubleClick != null) DoubleClick(this, EventArgs.Empty);
            }
            else if (m.Msg == WM_RBUTTONUP && RightClick != null) RightClick(this, EventArgs.Empty);
            base.WndProc(ref m);
        }
    }

    // ---------- Icon khay dự phòng ----------
    static class TrayIconPainter
    {
        static readonly FontFamily Family = PickFamily();

        static FontFamily PickFamily()
        {
            try { return new FontFamily("Segoe UI"); } catch { return FontFamily.GenericSansSerif; }
        }

        public static int IconSize()
        {
            int s = Native.GetSystemMetrics(Native.SM_CXSMICON);
            return s < 16 ? 16 : s;
        }

        public static Icon Make(string top, string bottom, Color cTop, Color cBottom, int s)
        {
            using (Bitmap bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    int half = s / 2;
                    DrawFit(g, top, cTop, new Rectangle(0, 0, s, half), s);
                    DrawFit(g, bottom, cBottom, new Rectangle(0, half, s, s - half), s);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        static void DrawFit(Graphics g, string text, Color c, Rectangle box, int s)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddString(text, Family, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF b = path.GetBounds();
                if (b.Width <= 0 || b.Height <= 0) return;
                float gap = Math.Max(1f, (float)Math.Round(s * 0.07f));
                float sy = (box.Height - gap) / b.Height;
                float sx = sy;
                if (b.Width * sx > box.Width) sx = box.Width / b.Width;
                if (sx < sy * 0.62f) sy = sx / 0.62f;
                float x = box.X + (box.Width - b.Width * sx) / 2f;
                float y = box.Y + (float)Math.Round((box.Height - b.Height * sy) / 2f);
                using (Matrix m = new Matrix())
                {
                    m.Translate(x, y);
                    m.Scale(sx, sy);
                    m.Translate(-b.X, -b.Y);
                    path.Transform(m);
                }
                using (SolidBrush br = new SolidBrush(c)) g.FillPath(br, path);
            }
        }
    }

    // ---------- Bảng theo dõi ----------
    class DashForm : Form
    {
        readonly Meter meter;
        readonly float k;

        public DashForm(Meter meter)
        {
            this.meter = meter;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            Text = "Tốc độ mạng";
            k = Program.Scale();
            ClientSize = new Size(S(340), S(214));
            KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Hide(); };
        }

        int S(float v) { return (int)Math.Round(v * k); }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;   // CS_DROPSHADOW
                cp.ExStyle |= 0x80;         // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2; // DWMWCP_ROUND
            try { Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
        }

        public void ShowNear(Point p)
        {
            Rectangle wa = Screen.FromPoint(p).WorkingArea;
            int x = Math.Max(wa.Left + S(8), Math.Min(p.X - Width / 2, wa.Right - Width - S(8)));
            int y = Math.Max(wa.Top + S(8), Math.Min(p.Y - Height - S(16), wa.Bottom - Height - S(8)));
            Location = new Point(x, y);
            Show();
            Activate();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e) { lock (meter) Render(e.Graphics, Theme.AppsDark); }

        public void Render(Graphics g, bool dark)
        {
            Color bg = dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(249, 249, 249);
            Color fg = dark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(26, 26, 26);
            Color dim = dark ? Color.FromArgb(160, 160, 160) : Color.FromArgb(96, 96, 96);
            Color grid = dark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(224, 224, 224);
            Color plot = dark ? Color.FromArgb(26, 26, 26) : Color.White;
            Color cd = Theme.Down(dark), cu = Theme.Up(dark);

            g.Clear(bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (Font fTitle = new Font("Segoe UI Semibold", 10f))
            using (Font fSmall = new Font("Segoe UI", 8.5f))
            using (Font fBig = new Font("Segoe UI Semibold", 15f))
            using (SolidBrush bFg = new SolidBrush(fg))
            using (SolidBrush bDim = new SolidBrush(dim))
            using (SolidBrush bD = new SolidBrush(cd))
            using (SolidBrush bU = new SolidBrush(cu))
            {
                float pad = S(14);
                float w = ClientSize.Width;
                g.DrawString("Tốc độ mạng", fTitle, bFg, pad, S(10));
                StringFormat right = new StringFormat { Alignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(meter.ActiveNames, fSmall, bDim, new RectangleF(S(110), S(12), w - S(110) - pad, S(18)), right);

                float col2 = S(178);
                g.DrawString("↓ Tải xuống", fSmall, bDim, pad, S(36));
                g.DrawString("↑ Tải lên", fSmall, bDim, col2, S(36));
                g.DrawString(Fmt.Speed(meter.Down), fBig, bD, pad - S(2), S(50));
                g.DrawString(Fmt.Speed(meter.Up), fBig, bU, col2 - S(2), S(50));

                // Đồ thị 60 lần đo gần nhất
                RectangleF r = new RectangleF(pad, S(88), w - 2 * pad, S(86));
                using (SolidBrush bp = new SolidBrush(plot)) g.FillRectangle(bp, r);
                using (Pen pg = new Pen(grid, 1))
                {
                    for (int i = 1; i < 4; i++) g.DrawLine(pg, r.Left, r.Top + r.Height * i / 4, r.Right, r.Top + r.Height * i / 4);
                    g.DrawRectangle(pg, r.X, r.Y, r.Width, r.Height);
                }
                double max = 1024 * 10; // sàn 10 KB/s để đồ thị không nhảy khi mạng rảnh
                foreach (double v in meter.HistDown) if (v > max) max = v;
                foreach (double v in meter.HistUp) if (v > max) max = v;
                max *= 1.1;
                int n = meter.HistDown.Count;
                if (n >= 2)
                {
                    float step = r.Width / (Meter.HistoryLength - 1);
                    float x0 = r.Right - (n - 1) * step;
                    PointF[] pd = new PointF[n], pu = new PointF[n];
                    for (int i = 0; i < n; i++)
                    {
                        float x = x0 + i * step;
                        pd[i] = new PointF(x, r.Bottom - (float)(meter.HistDown[i] / max) * r.Height);
                        pu[i] = new PointF(x, r.Bottom - (float)(meter.HistUp[i] / max) * r.Height);
                    }
                    PointF[] area = new PointF[n + 2];
                    Array.Copy(pd, area, n);
                    area[n] = new PointF(pd[n - 1].X, r.Bottom);
                    area[n + 1] = new PointF(pd[0].X, r.Bottom);
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(70, cd))) g.FillPolygon(fill, area);
                    using (Pen pD = new Pen(cd, S(1.6f))) g.DrawLines(pD, pd);
                    using (Pen pU = new Pen(cu, S(1.6f))) g.DrawLines(pU, pu);
                }
                // Nhãn có nền đệm để không lẫn vào đường đồ thị
                using (SolidBrush chip = new SolidBrush(Color.FromArgb(215, plot)))
                {
                    int span = Meter.HistoryLength * Settings.Interval / 1000;
                    string sMax = Fmt.Speed(max), sLen = span < 120 ? span + " giây" : (span / 60) + " phút";
                    SizeF zMax = g.MeasureString(sMax, fSmall), zLen = g.MeasureString(sLen, fSmall);
                    float ty = r.Top + S(2);
                    g.FillRectangle(chip, r.Left + S(2), ty, zMax.Width + S(2), zMax.Height);
                    g.DrawString(sMax, fSmall, bDim, r.Left + S(3), ty);
                    g.FillRectangle(chip, r.Right - zLen.Width - S(4), ty, zLen.Width + S(2), zLen.Height);
                    g.DrawString(sLen, fSmall, bDim, r.Right - zLen.Width - S(3), ty);
                }

                string foot = "Từ lúc mở:  ↓ " + Fmt.Size(meter.TotalDown) + "   ↑ " + Fmt.Size(meter.TotalUp)
                            + "     Đỉnh:  ↓ " + Fmt.Speed(meter.PeakDown);
                g.DrawString(foot, fSmall, bDim, new RectangleF(pad, S(182), w - 2 * pad, S(20)),
                    new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
            }
        }
    }

    // ---------- Cửa sổ tuỳ chỉnh (nhấp đúp vào chữ trên taskbar) ----------
    class PreviewPanel : Panel
    {
        public PreviewPanel() { DoubleBuffered = true; SetStyle(ControlStyles.ResizeRedraw, true); }

        // Mô phỏng một đoạn taskbar: chữ tốc độ, rồi nút ^ bên phải
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = Program.Scale();
            bool dark = Theme.TaskbarDark;
            g.Clear(dark ? Color.FromArgb(28, 28, 28) : Color.FromArgb(238, 238, 238));
            int w = BarPainter.Width(k), h = Height;
            int chevronX = Width - (int)(36 * k);
            int x0 = chevronX - (int)(14 * k) - w - (int)Math.Round(Settings.Offset * k);
            GraphicsState st = g.Save();
            g.TranslateTransform(x0, 0);
            g.SetClip(new Rectangle(0, 0, w, h));
            BarPainter.Draw(g, w, h, k, Fmt.Bar(25000), Fmt.Bar(1300000), dark);
            g.Restore(st);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(dark ? Color.White : Color.Black, 1.4f * k))
            {
                float cx = chevronX, cy = h / 2f;
                g.DrawLines(p, new[] { new PointF(cx - 5 * k, cy + 2.5f * k), new PointF(cx, cy - 2.5f * k), new PointF(cx + 5 * k, cy + 2.5f * k) });
            }
        }
    }

    class SettingsForm : Form
    {
        readonly TrayApp app;
        readonly float k;
        bool loading;
        ComboBox cbLines, cbOrder, cbAlign, cbColor, cbUnit, cbCard, cbInterval;
        TextBox tbUp, tbDown;
        Button btFont, btColUp, btColDown;
        NumericUpDown nuOffset;
        CheckBox chStartup;
        PreviewPanel preview;
        FlowLayoutPanel colorRow;
        Label colorLabel;
        readonly List<string> cardIds = new List<string>();
        static readonly int[] Intervals = { 500, 1000, 2000, 3000, 5000 };

        int S(float v) { return (int)Math.Round(v * k); }

        public bool NoActivate; // tự kiểm: hiện ngoài màn hình mà không chiếm focus
        protected override bool ShowWithoutActivation { get { return NoActivate; } }

        public SettingsForm(TrayApp app)
        {
            this.app = app;
            k = Program.Scale();
            Text = "Tuỳ chỉnh - Tốc độ mạng";
            Icon = Program.AppIcon;
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(S(10));

            TableLayoutPanel root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            Controls.Add(root);

            preview = new PreviewPanel { Width = S(420), Height = S(48), Margin = new Padding(S(3), S(3), S(3), S(8)) };
            root.Controls.Add(Caption("Xem trước"));
            root.Controls.Add(preview);

            // --- Hiển thị ---
            TableLayoutPanel t = Group(root, "Hiển thị trên taskbar");
            cbLines = Combo(new[] { "Cả hai dòng", "Chỉ tải xuống", "Chỉ tải lên" });
            Row(t, "Dòng hiển thị", cbLines);
            cbOrder = Combo(new[] { "Tải lên ở trên", "Tải xuống ở trên" });
            Row(t, "Thứ tự", cbOrder);
            tbUp = new TextBox { Width = S(70) };
            tbDown = new TextBox { Width = S(70) };
            Row(t, "Nhãn", Flow(Caption("Tải lên"), tbUp, Caption("Tải xuống"), tbDown));
            btFont = new Button { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(S(220), 0) };
            btFont.Click += delegate { PickFont(); };
            Row(t, "Phông chữ", btFont);
            cbColor = Combo(new[] { "Tự theo taskbar (trắng/đen)", "Màu tuỳ chọn" });
            Row(t, "Màu chữ", cbColor);
            btColUp = ColorButton("Tải lên");
            btColDown = ColorButton("Tải xuống");
            btColUp.Click += delegate { PickColor(true); };
            btColDown.Click += delegate { PickColor(false); };
            colorRow = Flow(btColUp, btColDown);
            colorLabel = Row(t, "", colorRow);
            cbAlign = Combo(new[] { "Căn trái", "Căn phải" });
            Row(t, "Căn chữ", cbAlign);
            nuOffset = new NumericUpDown { Minimum = -200, Maximum = 400, Width = S(70) };
            Row(t, "Cách nút ^ (px)", nuOffset);

            // --- Đo ---
            TableLayoutPanel m = Group(root, "Đo tốc độ");
            cbUnit = Combo(new[] { "Byte/giây (KB/s, MB/s)", "Bit/giây (Kbps, Mbps)" });
            Row(m, "Đơn vị", cbUnit);
            cbCard = Combo(new string[0]);
            cbCard.DropDownWidth = S(420);
            Row(m, "Card mạng", cbCard);
            cbInterval = Combo(new[] { "0,5 giây", "1 giây", "2 giây", "3 giây", "5 giây" });
            Row(m, "Cập nhật mỗi", cbInterval);

            // --- Hệ thống ---
            TableLayoutPanel s = Group(root, "Hệ thống");
            chStartup = new CheckBox { Text = "Khởi động cùng Windows", AutoSize = true };
            s.RowCount = 1;
            s.Controls.Add(chStartup, 0, 0);
            s.SetColumnSpan(chStartup, 2);

            Button btReset = new Button { Text = "Khôi phục mặc định", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            Button btClose = new Button { Text = "Đóng", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(S(80), 0) };
            btReset.Click += delegate { Settings.Defaults(); LoadControls(); Commit(); };
            btClose.Click += delegate { Close(); };
            CancelButton = btClose;
            FlowLayoutPanel buttons = Flow(btReset, btClose);
            buttons.Anchor = AnchorStyles.Right;
            buttons.Margin = new Padding(0, S(8), 0, 0);
            root.Controls.Add(buttons);

            LoadControls();

            foreach (ComboBox c in new[] { cbLines, cbOrder, cbAlign, cbColor, cbUnit, cbInterval })
                c.SelectedIndexChanged += delegate { Commit(); };
            cbCard.SelectedIndexChanged += delegate { if (!loading && cbCard.SelectedIndex >= 0) app.SetCard(cardIds[cbCard.SelectedIndex]); };
            tbUp.TextChanged += delegate { Commit(); };
            tbDown.TextChanged += delegate { Commit(); };
            nuOffset.ValueChanged += delegate { Commit(); };
            chStartup.CheckedChanged += delegate { if (!loading) Startup.Set(chStartup.Checked); };
        }

        static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 3, 3) };
        }

        TableLayoutPanel Group(TableLayoutPanel root, string title)
        {
            GroupBox g = new GroupBox { Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(S(8)) };
            TableLayoutPanel t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(110)));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            g.Controls.Add(t);
            root.Controls.Add(g);
            return t;
        }

        // Đặt ô vào hàng/cột cố định, để ẩn một hàng không làm dồn các ô phía sau
        static Label Row(TableLayoutPanel t, string label, Control c)
        {
            int r = t.RowCount;
            t.RowCount = r + 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label l = Caption(label);
            t.Controls.Add(l, 0, r);
            t.Controls.Add(c, 1, r);
            return l;
        }

        static FlowLayoutPanel Flow(params Control[] cs)
        {
            FlowLayoutPanel f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
            f.Controls.AddRange(cs);
            return f;
        }

        ComboBox Combo(string[] items)
        {
            ComboBox c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(220) };
            c.Items.AddRange(items);
            return c;
        }

        Button ColorButton(string text)
        {
            return new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(S(100), 0), FlatStyle = FlatStyle.Flat };
        }

        static void PaintButton(Button b, Color c)
        {
            b.BackColor = c;
            b.ForeColor = (c.R * 299 + c.G * 587 + c.B * 114) / 1000 > 140 ? Color.Black : Color.White;
        }

        void LoadControls()
        {
            loading = true;
            cbLines.SelectedIndex = Settings.Lines;
            cbOrder.SelectedIndex = Settings.DownFirst ? 1 : 0;
            tbUp.Text = Settings.PrefixUp;
            tbDown.Text = Settings.PrefixDown;
            btFont.Text = Settings.FontName + ", " + Settings.FontSize.ToString("0.#", CultureInfo.InvariantCulture) + "pt" + (Settings.FontBold ? ", đậm" : "");
            cbColor.SelectedIndex = Settings.CustomColor ? 1 : 0;
            PaintButton(btColUp, Settings.ColorUp);
            PaintButton(btColDown, Settings.ColorDown);
            cbAlign.SelectedIndex = Settings.AlignRight ? 1 : 0;
            nuOffset.Value = Settings.Offset;
            cbUnit.SelectedIndex = Settings.Bits ? 1 : 0;
            int iv = Array.IndexOf(Intervals, Settings.Interval);
            cbInterval.SelectedIndex = iv >= 0 ? iv : 1;
            chStartup.Checked = Startup.IsOn();

            cbCard.Items.Clear();
            cardIds.Clear();
            cbCard.Items.Add("Tự động (card đang ra Internet)");
            cardIds.Add("");
            foreach (NetworkInterface n in Meter.Candidates())
            {
                cbCard.Items.Add(n.Name + "  (" + n.Description + ")");
                cardIds.Add(n.Id);
            }
            int ci = cardIds.IndexOf(Settings.Card);
            if (ci < 0)
            {
                cbCard.Items.Add("(card đã chọn đang không kết nối)");
                cardIds.Add(Settings.Card);
                ci = cardIds.Count - 1;
            }
            cbCard.SelectedIndex = ci;
            UpdateEnabled();
            loading = false;
        }

        void UpdateEnabled()
        {
            colorRow.Visible = colorLabel.Visible = cbColor.SelectedIndex == 1;
            cbOrder.Enabled = cbLines.SelectedIndex == 0;
        }

        // Đọc mọi ô vào Settings, lưu, áp dụng ngay
        void Commit()
        {
            if (loading) return;
            Settings.Lines = Math.Max(0, cbLines.SelectedIndex);
            Settings.DownFirst = cbOrder.SelectedIndex == 1;
            Settings.PrefixUp = tbUp.Text;
            Settings.PrefixDown = tbDown.Text;
            Settings.CustomColor = cbColor.SelectedIndex == 1;
            Settings.AlignRight = cbAlign.SelectedIndex == 1;
            Settings.Offset = (int)nuOffset.Value;
            Settings.Bits = cbUnit.SelectedIndex == 1;
            Settings.Interval = Intervals[Math.Max(0, cbInterval.SelectedIndex)];
            Settings.Save();
            UpdateEnabled();
            app.ApplySettings();
            preview.Invalidate();
        }

        void PickFont()
        {
            using (FontDialog fd = new FontDialog())
            {
                try { fd.Font = new Font(Settings.FontName, Settings.FontSize, Settings.FontBold ? FontStyle.Bold : FontStyle.Regular); } catch { }
                fd.ShowEffects = false;
                fd.AllowVerticalFonts = false;
                fd.FontMustExist = true;
                fd.MinSize = 6;
                fd.MaxSize = 16;
                if (fd.ShowDialog(this) != DialogResult.OK) return;
                Settings.FontName = fd.Font.Name;
                Settings.FontSize = fd.Font.SizeInPoints;
                Settings.FontBold = fd.Font.Bold;
            }
            LoadControls();
            Commit();
        }

        void PickColor(bool up)
        {
            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true;
                cd.Color = up ? Settings.ColorUp : Settings.ColorDown;
                if (cd.ShowDialog(this) != DialogResult.OK) return;
                if (up) Settings.ColorUp = cd.Color; else Settings.ColorDown = cd.Color;
            }
            LoadControls();
            Commit();
        }
    }

    // ---------- Tự kiểm: TocDoMang.exe --tu-kiem <thư mục> vẽ thanh taskbar và bảng ra PNG, không hiện gì ----------
    static class SelfTest
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            float k = Program.Scale();
            int w = BarPainter.Width(k), h = (int)Math.Round(48 * k);
            double[][] cases = { new[] { 0.0, 0.0 }, new[] { 900.0, 52000 }, new[] { 25000.0, 1300000 }, new[] { 400000.0, 12500000 },
                                 new[] { 2e6, 125e6 }, new[] { 1e9, 1.2e9 } };
            for (int mode = 0; mode < 2; mode++)
            {
                Fmt.Bits = mode == 1;
                using (Bitmap sheet = new Bitmap(w * cases.Length, h * 2))
                using (Graphics g = Graphics.FromImage(sheet))
                {
                    for (int row = 0; row < 2; row++)
                    {
                        bool dark = row == 0;
                        g.FillRectangle(new SolidBrush(dark ? Color.FromArgb(28, 28, 28) : Color.FromArgb(238, 238, 238)), 0, row * h, sheet.Width, h);
                        for (int i = 0; i < cases.Length; i++)
                        {
                            GraphicsState st = g.Save();
                            g.TranslateTransform(i * w, row * h);
                            g.SetClip(new Rectangle(0, 0, w, h));
                            BarPainter.Draw(g, w, h, k, Fmt.Bar(cases[i][0]), Fmt.Bar(cases[i][1]), dark);
                            g.Restore(st);
                        }
                    }
                    sheet.Save(Path.Combine(dir, mode == 0 ? "thanh_byte.png" : "thanh_bit.png"), ImageFormat.Png);
                }
            }
            Fmt.Bits = false;
            // Các biến thể tuỳ chỉnh: mặc định | màu+đậm+tải xuống trên+căn phải | chỉ tải xuống, nhãn chữ
            using (Bitmap sheet = new Bitmap(w * 4 + 40, h))
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(28, 28, 28));
                for (int v = 0; v < 3; v++)
                {
                    Settings.Defaults();
                    if (v == 1) { Settings.CustomColor = true; Settings.FontBold = true; Settings.DownFirst = true; Settings.AlignRight = true; }
                    if (v == 2) { Settings.Lines = 1; Settings.PrefixDown = "D: "; Settings.FontSize = 11f; }
                    int wv = BarPainter.Width(k);
                    GraphicsState st = g.Save();
                    g.TranslateTransform(v * (w * 13 / 10 + 20), 0);
                    g.SetClip(new Rectangle(0, 0, wv, h));
                    BarPainter.Draw(g, wv, h, k, Fmt.Bar(25000), Fmt.Bar(1300000), true);
                    g.Restore(st);
                }
                Settings.Defaults();
                sheet.Save(Path.Combine(dir, "thanh_bien_the.png"), ImageFormat.Png);
            }
            Meter m = new Meter();
            Random r = new Random(7);
            for (int i = 0; i < Meter.HistoryLength; i++)
            {
                double d = 3e6 + 2.5e6 * Math.Sin(i / 6.0) + r.Next(0, 800000), u = 4e5 + r.Next(0, 300000);
                m.HistDown.Add(d); m.HistUp.Add(u);
                m.TotalDown += (long)d; m.TotalUp += (long)u;
                if (d > m.PeakDown) m.PeakDown = d;
            }
            m.Down = m.HistDown[Meter.HistoryLength - 1]; m.Up = m.HistUp[Meter.HistoryLength - 1];
            m.ActiveNames = "Ethernet";
            using (DashForm f = new DashForm(m))
            {
                for (int t = 0; t < 2; t++)
                    using (Bitmap b = new Bitmap(f.ClientSize.Width, f.ClientSize.Height))
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        f.Render(g, t == 0);
                        b.Save(Path.Combine(dir, t == 0 ? "bang_toi.png" : "bang_sang.png"), ImageFormat.Png);
                    }
            }
            using (SettingsForm sf = new SettingsForm(null))
            {
                sf.NoActivate = true;
                sf.ShowInTaskbar = false;
                sf.StartPosition = FormStartPosition.Manual;
                sf.Location = new Point(-20000, -20000);
                sf.Show();
                Application.DoEvents();
                using (Bitmap b = new Bitmap(sf.Width, sf.Height))
                {
                    sf.DrawToBitmap(b, new Rectangle(Point.Empty, sf.Size));
                    b.Save(Path.Combine(dir, "tuy_chinh.png"), ImageFormat.Png);
                }
            }
        }
    }

    // ---------- Ứng dụng ----------
    class TrayApp : ApplicationContext
    {
        readonly NotifyIcon tray = new NotifyIcon();      // chỉ hiện khi không gắn được vào taskbar
        readonly TaskbarWindow bar = new TaskbarWindow();
        readonly Control invoker = new Control();
        readonly Meter meter = new Meter();
        System.Threading.Timer sampler;
        volatile bool quitting;
        DashForm dash;
        DateTime dashHiddenAt = DateTime.MinValue;
        IntPtr iconHandle = IntPtr.Zero;
        string lastIconKey = "";
        ContextMenuStrip menu;

        ToolStripMenuItem miBytes, miBits, miCard, miStartup;

        public TrayApp()
        {
            Settings.Load();
            Fmt.Bits = Settings.Bits;
            meter.Selected = Settings.Card;
            invoker.CreateControl();

            menu = BuildMenu();
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ToggleDash(); };
            tray.MouseDoubleClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowSettings(); };
            bar.SingleClick += delegate { ToggleDash(); };
            bar.DoubleClick += delegate { ShowSettings(); };
            bar.RightClick += delegate { ShowMenu(); };

            bar.Attach();
            meter.Sample();
            UpdateUi();

            // Đo ở luồng nền theo chu kỳ đã chọn, xong thì báo luồng giao diện vẽ lại
            sampler = new System.Threading.Timer(delegate
            {
                if (quitting) return;
                meter.Sample();
                try { if (!quitting) invoker.BeginInvoke(new MethodInvoker(UpdateUi)); } catch { }
            }, null, Settings.Interval, Settings.Interval);
        }

        // Gọi sau khi cửa sổ tuỳ chỉnh đổi Settings
        public void ApplySettings()
        {
            Fmt.Bits = Settings.Bits;
            try { sampler.Change(Settings.Interval, Settings.Interval); } catch { }
            lastIconKey = "";
            UpdateUi();
        }

        SettingsForm settingsForm;

        void ShowSettings()
        {
            if (dash != null && !dash.IsDisposed && dash.Visible) dash.Hide();
            if (settingsForm == null || settingsForm.IsDisposed) settingsForm = new SettingsForm(this);
            settingsForm.Show();
            if (settingsForm.WindowState == FormWindowState.Minimized) settingsForm.WindowState = FormWindowState.Normal;
            settingsForm.Activate();
        }

        void UpdateUi()
        {
            if (quitting) return;
            double down, up; string names;
            lock (meter) { down = meter.Down; up = meter.Up; names = meter.ActiveNames; }

            // Explorer khởi động lại thì taskbar mới: gắn lại
            if (!bar.Attached) bar.Attach();
            bool onBar = bar.Attached;
            if (onBar) bar.Render(Fmt.Bar(up), Fmt.Bar(down), Theme.TaskbarDark);

            if (onBar) { if (tray.Visible) tray.Visible = false; }
            else
            {
                UpdateTrayIcon(down, up, names);
                if (!tray.Visible) tray.Visible = true;
            }
            if (dash != null && dash.Visible) dash.Invalidate();
        }

        void UpdateTrayIcon(double down, double up, string names)
        {
            bool dark = Theme.TaskbarDark;
            int s = TrayIconPainter.IconSize();
            string top = Fmt.Short(down), bottom = Fmt.Short(up);
            string key = top + "|" + bottom + "|" + dark + "|" + s;
            if (key != lastIconKey)
            {
                lastIconKey = key;
                Icon ic = TrayIconPainter.Make(top, bottom, Theme.Down(dark), Theme.Up(dark), s);
                IntPtr old = iconHandle;
                tray.Icon = ic;
                iconHandle = ic.Handle;
                if (old != IntPtr.Zero) Native.DestroyIcon(old);
            }
            string tip = "↓ " + Fmt.Speed(down) + "   ↑ " + Fmt.Speed(up) + "\n" + names;
            if (tip.Length > 63) tip = tip.Substring(0, 62) + "…";
            tray.Text = tip;
        }

        ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem open = new ToolStripMenuItem("Mở bảng theo dõi", null, delegate { ShowDash(); });
            open.Font = new Font(open.Font, FontStyle.Bold);

            ToolStripMenuItem unit = new ToolStripMenuItem("Đơn vị");
            miBytes = new ToolStripMenuItem("Byte/giây (KB/s, MB/s)", null, delegate { SetBits(false); });
            miBits = new ToolStripMenuItem("Bit/giây (Kbps, Mbps)", null, delegate { SetBits(true); });
            unit.DropDownItems.Add(miBytes);
            unit.DropDownItems.Add(miBits);

            miCard = new ToolStripMenuItem("Card mạng");
            miCard.DropDownItems.Add("…");

            miStartup = new ToolStripMenuItem("Khởi động cùng Windows", null, delegate { Startup.Set(!Startup.IsOn()); });

            ToolStripMenuItem custom = new ToolStripMenuItem("Tuỳ chỉnh…", null, delegate { ShowSettings(); });
            ToolStripMenuItem about = new ToolStripMenuItem("Tốc độ mạng " + Program.Version);
            try { using (Icon small = new Icon(Program.AppIcon, 16, 16)) about.Image = small.ToBitmap(); } catch { }
            about.Enabled = false;
            ToolStripMenuItem exit = new ToolStripMenuItem("Thoát", null, delegate { Quit(); });

            m.Items.AddRange(new ToolStripItem[] { open, custom, new ToolStripSeparator(), unit, miCard, miStartup, new ToolStripSeparator(), about, exit });
            m.Opening += delegate
            {
                miBytes.Checked = !Fmt.Bits;
                miBits.Checked = Fmt.Bits;
                miStartup.Checked = Startup.IsOn();
                FillCards();
            };
            return m;
        }

        // Menu khi bấm phải vào chữ trên taskbar: cần một cửa sổ của app ở tiền cảnh để menu tự đóng khi bấm ra ngoài.
        void ShowMenu()
        {
            EnsureDash();
            if (!dash.Visible) Native.SetForegroundWindow(dash.Handle);
            menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveLeft);
        }

        void FillCards()
        {
            miCard.DropDownItems.Clear();
            string sel;
            lock (meter) sel = meter.Selected;
            ToolStripMenuItem auto = new ToolStripMenuItem("Tự động (card đang ra Internet)", null, delegate { SetCard(""); });
            auto.Checked = sel == "";
            miCard.DropDownItems.Add(auto);
            miCard.DropDownItems.Add(new ToolStripSeparator());
            bool found = false;
            foreach (NetworkInterface n in Meter.Candidates())
            {
                string id = n.Id;
                ToolStripMenuItem it = new ToolStripMenuItem(n.Name + "   (" + n.Description + ")", null, delegate { SetCard(id); });
                it.Checked = id == sel;
                if (it.Checked) found = true;
                miCard.DropDownItems.Add(it);
            }
            if (sel != "" && !found)
            {
                ToolStripMenuItem off = new ToolStripMenuItem("(card đã chọn đang không kết nối)");
                off.Checked = true;
                off.Enabled = false;
                miCard.DropDownItems.Add(off);
            }
        }

        void SetBits(bool bits)
        {
            Fmt.Bits = bits;
            Settings.Bits = bits;
            Settings.Save();
            lastIconKey = "";
            UpdateUi();
        }

        public void SetCard(string id)
        {
            meter.Select(id);
            Settings.Card = id;
            Settings.Save();
        }

        void EnsureDash()
        {
            if (dash != null && !dash.IsDisposed) return;
            dash = new DashForm(meter);
            IntPtr h = dash.Handle; // tạo sẵn handle (dùng cho menu)
            dash.Deactivate += delegate
            {
                if (!dash.Visible) return;
                dash.Hide();
                dashHiddenAt = DateTime.Now;
            };
        }

        void ShowDash()
        {
            EnsureDash();
            dash.ShowNear(Cursor.Position);
        }

        void ToggleDash()
        {
            if (dash != null && !dash.IsDisposed && dash.Visible) { dash.Hide(); return; }
            // Bấm vào chữ/icon làm bảng mất focus và tự đóng ngay trước đó: coi như bấm để đóng.
            if ((DateTime.Now - dashHiddenAt).TotalMilliseconds < 400) return;
            ShowDash();
        }

        void Quit()
        {
            quitting = true;
            sampler.Dispose();
            bar.Detach();
            tray.Visible = false;
            tray.Dispose();
            if (iconHandle != IntPtr.Zero) Native.DestroyIcon(iconHandle);
            if (dash != null) dash.Dispose();
            if (settingsForm != null) settingsForm.Dispose();
            ExitThread();
        }
    }
}
