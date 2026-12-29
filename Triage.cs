// POE2 Triage: point at an item in Path of Exile 2 and press the hotkey (middle mouse button by default).
// The verdict column appears glued to the game's own item tooltip, with Tier/points beside every mod line.
// C# 5 + WPF, built with the csc that ships with Windows (build.ps1).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;
using SD = System.Drawing;

namespace Poe2Triage
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll", SetLastError = true)] public static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] public static extern bool CloseClipboard();
        [DllImport("user32.dll")] public static extern bool EmptyClipboard();
        [DllImport("user32.dll")] public static extern IntPtr GetClipboardData(uint fmt);
        [DllImport("user32.dll")] public static extern IntPtr SetClipboardData(uint fmt, IntPtr mem);
        [DllImport("kernel32.dll")] public static extern IntPtr GlobalLock(IntPtr h);
        [DllImport("kernel32.dll")] public static extern bool GlobalUnlock(IntPtr h);
        [DllImport("kernel32.dll")] public static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll")] public static extern IntPtr GlobalFree(IntPtr h);
        // the clipboard straight through Windows (17 Dec): WPF's Clipboard waits and retries up to ~1 s while the game still holds it,
        // which froze our window (and the loading dots); these give up at once and the 10 ms tick simply asks again
        public static string ClipText()
        {
            if (!OpenClipboard(IntPtr.Zero)) return null;
            try
            {
                var h = GetClipboardData(13); if (h == IntPtr.Zero) return null;   // CF_UNICODETEXT
                var p = GlobalLock(h); if (p == IntPtr.Zero) return null;
                try { return Marshal.PtrToStringUni(p); } finally { GlobalUnlock(h); }
            }
            finally { CloseClipboard(); }
        }
        public static bool ClipSet(string t)
        {
            for (int i = 0; i < 5; i++)
            {
                if (!OpenClipboard(IntPtr.Zero)) { System.Threading.Thread.Sleep(10); continue; }
                try
                {
                    EmptyClipboard();
                    var bytes = (t.Length + 1) * 2; var h = GlobalAlloc(0x0002, (UIntPtr)bytes); if (h == IntPtr.Zero) return false;   // GMEM_MOVEABLE
                    var p = GlobalLock(h); Marshal.Copy((t + "\0").ToCharArray(), 0, p, t.Length + 1); GlobalUnlock(h);
                    if (SetClipboardData(13, h) == IntPtr.Zero) { GlobalFree(h); return false; }
                    return true;
                }
                finally { CloseClipboard(); }
            }
            return false;
        }
        public delegate IntPtr LowLevelProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, LowLevelProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
        [DllImport("user32.dll")] public static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr hwnd; public uint message; public IntPtr w, l; public uint time; public POINT pt; }
        [StructLayout(LayoutKind.Sequential)] public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public int type; public InputUnion u; }
        [StructLayout(LayoutKind.Explicit)] public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        public static INPUT Key(ushort vk, bool up)
        {
            var i = new INPUT { type = 1 };
            i.u.ki.scan = (ushort)MapVirtualKey(vk, 0); i.u.ki.flags = 0x0008u | (up ? 2u : 0u);   // KEYEVENTF_SCANCODE
            return i;
        }
        public static void Send(params INPUT[] keys) { SendInput((uint)keys.Length, keys, Marshal.SizeOf(typeof(INPUT))); }
    }

    static class Log
    {
        public static string Path;
        public static void Write(string s)
        {
            try
            {
                if (File.Exists(Path) && new FileInfo(Path).Length > 400000) File.Delete(Path);
                File.AppendAllText(Path, DateTime.Now.ToString("dd/MM HH:mm:ss ") + s + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }

    class Config
    {
        public string Hotkey = "MButton";
        public bool SwallowMouse = true;
        public int HideMovePx = 60;
        public int HideSeconds = 30;
        public bool Animations = true;
        public bool SaveDebug = false;   // off by default (18 Dec): a full-screen picture per scan
        public double KeyPoints = 1.0;
        public string TradeLeague = "Standard", TradeStatus = "securable";   // the price from the trade site (18 Dec, owner: Standard)
        public static Config Load(string path)
        {
            var c = new Config();
            try
            {
                if (!File.Exists(path)) return c;
                var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path, Encoding.UTF8));
                object v;
                if (d.TryGetValue("Hotkey", out v)) c.Hotkey = Convert.ToString(v);
                if (d.TryGetValue("SwallowMouse", out v)) c.SwallowMouse = Convert.ToBoolean(v);
                if (d.TryGetValue("HideMovePx", out v)) c.HideMovePx = Convert.ToInt32(v);
                if (d.TryGetValue("HideSeconds", out v)) c.HideSeconds = Convert.ToInt32(v);
                if (d.TryGetValue("Animations", out v)) c.Animations = Convert.ToBoolean(v);
                if (d.TryGetValue("SaveDebug", out v)) c.SaveDebug = Convert.ToBoolean(v);
                if (d.TryGetValue("TradeLeague", out v) && v != null) c.TradeLeague = Convert.ToString(v);
                if (d.TryGetValue("TradeStatus", out v) && v != null) c.TradeStatus = Convert.ToString(v);
                if (d.TryGetValue("KeyPoints", out v)) c.KeyPoints = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception ex) { Log.Write("config: " + ex.Message); }
            return c;
        }
    }

    // the transparent, click-through window the overlay is drawn in
    class Ov : Window
    {
        public IntPtr Handle;
        readonly ContentControl host = new ContentControl();
        public Ov()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
            ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; Focusable = false;
            Left = -20000; Top = -20000; Width = 10; Height = 10; UseLayoutRounding = false;
            Content = host;
            SourceInitialized += delegate
            {
                Handle = new WindowInteropHelper(this).Handle;
                int ex = Native.GetWindowLong(Handle, -20);
                Native.SetWindowLong(Handle, -20, ex | 0x20 | 0x80 | 0x08000000 | 0x80000);   // click-through, tool window, no-activate, layered
            };
        }
        double Dpi() { var s = PresentationSource.FromVisual(this); return s != null && s.CompositionTarget != null ? s.CompositionTarget.TransformToDevice.M11 : 1.0; }

        // show the canvas (built in screen pixels) with its top-left at pixel (x, y)
        public void ShowAt(FrameworkElement cv, int x, int y, double wPx, double hPx)
        {
            double d = Dpi();
            cv.LayoutTransform = new ScaleTransform(1 / d, 1 / d);
            host.Content = cv;
            Width = wPx / d; Height = hPx / d;
            Native.SetWindowPos(Handle, new IntPtr(-1), x, y, (int)Math.Ceiling(wPx), (int)Math.Ceiling(hPx), 0x0010 | 0x0040);   // NOACTIVATE | SHOWWINDOW
        }
        public void Park() { host.Content = null; if (Handle != IntPtr.Zero) Native.SetWindowPos(Handle, IntPtr.Zero, -20000, -20000, 0, 0, 0x0001 | 0x0004 | 0x0010); }
    }

    // loading around the mouse = the Crosshair program's "คลื่นจุด" (dotpulse): halftone dots traced from a GIF,
    // 60 frames x 0.02 s, 4 files by strength (1 / 0.7 / 0.45 / 0.22) that fade out in a circle, a clear hole and
    // an aim dot in the middle (owner 17 Dec, same frames as Crosshair\assets\dotpulse-fade-*.txt), pearl-to-gold.
    class Ripple
    {
        const double Half = 28, Px = 1.7, FrameSec = 0.02;   // frame units ±28; 1.7 px a unit = the owner's crosshair at 170 %
        public const double W = 2 * Half * Px + 12, H = W;
        static Geometry[][] frames;   // [file][frame], frozen
        static readonly double[] Strength = { 1, 0.7, 0.45, 0.22 };
        public static void Load(string dataDir)
        {
            try
            {
                var fr = new Geometry[4][];
                for (int k = 0; k < 4; k++)
                    fr[k] = File.ReadAllLines(System.IO.Path.Combine(dataDir, "loader", "dotpulse-fade-" + (k + 1) + ".txt")).Where(l => l.Trim().Length > 0)
                        .Select(l => { var g = Geometry.Parse(l); g.Freeze(); return g; }).ToArray();
                frames = fr;
            }
            catch (Exception ex) { Log.Write("loader frames: " + ex.Message); }
        }
        public readonly Canvas Root = new Canvas { Width = W, Height = H, IsHitTestVisible = false };
        readonly System.Windows.Shapes.Path[] layers = new System.Windows.Shapes.Path[4];
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        int shown = -1;
        public Ripple(bool animate)
        {
            // pearl in the middle to gold at the edge (the price strip's colours), soft warm glow, thin dark edge for light grounds
            var fill = new RadialGradientBrush(Color.FromRgb(0xFB, 0xF6, 0xEA), Color.FromRgb(0xE2, 0xB6, 0x4E)) { MappingMode = BrushMappingMode.Absolute, Center = new Point(0, 0), GradientOrigin = new Point(0, 0), RadiusX = Half, RadiusY = Half };
            fill.Freeze();
            var art = new Canvas { RenderTransform = new MatrixTransform(Px, 0, 0, Px, W / 2, H / 2) };
            var dots = new Canvas();
            // (no clear hole in the middle any more: it showed as a dark ring round the aim dot, owner 17 Dec)
            dots.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0xF2, 0xD9, 0x96), ShadowDepth = 0, BlurRadius = 5, Opacity = 0.95 };
            for (int k = 0; k < 4; k++) { layers[k] = new System.Windows.Shapes.Path { Fill = fill, Opacity = Strength[k] }; dots.Children.Add(layers[k]); }
            art.Children.Add(dots);
            var aim = new System.Windows.Shapes.Ellipse { Width = 1.4, Height = 1.4, Fill = new SolidColorBrush(Color.FromRgb(0xFB, 0xF6, 0xEA)), Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0xF2, 0xD9, 0x96), ShadowDepth = 0, BlurRadius = 3, Opacity = 0.95 } };
            Canvas.SetLeft(aim, -0.7); Canvas.SetTop(aim, -0.7); art.Children.Add(aim);
            Root.Children.Add(art);
            // (no dark edge: it made a dark ring round the middle dot, owner 17 Dec)
            Frame(0.3);
            if (!animate) return;
            EventHandler tick = (s, e) => Frame(clock.Elapsed.TotalSeconds);
            Root.Loaded += delegate { clock.Restart(); CompositionTarget.Rendering += tick; };
            Root.Unloaded += delegate { CompositionTarget.Rendering -= tick; clock.Stop(); };
        }
        public void Frame(double t)
        {
            var fr = frames; if (fr == null || fr[0].Length == 0) return;
            int n = fr[0].Length, i = (int)(t / FrameSec) % n;
            if (i == shown) return; shown = i;
            for (int k = 0; k < 4; k++) layers[k].Data = i < fr[k].Length ? fr[k][i] : null;
        }
    }

    class App : Application
    {
        static readonly string[] GameProcs = { "PathOfExileSteam", "PathOfExile", "PathOfExile_x64", "PathOfExile_x64Steam", "PathOfExileEGS", "PathOfExile_x64EGS", "PathOfExile_KG", "PathOfExile_x64_KG" };
        const int HotkeyId = 0x5033;
        readonly string dir = AppDomain.CurrentDomain.BaseDirectory;
        Config cfg; Engine engine; Ov ov, loader, pov;   // pov = the market price line under the verdict (18 Dec)
        Market.Trade trade; PriceData pdata;
        HwndSource msg; bool registered; uint hkMods, hkVk;
        DispatcherTimer watch; WF.NotifyIcon tray; Floater floater;
        int seq; Native.POINT anchor; DateTime shownAt; bool showing;
        uint lastPid; bool lastIsGame;

        [STAThread]
        static int Main(string[] args)
        {
            var d = AppDomain.CurrentDomain.BaseDirectory;
            Log.Path = System.IO.Path.Combine(d, "log.txt");
            if (args.Length >= 5 && args[0] == "--test") return Test(args[1], args[2], args[3], args[4]);
            if (args.Length >= 3 && args[0] == "--test-priceline") return TestPriceLine(args[1], args[2], args.Length >= 4 ? args[3] : null);
            if (args.Length >= 3 && args[0] == "--test-trade") return TestTrade(args[1], args[2], args.Length >= 4 ? args[3] : null);
            if (args.Length >= 3 && args[0] == "--runes-book") return RunesBook(args[1], args[2], args.Length > 3 ? args[3] : null);
            if (args.Length >= 2 && args[0] == "--test-runes") return TestRunes(args[1], args.Length > 2 ? args[2] : null, args.Length > 4 ? new SD.Point(int.Parse(args[3]), int.Parse(args[4])) : (SD.Point?)null);
            if (args.Length >= 2 && args[0] == "--test-tips") { new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; File.WriteAllText(args[1], TipHost.Test(), new UTF8Encoding(true)); return 0; }
            if (args.Length >= 2 && args[0] == "--test-price") { new Application(); new Floater(new PriceData(d), System.IO.Path.Combine(d, "price-test.json"), () => { }).Snap(args[1]); return 0; }
            if (args.Length >= 2 && args[0] == "--test-orb")
            {
                string real = System.IO.Path.Combine(d, "price.json"), st = System.IO.Path.Combine(d, "price-test.json"); if (File.Exists(real)) File.Copy(real, st, true);
                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; string say; try { var pd = new PriceData(d); pd.Load(); say = new Floater(pd, st, () => { }).SnapOrb(args[1]); } catch (Exception ex) { say = ex.ToString(); }
                File.WriteAllText(args[1] + ".txt", say, new UTF8Encoding(true)); return 0;
            }
            if (args.Length >= 2 && args[0] == "--test-way")
            {
                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; string say; try { var pd = new PriceData(d); pd.Load(); say = new Floater(pd, System.IO.Path.Combine(d, "price-test.json"), () => { }).SnapWay(args[1]); } catch (Exception ex) { say = ex.ToString(); }
                File.WriteAllText(args[1] + ".txt", say, new UTF8Encoding(true)); return 0;
            }
            if (args.Length >= 2 && args[0] == "--test-mods")
            {
                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; string say; try { var pd = new PriceData(d); pd.Load(); say = new Floater(pd, System.IO.Path.Combine(d, "price-test.json"), () => { }).SnapMods(args[1], args.Length > 2 ? args[2] : ""); } catch (Exception ex) { say = ex.ToString(); }
                File.WriteAllText(args[1] + ".txt", say, new UTF8Encoding(true)); return 0;
            }
            if (args.Length >= 3 && args[0] == "--test-waystone") return WayTest.Run(d, args[1], args[2]);
            if (args.Length >= 3 && args[0] == "--test-mana") return P2bGlow.Test(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "--test-loader") return TestLoader(args[1], args[2]);
            if (args.Length >= 2 && args[0] == "--test-ripple") return TestRipple(args[1]);
            if (args.Length >= 2 && args[0] == "--test-settings")   // pictures of the MOD settings page (nothing is saved)
            {
                var d0 = AppDomain.CurrentDomain.BaseDirectory; var app = new Application();
                var w = new ModSettings(d0, null); w.Snap(args[1]); return 0;
            }
            if (args.Length >= 3 && args[0] == "--test-match")   // lines "thai read|english read|tier" -> item
            {
                var pd = new PriceData(d); pd.Load();
                File.WriteAllLines(args[2], File.ReadAllLines(args[1], Encoding.UTF8).Where(l => l.Contains("|")).Select(l => { var p = l.Split('|'); var xr = new ExchRead { Want = p[0], WantEn = p[1], WantTier = int.Parse(p[2]) }; var it = pd.Match(xr, true);
                    if (it == null && p.Length >= 5) { xr.L = double.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture); xr.R = 1; it = pd.MatchByPrice(xr, pd.Find(p[4])); }
                    return l + " -> " + (it == null ? "-" : it.Name); }), new UTF8Encoding(false));
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--test-find")   // names read off the ค้าเงินตรา page -> item (args[1] = file of names, one per line)
            {
                var pd = new PriceData(d); pd.Load();
                File.WriteAllLines(args[2], File.ReadAllLines(args[1], Encoding.UTF8).Select(n => { var it = pd.Find(n); return n + " -> " + (it == null ? "-" : it.Name); }), new UTF8Encoding(false));
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--test-hover") return TestHover(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "--test-pic") { new Application(); PicTest.Run(args[1], args[2], args.Length > 3 && args[3] == "clip"); return 0; }
            if (args.Length >= 1 && args[0] == "--test-clip")   // write + read the clipboard through Windows, then put the old text back
            {
                var old = Native.ClipText(); var sw = Stopwatch.StartNew();
                bool ok = Native.ClipSet("ทดสอบ POE2Triage ✓"); long t1 = sw.ElapsedMilliseconds; var back = Native.ClipText(); long t2 = sw.ElapsedMilliseconds;
                if (old != null) Native.ClipSet(old);
                File.WriteAllText(args.Length > 1 ? args[1] : "clip.txt", "set " + ok + " " + t1 + " ms, read back " + (back == "ทดสอบ POE2Triage ✓") + " " + (t2 - t1) + " ms, old restored " + (old == null || Native.ClipText() == old), Encoding.UTF8);
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--test-speed") return TestSpeed(args[1], args[2]);
            if (args.Length >= 2 && args[0] == "--test-exchange") return TestExchange(args[1], args.Length > 2 ? args[2] : null);
            if (args.Length >= 1 && args[0] == "--watch") return Watch();
#if LOCALTEST
            if (args.Contains("--hold")) { Thread.Sleep(9000); return 0; }   // stands in for the game watcher: keeps the exe in use
            if (args.Length == 2 && args[0] == "--splash") { Splash.Snap("กำลังอัปเดต POE2Triage 2026.12.25", 0.45, args[1]); return 0; }
#endif
            WithGame = args.Contains("--with-game");
            bool created, fresh = args.Contains("--fresh");   // --fresh = started by the update or by the one-file launcher, which has already looked for one
            using (var mx = new Mutex(true, Update.AppMutex, out created))
            {
                bool again = args.Contains("--restart");   // the restart button: the old one is still closing, and this start looks for an update
                if (!created && !((fresh || again) && Update.Take(mx))) return 0;
                if (!fresh && Update.Run(d, Log.Write))   // friends' copies only (24 Dec); the owner's own build has no version
                    try
                    {
                        Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, string.Join(" ", args) + " --fresh") { WorkingDirectory = d, UseShellExecute = false });
                        mx.ReleaseMutex(); return 0;
                    }
                    catch (Exception ex) { Log.Write("update restart: " + ex.Message); }
#if LOCALTEST
                Log.Write("OPEN " + Update.VersionOf(System.Reflection.Assembly.GetExecutingAssembly().Location) + " " + string.Join(" ", args)); mx.ReleaseMutex(); return 0;
#endif
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Startup += delegate { app.Start(); };
                app.DispatcherUnhandledException += (s, e) => { Log.Write("UI error: " + e.Exception); e.Handled = true; };
                app.Run();
            }
            return 0;
        }

        // ---------- open and close with the game (18 Dec): "POE2Triage.exe --watch" from the Startup folder ----------
        // the watcher has no window: every 3 s, game running + program not running = start it with --with-game; that copy
        // closes itself 10 s after the game is gone. The watcher stops when its Startup shortcut is taken away (tray menu).
        public static bool WithGame;
        public static string WatchLink { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "POE2Triage Game Watch.lnk"); } }
        public static bool GameRunning() { return GameProcs.Any(n => { var ps = Process.GetProcessesByName(n); bool any = ps.Length > 0; foreach (var p in ps) p.Dispose(); return any; }); }
        static int Watch()
        {
            bool created;
            using (var mx = new Mutex(true, "Local\\POE2Triage_Watch", out created))
            {
                if (!created) return 0;
                Log.Write("game watch started");
                var exe = System.Reflection.Assembly.GetExecutingAssembly().Location; DateTime lastStart = DateTime.MinValue;
                while (true)
                {
                    Thread.Sleep(3000);
                    if (!File.Exists(WatchLink)) { Log.Write("game watch stopped (no Startup shortcut)"); return 0; }
                    if ((DateTime.Now - lastStart).TotalSeconds < 20 || !GameRunning()) continue;
                    Mutex m; if (Mutex.TryOpenExisting(Update.AppMutex, out m)) { m.Dispose(); continue; }
                    try { Process.Start(new ProcessStartInfo(exe, "--with-game") { WorkingDirectory = System.IO.Path.GetDirectoryName(exe), UseShellExecute = false }); lastStart = DateTime.Now; Log.Write("game watch: game is on, program started"); }
                    catch (Exception ex) { Log.Write("game watch: " + ex.Message); lastStart = DateTime.Now; }
                }
            }
        }
        public static void SetWatch(bool on)
        {
            var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (!on) { if (File.Exists(WatchLink)) File.Delete(WatchLink); return; }
            var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
            try
            {
                object lnk = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { WatchLink });
                var lt = lnk.GetType();
                Action<string, object> set = (n, v) => lt.InvokeMember(n, System.Reflection.BindingFlags.SetProperty, null, lnk, new[] { v });
                set("TargetPath", exe); set("Arguments", "--watch"); set("WorkingDirectory", System.IO.Path.GetDirectoryName(exe));
                set("IconLocation", exe + ",0"); set("Description", "เปิด POE2Triage เองตอนเปิดเกม POE2");
                lt.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.FinalReleaseComObject(lnk);
            }
            finally { Marshal.FinalReleaseComObject(sh); }
            Process.Start(new ProcessStartInfo(exe, "--watch") { WorkingDirectory = System.IO.Path.GetDirectoryName(exe), UseShellExecute = false });
        }

        // --test-runes <screen picture> [out.txt] [cursor x y on the picture]: read the "ชุดรูปอักขระ" page; a cut-out is pasted onto a dark 1920x1080 screen
        // --runes-book <dir of page pictures> <out dir> [labels.txt]: builds the rune-icon book (RuneIcons.cs) from the owner's pictures of every
        // page. Each picture's rows are read by the text alone; the icons are grouped into glyphs; writes glyphs.png (each glyph's icons side by
        // side, to check by eye), rows.txt (picture, row top, key, what was read) and runebook.json. A labels line "b61 153 3|Exalted Orb" or
        // "b61 153 -" (no price) puts right what the text got wrong.
        static int RunesBook(string dir, string outDir, string labelsF)
        {
            var sb = new StringBuilder();
            try
            {
                Environment.SetEnvironmentVariable("POE2T_NOBOOK", "1");
                Runes.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"));
                Directory.CreateDirectory(outDir);
                var labels = new Dictionary<string, string>(); var cursors = new Dictionary<string, SD.Point>(); var offs = new Dictionary<string, SD.Point>();
                if (labelsF != null && File.Exists(labelsF))
                    foreach (var ln in File.ReadAllLines(labelsF, Encoding.UTF8))
                    {
                        var t = ln.Trim(); if (t.Length == 0 || t.StartsWith("#")) continue;
                        var p = t.Split(new[] { ' ' }, 3); if (p.Length != 3) continue;
                        if (p[0].StartsWith("@")) cursors[p[0].Substring(1)] = new SD.Point(int.Parse(p[1]), int.Parse(p[2])); else labels[p[0] + " " + p[1]] = p[2].Trim();
                    }
                var tiles = new List<Tuple<string, RuneTile, List<float[]>>>();   // picture, icon, its features at small shifts
                var rows = new List<Tuple<string, RowNote, int>>();                 // picture, row, first icon's index in tiles
                foreach (var f in Directory.GetFiles(dir, "*.png").OrderBy(x => x, StringComparer.Ordinal))
                {
                    string name = System.IO.Path.GetFileNameWithoutExtension(f);
                    using (var src = new SD.Bitmap(f))
                    using (var bmp = new SD.Bitmap(Math.Max(1920, src.Width), Math.Max(1080, src.Height), SD.Imaging.PixelFormat.Format32bppArgb))
                    {
                        // a cut-out is pasted onto a dark 1920x1080 screen, as --test-runes does
                        int ox = (bmp.Width - src.Width) / 2, oy = (bmp.Height - src.Height) / 2; offs[name] = new SD.Point(ox, oy);
                        using (var g0 = SD.Graphics.FromImage(bmp)) { g0.Clear(SD.Color.FromArgb(20, 18, 16)); g0.DrawImage(src, ox, oy, src.Width, src.Height); }
                        SD.Point cur; if (!cursors.TryGetValue(name, out cur)) cur = new SD.Point(300, 400);
                        int stride; var px = Pixels(bmp, out stride);
                        Func<int, int, int> lum = (x, y) => { int i = y * stride + x * 4; return (px[i + 2] * 3 + px[i + 1] * 6 + px[i]) / 10; };
                        Runes.Notes = new List<RowNote>();
                        Runes.Read(px, stride, bmp.Width, bmp.Height, new SD.Point(ox + cur.X, oy + cur.Y), null);
                        foreach (var n in Runes.Notes)
                        {
                            string lb; if (labels.TryGetValue(name + " " + n.Y, out lb) && lb == "skip") continue;   // e.g. icons covered by another program
                            rows.Add(Tuple.Create(name, n, tiles.Count));
                            foreach (var t in n.Tiles) tiles.Add(Tuple.Create(name, t, RuneIcons.Shifts(lum, t)));
                        }
                        Runes.Notes = null;
                    }
                }
                // glyphs: each icon joins the first glyph it matches, else starts one; then each glyph = the mean of its icons, and once more
                var protos = new List<float[]>(); var of = new int[tiles.Count];
                for (int pass = 0; pass < 3; pass++)
                {
                    var sums = new List<double[]>(); var cnt = new List<int>();
                    for (int i = 0; i < tiles.Count; i++)
                    {
                        var sh = tiles[i].Item3; int bi = -1; double bs = -1;
                        for (int g = 0; g < protos.Count; g++) { double d = RuneIcons.Match(sh, protos[g]); if (d > bs) { bs = d; bi = g; } }
                        if (bs < RuneIcons.Same && pass == 0) { protos.Add(sh[17]); bi = protos.Count - 1; }
                        of[i] = bi;
                        while (sums.Count < protos.Count) { sums.Add(new double[RuneIcons.GN * RuneIcons.GN]); cnt.Add(0); }
                        var al = sh.OrderByDescending(v => RuneIcons.Dot(v, protos[bi])).First();
                        for (int k = 0; k < al.Length; k++) sums[bi][k] += al[k];
                        cnt[bi]++;
                    }
                    for (int g = 0; g < protos.Count; g++)
                    {
                        if (cnt[g] == 0) continue;
                        double l2 = Math.Sqrt(sums[g].Sum(v => v * v)); protos[g] = sums[g].Select(v => (float)(v / l2)).ToArray();
                    }
                }
                // each icon's match to its glyph and to the next best (how sure the grouping is)
                var book = new Dictionary<string, List<string>>(); var ci = System.Globalization.CultureInfo.InvariantCulture;
                foreach (var r in rows)
                {
                    var ids = new List<string>(); double worst = 1, gap = 1;
                    for (int k = 0; k < r.Item2.Tiles.Count; k++)
                    {
                        int i = r.Item3 + k; var sh = tiles[i].Item3;
                        var ms = protos.Select((p, g) => new { g, d = RuneIcons.Match(sh, p) }).OrderByDescending(z => z.d).ToList();
                        ids.Add(ms[0].g.ToString(ci)); worst = Math.Min(worst, ms[0].d); if (ms.Count > 1) gap = Math.Min(gap, ms[0].d - ms[1].d);
                    }
                    string key = string.Join(".", ids), id = r.Item1 + " " + r.Item2.Y, said = r.Item2.Outcome, lab;
                    bool fixedByLabel = labels.TryGetValue(id, out lab); string outc = fixedByLabel ? lab : said;
                    sb.AppendLine(id + "\t" + (key == "" ? "(no icons)" : key) + "\t" + outc + (fixedByLabel ? "   (label; read " + said + ")" : "") + "\tmatch " + worst.ToString("0.00", ci) + " gap " + gap.ToString("0.00", ci));
                    if (key == "" || outc == "skip") continue;
                    List<string> l; if (!book.TryGetValue(key, out l)) book[key] = l = new List<string>();
                    string o2 = outc.StartsWith("-") ? "-" : outc; if (!l.Contains(o2)) l.Add(o2);
                }
                foreach (var kv in book.Where(z => z.Value.Count > 1)) sb.AppendLine("SEVERAL\t" + kv.Key + "\t" + string.Join(" / ", kv.Value));
                // how alike the glyphs are, pair by pair (best shift of one glyph's first icon against the other)
                var firstOf = new int[protos.Count]; for (int g = 0; g < protos.Count; g++) firstOf[g] = Array.IndexOf(of, g);
                var pairs = new List<Tuple<double, int, int>>();
                for (int a = 0; a < protos.Count; a++) for (int c = a + 1; c < protos.Count; c++)
                {
                    double d1 = firstOf[a] >= 0 ? RuneIcons.Match(tiles[firstOf[a]].Item3, protos[c]) : 0, d2 = firstOf[c] >= 0 ? RuneIcons.Match(tiles[firstOf[c]].Item3, protos[a]) : 0;
                    pairs.Add(Tuple.Create(Math.Max(d1, d2), a, c));
                }
                foreach (var pr in pairs.OrderByDescending(z => z.Item1).Take(45)) sb.AppendLine("ALIKE\t" + pr.Item2 + "-" + pr.Item3 + "\t" + pr.Item1.ToString("0.000", ci));
                sb.AppendLine("glyphs " + protos.Count + ", icons " + tiles.Count + ", rows " + rows.Count + ", keys " + book.Count);
                File.WriteAllText(System.IO.Path.Combine(outDir, "rows.txt"), sb.ToString(), Encoding.UTF8);
                var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var o = new Dictionary<string, object> { { "glyphs", protos.Select(p => string.Join(",", p.Select(v => v.ToString("0.###", ci)).ToArray())).ToArray() }, { "book", book.ToDictionary(z => z.Key, z => (object)z.Value.ToArray()) } };
                File.WriteAllText(System.IO.Path.Combine(outDir, "runebook.json"), js.Serialize(o), Encoding.UTF8);
                // glyphs.png: one line per glyph, up to 20 of its icons (2x)
                int cell = 76, per = 20;
                using (var sheet = new SD.Bitmap(40 + cell * per, Math.Max(1, protos.Count) * cell))
                using (var g = SD.Graphics.FromImage(sheet))
                {
                    g.Clear(SD.Color.FromArgb(30, 30, 34)); g.InterpolationMode = SD.Drawing2D.InterpolationMode.NearestNeighbor;
                    var open = new Dictionary<string, SD.Bitmap>();
                    using (var font = new SD.Font("Segoe UI", 11f))
                        for (int p = 0; p < protos.Count; p++)
                        {
                            g.DrawString(p.ToString(ci), font, SD.Brushes.White, 4, p * cell + 26);
                            int n = 0;
                            for (int i = 0; i < tiles.Count && n < per; i++)
                            {
                                if (of[i] != p) continue;
                                SD.Bitmap src; string pf = System.IO.Path.Combine(dir, tiles[i].Item1 + ".png");
                                if (!open.TryGetValue(pf, out src)) open[pf] = src = new SD.Bitmap(pf);
                                var t = tiles[i].Item2;
                                var o0 = offs[tiles[i].Item1];
                                g.DrawImage(src, new SD.Rectangle(40 + n * cell + 1, p * cell + 1, cell - 2, cell - 2), new SD.Rectangle(t.X - o0.X - 1, t.Y - o0.Y - 1, t.Size + 3, t.Size + 3), SD.GraphicsUnit.Pixel);
                                n++;
                            }
                        }
                    foreach (var b in open.Values) b.Dispose();
                    sheet.Save(System.IO.Path.Combine(outDir, "glyphs.png"), ImageFormat.Png);
                }
            }
            catch (Exception ex) { sb.AppendLine("EXCEPTION " + ex); File.WriteAllText(System.IO.Path.Combine(outDir, "rows.txt"), sb.ToString(), Encoding.UTF8); return 1; }
            return 0;
        }

        static int TestRunes(string shotF, string outF, SD.Point? at)
        {
            var sb = new StringBuilder();
            try
            {
                Runes.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"));
                using (var src = new SD.Bitmap(shotF))
                using (var bmp = new SD.Bitmap(Math.Max(1920, src.Width), Math.Max(1080, src.Height), SD.Imaging.PixelFormat.Format32bppArgb))
                {
                    int ox = (bmp.Width - src.Width) / 2, oy = (bmp.Height - src.Height) / 2;
                    using (var g = SD.Graphics.FromImage(bmp)) { g.Clear(SD.Color.FromArgb(20, 18, 16)); g.DrawImage(src, ox, oy, src.Width, src.Height); }
                    var sw = Stopwatch.StartNew();
                    int stride; var px = Pixels(bmp, out stride);
                    var r = Runes.Read(px, stride, bmp.Width, bmp.Height, at.HasValue ? new SD.Point(ox + at.Value.X, oy + at.Value.Y) : new SD.Point(ox + src.Width / 2, oy + src.Height / 3), sb);
                    sb.AppendLine("time " + sw.ElapsedMilliseconds + " ms");
                    sb.AppendLine(r == null ? "not found" : string.Join("\r\n", r.Select(x => x.Q + "x " + x.En + " / " + x.Th + (x.Alt != null ? "   ? " + x.Alt : ""))));
                }
            }
            catch (Exception ex) { sb.AppendLine("EXCEPTION " + ex); }
            if (outF != null) File.WriteAllText(outF, sb.ToString(), Encoding.UTF8); else Console.Out.Write(sb.ToString());
            return 0;
        }
        // --test-speed <adv.txt> <screen>: how long each part of an item scan takes (ms), 3 runs
        static int TestSpeed(string advF, string shotF)
        {
            var d = AppDomain.CurrentDomain.BaseDirectory; var o = new StringBuilder();
            var eng = new Engine(System.IO.Path.Combine(d, "data")); Runes.Load(System.IO.Path.Combine(d, "data"));
            var adv = File.ReadAllText(advF, Encoding.UTF8);
            for (int run = 0; run < 3; run++)
            {
                var sw = Stopwatch.StartNew(); long t0;
                using (var src = new SD.Bitmap(shotF))
                using (var bmp = new SD.Bitmap(src.Width, src.Height, SD.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = SD.Graphics.FromImage(bmp)) g.DrawImage(src, 0, 0, src.Width, src.Height);
                    sw.Restart(); int stride; var px = Pixels(bmp, out stride); o.Append("pixels " + sw.ElapsedMilliseconds);
                    var cur = new SD.Point(bmp.Width / 2, bmp.Height / 3);
                    sw.Restart(); Runes.Read(px, stride, bmp.Width, bmp.Height, cur, null); o.Append(" | runes " + sw.ElapsedMilliseconds);
                    sw.Restart(); Exch.Find(px, stride, bmp.Width, bmp.Height, null); o.Append(" | exchange " + sw.ElapsedMilliseconds);
                    sw.Restart(); var r = eng.Judge(adv, null); o.Append(" | judge " + sw.ElapsedMilliseconds);
                    sw.Restart(); var sb = new StringBuilder(); var lay = r.Message == null ? Order.Pick(r, Detect.FindAll(bmp, cur, r.Lines.Count, sb), sb) : null; o.Append(" | tooltip " + sw.ElapsedMilliseconds);
                    sw.Restart(); using (var ms = new MemoryStream()) bmp.Save(ms, ImageFormat.Png); t0 = sw.ElapsedMilliseconds; o.AppendLine(" | debug png " + t0);
                }
            }
            Console.Out.Write(o.ToString()); return 0;
        }
        // --test-exchange <screen> [out.txt]: read the ค้าเงินตรา window, then the item and its price from it
        static int TestExchange(string shotF, string outF)
        {
            var sb = new StringBuilder();
            try
            {
                var d = AppDomain.CurrentDomain.BaseDirectory;
                using (var src = new SD.Bitmap(shotF))
                using (var bmp = new SD.Bitmap(src.Width, src.Height, SD.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = SD.Graphics.FromImage(bmp)) g.DrawImage(src, 0, 0, src.Width, src.Height);
                    var sw = Stopwatch.StartNew();
                    int stride; var px = Pixels(bmp, out stride);
                    var x = Exch.Read(px, stride, bmp.Width, bmp.Height, sb);
                    sb.AppendLine("time " + sw.ElapsedMilliseconds + " ms");
                    if (x == null) sb.AppendLine("not found");
                    else
                    {
                        var pd = new PriceData(d); pd.Load();
                        var w = pd.Match(x, true); var h = pd.Match(x, false); if (w == null) w = pd.MatchByPrice(x, h);
                        sb.AppendLine("want " + (w != null ? w.Name : "?") + " / have " + (h != null ? h.Name : "?") + " / rate " + x.Rate);
                        if (w != null && h != null) sb.AppendLine("price " + PriceData.Fmt(x.R / x.L * h.V * pd.Ex) + " Ex (poe.ninja " + PriceData.Fmt(w.V * pd.Ex) + " Ex)");
                    }
                }
            }
            catch (Exception ex) { sb.AppendLine("EXCEPTION " + ex); }
            if (outF != null) File.WriteAllText(outF, sb.ToString(), Encoding.UTF8); else Console.Out.Write(sb.ToString());
            return 0;
        }
        public static byte[] Pixels(SD.Bitmap b, out int stride)
        {
            var d = b.LockBits(new SD.Rectangle(0, 0, b.Width, b.Height), SD.Imaging.ImageLockMode.ReadOnly, SD.Imaging.PixelFormat.Format32bppArgb);
            var px = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length); stride = d.Stride; b.UnlockBits(d);
            return px;
        }

        // --test-loader <screen> <out.png>: the running light frozen a third of the way along, drawn onto the picture
        // --test-ripple <out.png>: 6 moments of the loading dot wave, on a dark and a parchment ground, 3x
        static int TestRipple(string outF)
        {
            new Application(); Ripple.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"));
            var row = new StackPanel { Background = new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x30)) };
            foreach (var bg in new[] { Color.FromRgb(0x14, 0x16, 0x1A), Color.FromRgb(0x2E, 0x3A, 0x2A), Color.FromRgb(0xC9, 0xBC, 0xA0) })
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var t in new[] { 0.0, 0.2, 0.4, 0.6, 0.8, 1.0 })
                {
                    var r = new Ripple(false); r.Frame(t);
                    line.Children.Add(new Border { Background = new SolidColorBrush(bg), Child = r.Root, Margin = new Thickness(2) });
                }
                row.Children.Add(line);
            }
            row.LayoutTransform = new ScaleTransform(3, 3);
            row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); row.Arrange(new Rect(row.DesiredSize)); row.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)row.DesiredSize.Width, (int)row.DesiredSize.Height, 96, 96, PixelFormats.Pbgra32); rtb.Render(row);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(outF)) enc.Save(f);
            return 0;
        }
        static int TestLoader(string shotF, string outF)
        {
            new Application();
            using (var bmp = new SD.Bitmap(shotF))
            {
                var shot = new SD.Bitmap(bmp.Width, bmp.Height, SD.Imaging.PixelFormat.Format32bppArgb);
                using (var g = SD.Graphics.FromImage(shot)) g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height);
                var hs = Detect.Headers(shot, new SD.Point(shot.Width / 2, shot.Height / 2));
                File.WriteAllText(outF + ".txt", string.Join("\r\n", hs.Select(h => "header x " + h.Left + ".." + h.Right + " y " + h.HeaderTop + ".." + h.HeaderBottom)));
                if (hs.Count == 0) return 1;
                Rect area; var cv = Scene.Loader(hs[0], out area);
                foreach (Canvas clip in cv.Children) foreach (UIElement bar in clip.Children) { bar.BeginAnimation(Canvas.LeftProperty, null); Canvas.SetLeft(bar, clip.Width / 3); }
                var root = new Canvas { Width = shot.Width, Height = shot.Height };
                root.Children.Add(new System.Windows.Controls.Image { Source = ToSource(shot), Width = shot.Width, Height = shot.Height });
                Canvas.SetLeft(cv, area.X); Canvas.SetTop(cv, area.Y); root.Children.Add(cv);
                root.Measure(new Size(shot.Width, shot.Height)); root.Arrange(new Rect(0, 0, shot.Width, shot.Height)); root.UpdateLayout();
                var rtb = new RenderTargetBitmap(shot.Width, shot.Height, 96, 96, PixelFormats.Pbgra32); rtb.Render(root);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var f = File.Create(outF)) enc.Save(f);
            }
            return 0;
        }

        // --test <advanced.txt> <plain.txt|-> <screen.png> <out.png>: score, find the tooltip, draw onto the picture
        // what the scan key does with the thing under the mouse, no window: --test-hover <folder of copied texts (*.txt)> <out.png>
        // (+ out.png.txt: each file -> the exchange item + pile, or "gear: ..." = goes the old way)
        static int TestHover(string folder, string outPng)
        {
            new Application(); var sb = new StringBuilder(); var d = Dispatcher.CurrentDispatcher;
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            var pd = new PriceData(dir); pd.Load(); pd.LoadGame(); pd.LoadExtra(false);
            var eng = new Engine(System.IO.Path.Combine(dir, "data"));
            string real = System.IO.Path.Combine(dir, "price.json"), st = System.IO.Path.Combine(dir, "price-test.json"); if (File.Exists(real)) File.Copy(real, st, true);   // the owner's unit, never his file
            var fl = new Floater(pd, st, () => { }); fl.LoadState();
            var sp = new StackPanel { Background = Look.B("#FF3A3A3A") };
            foreach (var f in Directory.GetFiles(folder, "*.txt").OrderBy(x => x, StringComparer.Ordinal))
            {
                var t = File.ReadAllText(f, Encoding.UTF8); int q; var w = Stopwatch.StartNew(); var it = pd.FromCopy(t, out q); w.Stop();
                string nm = System.IO.Path.GetFileName(f) + " -> ";
                if (it == null) { var r = eng.Judge(t, null); sb.AppendLine(nm + "gear: " + (r.Message ?? r.Verdict + " " + r.Score.ToString(System.Globalization.CultureInfo.InvariantCulture))); continue; }
                sb.AppendLine(nm + q + "x " + it.Name + " = " + pd.Val(it).ToString(System.Globalization.CultureInfo.InvariantCulture) + " div (" + w.ElapsedMilliseconds + " ms)");
                if (sp.Children.Count < 12) { var b = fl.HoverCard(it, q); b.Margin = new Thickness(10, 10, 10, 0); b.HorizontalAlignment = HorizontalAlignment.Left; sp.Children.Add(b); }
            }
            // every name the exchange has must come back as itself, in Thai and in English
            int bad = 0, n = 0;
            foreach (var it in pd.Items.Values.Concat(pd.Extra.Values.Where(x => !pd.Items.Values.Any(y => y.Name == x.Name))).Where(x => x.Cat != "Waystones"))
                foreach (var name in new[] { it.Name, pd.Th(it) }.Where(x => x != null))
                {
                    int q; n++; var got = pd.FromCopy("\uFEFFชนิดไอเทม: x\r\nความหายาก: เงินตรา\r\n" + name + "\r\n--------\r\nจำนวน: 1,234/20\r\n", out q);
                    if (got == null || got.Name != it.Name || q != 1234) { bad++; sb.AppendLine("BAD " + name + " -> " + (got == null ? "-" : got.Name) + " " + q); }
                }
            sb.AppendLine("names " + n + ", wrong " + bad);
            var scr = new SD.Rectangle(0, 0, 1920, 1080);
            foreach (var m in new[] { new SD.Point(300, 300), new SD.Point(1890, 620), new SD.Point(1890, 1070), new SD.Point(5, 1075) }) { var a = HoverAt(m, scr, new Size(330, 80)); sb.AppendLine("mouse " + m.X + "," + m.Y + " -> card " + a.X + "," + a.Y); }
            var until = DateTime.Now.AddSeconds(3); while (DateTime.Now < until) { d.Invoke(DispatcherPriority.Background, new Action(() => { })); Thread.Sleep(50); }
            sp.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); sp.Arrange(new Rect(sp.DesiredSize)); sp.UpdateLayout();
            if (sp.ActualWidth > 0)
            {
                var rtb = new RenderTargetBitmap((int)Math.Ceiling(sp.ActualWidth), (int)Math.Ceiling(sp.ActualHeight) + 10, 96, 96, PixelFormats.Pbgra32); rtb.Render(sp);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb)); using (var f = File.Create(outPng)) enc.Save(f);
            }
            File.WriteAllText(outPng + ".txt", sb.ToString(), Encoding.UTF8);
            return 0;
        }

        static int TestPriceLine(string advFile, string outPng, string league)
        {
            new Application();
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            var adv = File.ReadAllText(advFile, Encoding.UTF8);
            var cfg = Config.Load(System.IO.Path.Combine(dir, "config.json"));
            var eng = new Engine(System.IO.Path.Combine(dir, "data")) { KeyPoints = cfg.KeyPoints };
            var r = eng.Judge(adv, null);
            var tr = new Market.Trade(dir, new Market.TradeCfg { League = league ?? cfg.TradeLeague, Status = cfg.TradeStatus }); tr.LoadStatic();
            var it = Market.Parser.Parse(adv.Replace("\uFEFF", ""), tr.Stats, tr.Bases, tr.Statics);
            if (r.Message == null) Market.Keys.Mark(it, r.Lines.Where(l => l.Key).Select(l => l.Text));
            var pr = tr.Check(it);
            var pd = new PriceData(dir); pd.Load();
            var d = Dispatcher.CurrentDispatcher;
            var bs = new List<Border> { PriceLine(null, "กำลังค้นราคาตลาด…", 650, 1, pd, tr.League, d), PriceLine(pr, null, 650, 1, pd, tr.League, d) };
            var sp = new StackPanel { Background = Look.B("#FF3A3A3A") }; foreach (var b in bs) { b.Margin = new Thickness(10); sp.Children.Add(b); }
            // let the currency pictures load
            var until = DateTime.Now.AddSeconds(4); while (DateTime.Now < until) { d.Invoke(DispatcherPriority.Background, new Action(() => { })); Thread.Sleep(50); }
            sp.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); sp.Arrange(new Rect(sp.DesiredSize)); sp.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(sp.ActualWidth), (int)Math.Ceiling(sp.ActualHeight), 96, 96, PixelFormats.Pbgra32); rtb.Render(sp);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb)); using (var f = File.Create(outPng)) enc.Save(f);
            File.WriteAllText(outPng + ".txt", (pr.Error ?? "") + " similar " + pr.Similar + " · " + string.Join(" | ", pr.Cheapest.Select(x => x.Amount + " " + x.Cur + " " + Age(x.At))) + "\r\n" + pr.Url, Encoding.UTF8);
            return 0;
        }

        // the trade-site price of a copied item, no window: --test-trade <adv.txt> <out.txt> [league]
        static int TestTrade(string advFile, string outFile, string league)
        {
            var sb = new StringBuilder();
            try
            {
                var dir = AppDomain.CurrentDomain.BaseDirectory; Log.Path = System.IO.Path.Combine(dir, "log.txt");
                var adv = File.ReadAllText(advFile, Encoding.UTF8);
                var cfg = Config.Load(System.IO.Path.Combine(dir, "config.json"));
                var eng = new Engine(System.IO.Path.Combine(dir, "data")) { KeyPoints = cfg.KeyPoints };
                var r = eng.Judge(adv, null);
                sb.AppendLine(Engine.Describe(r).TrimEnd());
                var tr = new Market.Trade(dir, new Market.TradeCfg { League = league ?? cfg.TradeLeague, Status = cfg.TradeStatus }) { Debug = sb };
                tr.LoadStatic();
                var it = Market.Parser.Parse(adv.Replace("\uFEFF", ""), tr.Stats, tr.Bases, tr.Statics);
                if (it == null) { sb.AppendLine("parse: null"); File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8); return 1; }
                if (r.Message == null) Market.Keys.Mark(it, r.Lines.Where(l => l.Key).Select(l => l.Text));
                sb.AppendLine("item: " + it.Rarity + " / " + it.Title + " / base " + it.Base + " / group " + it.Group + " / cat " + it.Category);
                foreach (var m in it.Mods) sb.AppendLine("  mod " + m.Kind + " T" + m.Tier + (m.Need ? " KEY " : " ") + m.StatId + " = " + m.Value + "  " + m.Text + "  | " + m.EnText);
                var pr = tr.Check(it);
                sb.AppendLine("league " + tr.League + (pr.Error != null ? " error: " + pr.Error : ""));
                foreach (var row in pr.Rows) sb.AppendLine("  price " + row.Amount + " " + row.Short + " (x" + row.Total + ", new " + row.Recent + (row.Fast ? ", fast" : "") + ")");
                sb.AppendLine("note: " + pr.Note); sb.AppendLine("url: " + pr.Url);
            }
            catch (Exception ex) { sb.AppendLine("error: " + ex); }
            File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8);
            return 0;
        }

        static int Test(string advF, string plainF, string shotF, string outF)
        {
            var d = AppDomain.CurrentDomain.BaseDirectory;
            var sb = new StringBuilder();
            try
            {
                var eng = new Engine(System.IO.Path.Combine(d, "data"));
                var adv = File.ReadAllText(advF, Encoding.UTF8);
                var plain = plainF == "-" ? null : File.ReadAllText(plainF, Encoding.UTF8);
                var r = eng.Judge(adv, plain);
                sb.AppendLine(Engine.Describe(r));
                new Application();
                using (var bmp = new SD.Bitmap(shotF))
                {
                    var shot = new SD.Bitmap(bmp.Width, bmp.Height, SD.Imaging.PixelFormat.Format32bppArgb);
                    using (var g = SD.Graphics.FromImage(shot)) g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    Layout lay = r.Message == null ? Order.Pick(r, Detect.FindAll(shot, new SD.Point(shot.Width / 2, shot.Height / 2), r.Lines.Count, sb), sb) : null;
                    sb.AppendLine("time detect " + sw.ElapsedMilliseconds + " ms"); sw.Restart();
                    sb.AppendLine(lay == null ? "tooltip: not found" : "tooltip: x " + lay.Left + ".." + lay.Right + " header " + lay.HeaderTop + ".." + lay.HeaderBottom + " lines " + string.Join(", ", lay.Lines.Select(l => (int)l.Y + "[" + l.X0 + "-" + l.X1 + "]")));
                    FrameworkElement cv; Rect area;
                    if (r.Message != null) { cv = new Painter(new Canvas(), 1, false).Note(r.Message); area = new Rect(20, 20, 0, 0); }
                    else if (lay != null) cv = Scene.Build(r, lay, new SD.Rectangle(0, 0, shot.Width, shot.Height), false, out area);
                    else { cv = Scene.Panel(r, false, out area); area.X = 20; area.Y = 20; }
                    sb.AppendLine("time build " + sw.ElapsedMilliseconds + " ms");
                    // the picture and the overlay side by side in one canvas, rendered straight to a bitmap
                    var root = new Canvas { Width = shot.Width, Height = shot.Height };
                    var img = new System.Windows.Controls.Image { Source = ToSource(shot), Width = shot.Width, Height = shot.Height };
                    root.Children.Add(img);
                    Canvas.SetLeft(cv, area.X); Canvas.SetTop(cv, area.Y); root.Children.Add(cv);
                    root.Measure(new Size(shot.Width, shot.Height)); root.Arrange(new Rect(0, 0, shot.Width, shot.Height)); root.UpdateLayout();
                    var rtb = new RenderTargetBitmap(shot.Width, shot.Height, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(root);
                    var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                    using (var f = File.Create(outF)) enc.Save(f);
                }
            }
            catch (Exception ex) { sb.AppendLine("EXCEPTION " + ex); }
            File.WriteAllText(outF + ".txt", sb.ToString(), Encoding.UTF8);
            return 0;
        }

        static BitmapSource ToSource(SD.Bitmap b)
        {
            using (var ms = new MemoryStream())
            {
                b.Save(ms, ImageFormat.Png); ms.Position = 0;
                var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = ms; bi.EndInit(); bi.Freeze();
                return bi;
            }
        }

        void Start()
        {
            cfg = Config.Load(System.IO.Path.Combine(dir, "config.json"));
            try { engine = new Engine(System.IO.Path.Combine(dir, "data")); engine.KeyPoints = cfg.KeyPoints; }
            catch (Exception ex) { Log.Write("data: " + ex); }
            ParseHotkey(cfg.Hotkey);
            ov = new Ov(); ov.Show(); ov.Park();
            pov = new Ov(); pov.Show(); pov.Park();
            trade = new Market.Trade(dir, new Market.TradeCfg { League = cfg.TradeLeague, Status = cfg.TradeStatus });
            Task.Run(() => { try { trade.LoadStatic(); } catch (Exception ex) { Log.Write("trade data: " + ex.Message); } });
            loader = new Ov(); loader.Show(); loader.Park();
            var p = new HwndSourceParameters("POE2TriageMsg") { ParentWindow = new IntPtr(-3), Width = 0, Height = 0, WindowStyle = 0 };
            msg = new HwndSource(p); msg.AddHook(Hook);

            tray = new WF.NotifyIcon { Text = "ตัวคัดไอเทม POE2 (" + HotkeyThai(cfg.Hotkey) + ")", Visible = true, Icon = TrayIcon() };
            var menu = new WF.ContextMenuStrip();
            howTo = menu.Items.Add("วิธีใช้: ชี้ของในเกมแล้วกด " + HotkeyThai(cfg.Hotkey)); howTo.Enabled = false;
            // (17 Dec, owner: settings file / weight table / reload taken off the menu — the files stay, a restart reads them)
            menu.Items.Add("-");
            var watchItem = new WF.ToolStripMenuItem("เปิด/ปิดเองตามเกม") { CheckOnClick = false, Checked = File.Exists(WatchLink), ToolTipText = "เปิดเกม POE2 แล้วโปรแกรมเปิดเอง ปิดเกมแล้วปิดตาม (เริ่มทำงานตอนเข้า Windows)" };
            watchItem.Click += delegate
            {
                try { SetWatch(!File.Exists(WatchLink)); } catch (Exception ex) { Log.Write("game watch set: " + ex.Message); }
                watchItem.Checked = File.Exists(WatchLink);
            };
            menu.Items.Add(watchItem);
            menu.Items.Add("ปิดโปรแกรม", null, delegate { Quit(); });
            tray.ContextMenuStrip = menu;

            var dataDir = System.IO.Path.Combine(dir, "data");
            Task.Factory.StartNew(() => Runes.Load(dataDir));
            Task.Factory.StartNew(() => Ripple.Load(dataDir));   // the loading dot wave's 240 frames   // draws the ~300 reward names once
            // the floating Vaal Orb with the price compare (17 Dec)
            try
            {
                var pd = new PriceData(dir); pd.Load(); pd.LoadGame(); Task.Run(() => pd.LoadExtra(true)); pdata = pd;
                floater = new Floater(pd, System.IO.Path.Combine(dir, "price.json"), () => Quit());
                floater.Restart = Restart;
                floater.ScanExchange = ScanExchangeNow;   // the Simplifying Ratios page's scan button
                floater.GetKey = () => cfg.Hotkey; floater.StartCapture = BeginCapture; floater.FinishCapture = EndCapture; floater.OpenSettings = OpenSettings;
                floater.Show();   // owner 19 Dec: the orb stays when the game is minimized (it used to show only with the game in front)
            }
            catch (Exception ex) { Log.Write("floater: " + ex); }
            try { P2bGlow.Start(); } catch (Exception ex) { Log.Write("mana: " + ex); }   // rainbow in the mana bar over the head while mana is above its maximum (moved here from POE2BuildOverlay, 29 Dec)

            watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            watch.Tick += delegate { Tick(); };
            watch.Start();
            Log.Write("started, hotkey " + cfg.Hotkey);
        }

        // the program logo (logo.ico, 24 Dec: the POE2 logo; the floating icon on the screen uses it too); the drawn T only if that can't be read
        static SD.Icon TrayIcon()
        {
            try
            {
                var f = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo.ico");
                if (File.Exists(f)) return new SD.Icon(f, WF.SystemInformation.SmallIconSize);
                using (var big = SD.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location)) return new SD.Icon(big, WF.SystemInformation.SmallIconSize);
            }
            catch { return MakeIcon(); }
        }
        static SD.Icon MakeIcon()
        {
            using (var bmp = new SD.Bitmap(32, 32))
            {
                using (var g = SD.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
                    g.Clear(SD.Color.Transparent);
                    using (var b = new SD.SolidBrush(SD.Color.FromArgb(0xEF, 0xCF, 0x6A))) g.FillRectangle(b, 3, 2, 26, 28);
                    using (var b = new SD.SolidBrush(SD.Color.FromArgb(0x1E, 0x17, 0x02))) { g.FillRectangle(b, 3, 2, 26, 9); }
                    using (var b = new SD.SolidBrush(SD.Color.FromArgb(0x1E, 0x17, 0x02))) using (var f = new SD.Font("Georgia", 12, SD.FontStyle.Bold, SD.GraphicsUnit.Pixel)) g.DrawString("T", f, b, 10, 13);
                }
                return SD.Icon.FromHandle(bmp.GetHicon());
            }
        }

        WF.ToolStripItem howTo;
        // the MOD score settings page (gear on the Vaal Orb, 17 Dec): one window; every change reloads the scores
        ModSettings settings;
        void OpenSettings()
        {
            if (settings != null) { settings.Activate(); return; }
            try
            {
                settings = new ModSettings(dir, () => { try { engine = new Engine(System.IO.Path.Combine(dir, "data")); engine.KeyPoints = cfg.KeyPoints; } catch (Exception ex) { Log.Write("data: " + ex); } });
                settings.Closed += delegate { settings = null; };
                settings.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                settings.Show(); settings.Activate();
            }
            catch (Exception ex) { Log.Write("settings: " + ex); settings = null; }
        }
        // the new one waits for this one to let go of the mutex; the file on the disk is started, so a newer build put there comes up
        void Restart()
        {
            var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            try { Process.Start(new ProcessStartInfo(exe, "--restart" + (WithGame ? " --with-game" : "")) { WorkingDirectory = dir, UseShellExecute = false }); Log.Write("restart"); }
            catch (Exception ex) { Log.Write("restart: " + ex.Message); return; }
            Quit();
        }
        void Quit() { if (settings != null) settings.Close(); if (floater != null) floater.Close(); Unregister(); tray.Visible = false; tray.Dispose(); Shutdown(); }

        // ---------- hotkey: keyboard combo ("F2", "Ctrl+D") or mouse button ("MButton", "XButton1", "XButton2") ----------
        int mouseBtn; IntPtr mouseHook; Native.LowLevelProc hookProc; bool swallowUp;
        void ParseHotkey(string s)
        {
            hkMods = 0x4000; hkVk = 0; mouseBtn = 0;
            foreach (var part in (s ?? "MButton").Split('+').Select(x => x.Trim()))
            {
                var k = part.ToLowerInvariant();
                if (k == "ctrl" || k == "control") hkMods |= 2;
                else if (k == "alt") hkMods |= 1;
                else if (k == "shift") hkMods |= 4;
                else if (k == "mbutton" || k == "middle") mouseBtn = 1;
                else if (k == "xbutton1") mouseBtn = 2;
                else if (k == "xbutton2") mouseBtn = 3;
                else { WF.Keys key; if (Enum.TryParse(part, true, out key)) hkVk = (uint)key; }
            }
            if (mouseBtn == 0 && hkVk == 0) mouseBtn = 1;
        }
        static string HotkeyThai(string s) { return (s ?? "").Replace("XButton1", "ปุ่มข้างเมาส์ (ถอยหลัง)").Replace("XButton2", "ปุ่มข้างเมาส์ (ไปหน้า)").Replace("MButton", "ปุ่มเมาส์กลาง"); }
        bool ModsMatch()
        {
            if ((hkMods & 7) == 0) return true;   // a bare mouse button works whatever else is held (Shift while walking, ...)
            bool c = Native.GetAsyncKeyState(0x11) < 0, a = Native.GetAsyncKeyState(0x12) < 0, sh = Native.GetAsyncKeyState(0x10) < 0;
            return c == ((hkMods & 2) != 0) && a == ((hkMods & 1) != 0) && sh == ((hkMods & 4) != 0);
        }
        IntPtr MouseProc(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var info = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(Native.MSLLHOOKSTRUCT));
                bool injected = (info.flags & 1) != 0;
                int id = w.ToInt32(); int x = (int)(info.mouseData >> 16);
                if (capturing && !injected)
                {
                    string b = id == 0x0207 ? "MButton" : id == 0x020B && x == 1 ? "XButton1" : id == 0x020B && x == 2 ? "XButton2" : null;
                    if (b != null)
                    {
                        string pre = (Native.GetAsyncKeyState(0x11) < 0 ? "Ctrl+" : "") + (Native.GetAsyncKeyState(0x12) < 0 ? "Alt+" : "") + (Native.GetAsyncKeyState(0x10) < 0 ? "Shift+" : "");
                        swallowUp = true; string name = pre + b;
                        Dispatcher.BeginInvoke(new Action(() => { if (floater != null) floater.KeyCaptured(name); }));
                        return new IntPtr(1);
                    }
                }
                bool down = mouseBtn == 1 ? id == 0x0207 : (id == 0x020B && x == mouseBtn - 1);
                bool up = mouseBtn == 1 ? id == 0x0208 : (id == 0x020C && x == mouseBtn - 1);
                if (!injected && down && ModsMatch())
                {
                    swallowUp = cfg.SwallowMouse;
                    Dispatcher.BeginInvoke(new Action(OnHotkey));
                    if (cfg.SwallowMouse) return new IntPtr(1);
                }
                if (!injected && up && swallowUp) { swallowUp = false; return new IntPtr(1); }
            }
            return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        // The mouse hook lives on its own thread. On the UI thread every mouse move waited while we drew the result,
        // and Windows quietly removes a hook that answers too slowly: the button then did nothing until the game
        // lost focus (17 Dec "กดแล้วนิ่ง").
        System.Threading.Thread hookThread; uint hookThreadId;
        bool StartMouseHook()
        {
            if (hookProc == null) hookProc = MouseProc;
            var ready = new System.Threading.ManualResetEvent(false); IntPtr made = IntPtr.Zero;
            var th = new System.Threading.Thread(() =>
            {
                hookThreadId = Native.GetCurrentThreadId();
                var hk = Native.SetWindowsHookEx(14, hookProc, Native.GetModuleHandle(null), 0);
                made = hk; ready.Set();
                if (hk == IntPtr.Zero) return;
                Native.MSG m; while (Native.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
                Native.UnhookWindowsHookEx(hk);
            });
            th.IsBackground = true; th.Name = "mouse hook"; th.Start();
            ready.WaitOne(2000);
            hookThread = th; mouseHook = made;
            return made != IntPtr.Zero;
        }
        void StopMouseHook()
        {
            if (hookThread != null) Native.PostThreadMessage(hookThreadId, 0x0012, IntPtr.Zero, IntPtr.Zero);   // WM_QUIT
            hookThread = null; mouseHook = IntPtr.Zero;
        }
        // ---------- setting the key from the price strip: the next mouse button (hook) or key (the strip's window) ----------
        volatile bool capturing; bool capHook;
        void BeginCapture()
        {
            Unregister(); capturing = true;
            capHook = StartMouseHook();
        }
        void EndCapture(string key)
        {
            if (!capturing) return;
            capturing = false;
            if (capHook) StopMouseHook(); capHook = false;
            if (string.IsNullOrEmpty(key)) return;
            cfg.Hotkey = key; ParseHotkey(key);
            try
            {
                var f = System.IO.Path.Combine(dir, "config.json");
                string j = File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8) : "{\r\n}";
                var rx = new System.Text.RegularExpressions.Regex("\"Hotkey\"\\s*:\\s*\"[^\"]*\"");
                j = rx.IsMatch(j) ? rx.Replace(j, "\"Hotkey\": \"" + key + "\"", 1) : j.Replace("{", "{\r\n  \"Hotkey\": \"" + key + "\",");
                File.WriteAllText(f, j, new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Write("save hotkey: " + ex.Message); }
            tray.Text = "ตัวคัดไอเทม POE2 (" + HotkeyThai(cfg.Hotkey) + ")";
            if (howTo != null) howTo.Text = "วิธีใช้: ชี้ของในเกมแล้วกด " + HotkeyThai(cfg.Hotkey);
            Log.Write("hotkey set: " + key);
        }
        void Register()
        {
            if (registered || capturing) return;
            if (mouseBtn > 0) registered = StartMouseHook();
            else registered = Native.RegisterHotKey(msg.Handle, HotkeyId, hkMods, hkVk);
        }
        void Unregister()
        {
            if (!registered) return;
            if (mouseBtn > 0) StopMouseHook();
            else Native.UnregisterHotKey(msg.Handle, HotkeyId);
            registered = false; swallowUp = false;
        }
        IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled)
        {
            if (m == 0x0312 && w.ToInt32() == HotkeyId) { handled = true; OnHotkey(); }
            return IntPtr.Zero;
        }
        bool GameInFront()
        {
            uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            if (pid == lastPid) return lastIsGame;
            lastPid = pid; lastIsGame = false;
            try { var name = Process.GetProcessById((int)pid).ProcessName; lastIsGame = GameProcs.Any(g => string.Equals(g, name, StringComparison.OrdinalIgnoreCase)); } catch { }
            return lastIsGame;
        }
        // 18 Dec the Vaal Orb showed only while the game (or one of our own windows) was in front; owner 19 Dec: "ไม่ต้องซ่อน เวลาพับจอเกม" -> it always shows
        // (the scan key still works only with the game in front)
        readonly int myPid = Process.GetCurrentProcess().Id; DateTime orbSeen = DateTime.Now, gameSeen = DateTime.Now; int tickN; bool orbHidden;
        void Tick()
        {
            bool game = GameInFront();
            if (game) Register(); else Unregister();
            if (game || lastPid == myPid) orbSeen = DateTime.Now;
            const bool hide = false;
            if (floater != null && hide != orbHidden) { orbHidden = hide; if (hide) floater.Hide(); else floater.Show(); Pics.SetVisible(!hide); }   // the pictures go with it
            if (WithGame && ++tickN % 30 == 0)   // every 3 s: started by the game watch = close 10 s after the game has gone
            {
                if (game || GameRunning()) gameSeen = DateTime.Now;
                else if ((DateTime.Now - gameSeen).TotalSeconds > 10) { Log.Write("game closed: program closes too"); Quit(); return; }
            }
            if (!showing) return;
            Native.POINT c; Native.GetCursorPos(out c);
            double dx = c.X - anchor.X, dy = c.Y - anchor.Y;
            if (!game || Math.Sqrt(dx * dx + dy * dy) > cfg.HideMovePx || (DateTime.Now - shownAt).TotalSeconds > cfg.HideSeconds) HideOv();
        }
        void HideOv() { showing = false; seq++; ov.Park(); loader.Park(); if (pov != null) pov.Park(); }

        // ---------- capture the screen, then copy the item twice (Ctrl+Alt+C for tiers, Ctrl+C for the tooltip order) ----------
        DispatcherTimer copyTimer; uint copySeq; DateTime copyStart; int stage; string clipOld, adv, plain;
        SD.Bitmap shot; SD.Rectangle shotScreen; bool busy;
        // how long each part of a scan took (written to log.txt, 17 Dec) + the longest our window stood still meanwhile
        Stopwatch scanW = new Stopwatch(); long tCap, tCopy1, tCopy2; double stall; TimeSpan lastFrame; bool watchFrames;
        void FrameTick(object o, EventArgs e)
        {
            var t = ((RenderingEventArgs)e).RenderingTime;
            if (!busy) { watchFrames = false; CompositionTarget.Rendering -= FrameTick; return; }
            if (lastFrame != TimeSpan.Zero && t > lastFrame) stall = Math.Max(stall, (t - lastFrame).TotalMilliseconds);
            lastFrame = t;
        }
        Task<object> runesTask;   // a game page read off the same picture: "ชุดรูปอักขระ" (List<RuneReward>) or "ค้าเงินตรา" (ExchRead), 17 Dec

        static void SendCopy(bool advanced)
        {
            bool ctrlHeld = Native.GetAsyncKeyState(0x11) < 0;
            var k = new List<Native.INPUT>();
            if (!ctrlHeld) k.Add(Native.Key(0x11, false));
            if (advanced) k.Add(Native.Key(0x12, false));
            k.Add(Native.Key(0x43, false)); k.Add(Native.Key(0x43, true));
            if (advanced) k.Add(Native.Key(0x12, true));
            if (!ctrlHeld) k.Add(Native.Key(0x11, true));
            Native.Send(k.ToArray());
        }

        void OnHotkey()
        {
            if (busy || engine == null) return;
            busy = true;
            scanW.Restart(); tCap = tCopy1 = tCopy2 = 0; stall = 0; lastFrame = TimeSpan.Zero;
            if (!watchFrames) { watchFrames = true; CompositionTarget.Rendering += FrameTick; }
            Native.GetCursorPos(out anchor);
            bool wasShowing = showing;
            HideOv();
            // give the screen a moment to drop our previous overlay before taking the picture
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(wasShowing ? 60 : 1) };
            t.Tick += delegate { t.Stop(); CaptureAndCopy(); };
            t.Start();
        }

        void CaptureAndCopy()
        {
            try
            {
                shotScreen = WF.Screen.FromPoint(new SD.Point(anchor.X, anchor.Y)).Bounds;
                if (shot != null) shot.Dispose();
                shot = new SD.Bitmap(shotScreen.Width, shotScreen.Height, SD.Imaging.PixelFormat.Format32bppArgb);
                using (var g = SD.Graphics.FromImage(shot)) g.CopyFromScreen(shotScreen.Left, shotScreen.Top, 0, 0, shotScreen.Size);
            }
            catch (Exception ex) { Log.Write("capture: " + ex.Message); if (shot != null) shot.Dispose(); shot = null; }
            tCap = scanW.ElapsedMilliseconds;
            StartLoader();
            runesTask = null;
            if (shot != null && floater != null)
            {
                try
                {
                    int stride; var px = Pixels(shot, out stride); int w = shot.Width, h = shot.Height;
                    var cur = new SD.Point(anchor.X - shotScreen.Left, anchor.Y - shotScreen.Top);
                    runesTask = Task.Factory.StartNew(() =>
                    {
                        var sb = new StringBuilder(); List<RuneReward> r = null; ExchRead x = null;
                        try { r = Runes.Read(px, stride, w, h, cur, sb); } catch (Exception ex) { Log.Write("runes: " + ex.Message); }
                        if (r != null)
                        {
                            Log.Write("runes page: " + string.Join(", ", r.Select(z => z.Q + "x " + z.En + (z.New ? " (new set)" : ""))));
                            if (cfg.SaveDebug) SaveRunes(px, stride, w, h, cur, sb, "runes");
                            if (r.Any(z => z.New)) SaveNewRunes(px, stride, w, h, r);   // owner 19 Dec: a set not in the book -> tell me, every time
                            return (object)r;
                        }
                        try { x = Exch.Read(px, stride, w, h, sb); } catch (Exception ex) { Log.Write("exchange: " + ex.Message); }
                        if (x != null) { Log.Write("exchange page: " + x.Want + " / " + x.Have + " " + x.Rate); if (cfg.SaveDebug) SaveRunes(px, stride, w, h, cur, sb, "exchange"); }
                        return (object)x;
                    });
                }
                catch (Exception ex) { Log.Write("runes start: " + ex.Message); }
            }
            clipOld = null;
            try { clipOld = Native.ClipText(); } catch { }
            // plain Ctrl+C first (the tooltip's own line order), then Ctrl+Alt+C for the tiers: doing Alt first
            // left the game in its Alt view, so the "plain" copy came back as the advanced text again
            adv = plain = null; stage = 1; hoverIt = null;
            copySeq = Native.GetClipboardSequenceNumber(); copyStart = DateTime.Now;
            SendCopy(false);
            if (copyTimer == null) { copyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) }; copyTimer.Tick += delegate { CopyTick(); }; }
            copyTimer.Start();
        }

        void CopyTick()
        {
            var ms = (DateTime.Now - copyStart).TotalMilliseconds;
            var now = Native.GetClipboardSequenceNumber();
            if (now != copySeq)
            {
                copySeq = now;
                string t = null;
                try { t = Native.ClipText(); } catch { }
                if (t == null) { copySeq = now - 1; return; }   // the game still holds it: ask again next tick
                if (t != null && Engine.LooksLikeItem(t))
                {
                    // something the currency exchange trades (24 Dec): its name is enough, no second copy for tiers
                    if (stage == 1 && floater != null && (hoverIt = pdata.FromCopy(t, out hoverQ)) != null) { adv = t; Done(); return; }
                    if (stage == 1)
                    {
                        if (Engine.HasTiers(t)) { adv = t; Done(); return; }   // the game still showed the Alt view: tiers are enough
                        plain = t; stage = 2; copyStart = DateTime.Now; tCopy1 = scanW.ElapsedMilliseconds;
                        SendCopy(true);
                        return;
                    }
                    adv = t; Done(); return;
                }
            }
            if (stage == 1 && ms > 700)
            {
                copyTimer.Stop(); Restore();
                var rt = runesTask; int my = seq;
                Action fail = () => { busy = false; loader.Park(); ShowNote("ชี้ที่ของแล้วกดใหม่"); Log.Write("copy failed"); };
                if (rt == null) { fail(); return; }
                rt.ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (t.Status == TaskStatus.RanToCompletion && t.Result != null) { busy = false; loader.Park(); if (my == seq) ShowPage(t.Result); }
                    else fail();
                })));
            }
            else if (stage == 2 && ms > 700) { adv = plain; Done(); }   // no tiers: Judge says so
        }

        // the Simplifying Ratios page's button (owner 19 Dec): read the ค้าเงินตรา window off the screen the strip is on, as the scan key does
        void ScanExchangeNow()
        {
            if (busy) return;
            SD.Rectangle scr; SD.Bitmap bmp = null;
            try
            {
                var at = new SD.Point((int)((floater.Left + 20) * Pics.Scale(floater)), (int)((floater.Top + 20) * Pics.Scale(floater)));
                scr = WF.Screen.FromPoint(at).Bounds;
                bmp = new SD.Bitmap(scr.Width, scr.Height, SD.Imaging.PixelFormat.Format32bppArgb);
                using (var g = SD.Graphics.FromImage(bmp)) g.CopyFromScreen(scr.Left, scr.Top, 0, 0, scr.Size);
            }
            catch (Exception ex) { Log.Write("exchange scan: " + ex.Message); if (bmp != null) bmp.Dispose(); return; }
            int stride; var px = Pixels(bmp, out stride); int w = bmp.Width, h = bmp.Height; bmp.Dispose();
            busy = true;
            Task.Factory.StartNew(() =>
            {
                ExchRead x = null; var sb = new StringBuilder();
                try { x = Exch.Read(px, stride, w, h, sb); } catch (Exception ex) { Log.Write("exchange: " + ex.Message); }
                return x;
            }).ContinueWith(t =>
            {
                busy = false;
                var x = t.Status == TaskStatus.RanToCompletion ? t.Result : null;
                if (x == null) { ShowNote("ไม่เจอหน้าค้าเงินตราบนจอ · เปิดหน้านั้นในเกมก่อนแล้วกดใหม่"); Log.Write("exchange scan: no window"); return; }
                Log.Write("exchange page (button): " + x.Want + " / " + x.Have + " " + x.Rate);
                ShowPage(x);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }
        void ShowPage(object o)
        {
            if (o is List<RuneReward>) { floater.ShowRunes((List<RuneReward>)o); return; }
            var x = o as ExchRead; if (x == null) return;
            var said = floater.ShowGameRate(x);
            if (said == null) { ShowNote("อ่านชื่อเงินตราในหน้าค้าเงินตราไม่ออก"); Log.Write("exchange: names not found"); }
            else Log.Write("game rate: " + said);
        }
        void Restore()
        {
            if (clipOld != null) { var old = clipOld; Task.Run(() => { try { Native.ClipSet(old); } catch { } }); }
            // make sure the game lets go of Alt (it kept showing its Alt view after the copy)
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            t.Tick += delegate { t.Stop(); if (Native.GetAsyncKeyState(0x12) >= 0) Native.Send(Native.Key(0x12, true)); };
            t.Start();
        }

        void Done()
        {
            copyTimer.Stop(); Restore();
            string a = adv, p = plain; var bmp = shot; shot = null; var scr = shotScreen;
            var cur = new SD.Point(anchor.X - scr.Left, anchor.Y - scr.Top);
            int my = ++seq; var rt = runesTask; tCopy2 = scanW.ElapsedMilliseconds;
            var hov = hoverIt; int hovQ = hoverQ;
            Task.Factory.StartNew(() =>
            {
                // judge right away, while the page check (ชุดรูปอักขระ / ค้าเงินตรา) may still be running (17 Dec: was one after the other)
                var sb = new StringBuilder();
                Result r = null; Layout lay = null;
                try
                {
                    if (hov == null) r = engine.Judge(a, p);
                    if (r != null && r.Message == null && bmp != null) lay = Order.Pick(r, Detect.FindAll(bmp, cur, r.Lines.Count, sb), sb);
                }
                catch (Exception ex) { Log.Write("judge: " + ex); }
                long tJudge = scanW.ElapsedMilliseconds;
                // on the "ชุดรูปอักขระ" page: fill the price strip instead of what the game copied
                object rr = null;
                try { if (rt != null && rt.Wait(2500)) rr = rt.Result; } catch { }
                long tPage = scanW.ElapsedMilliseconds;
                // the ค้าเงินตรา window is open but the mouse is on something outside it (bag / stash): that thing wins (24 Dec)
                if (hov != null && rr is ExchRead && !((ExchRead)rr).Box.Contains(cur)) rr = null;
                if (rr != null)
                {
                    if (bmp != null) bmp.Dispose();
                    Dispatcher.BeginInvoke(new Action(() => { busy = false; loader.Park(); if (my == seq) ShowPage(rr); }));
                    return;
                }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false; loader.Park();
                    if (my != seq) return;
                    if (hov != null) { ShowHover(hov, hovQ); Log.Write("hover: " + hovQ + "x " + hov.Name + " · scan ms: copy " + tCopy2 + ", page check " + tPage + ", shown " + scanW.ElapsedMilliseconds); return; }
                    floater.ModItem(a);   // Item Mods: the kind and the mods of this item
                    Rect under = Rect.Empty; double uk = 1;
                    if (r == null) ShowNote("อ่านของชิ้นนี้ไม่ได้");
                    else if (r.Message != null) under = ShowNote(r.Message);
                    else under = ShowResult(r, lay, scr, out uk);
                    // the market price (owner 18 Dec): only for what may be worth selling — CHECK / VALUABLE and uniques
                    // (the trade site allows ~15 searches a minute; going over locks this PC out of it for minutes)
                    bool unique = System.Text.RegularExpressions.Regex.IsMatch(a ?? "", @"^(?:Rarity|ความหายาก):\s*(?:Unique|ยูนิค|ยูนีค)", System.Text.RegularExpressions.RegexOptions.Multiline);
                    if (r != null && !under.IsEmpty && ((r.Message == null && (r.Verdict == Verdict.Check || r.Verdict == Verdict.Valuable)) || (r.Message != null && unique)))
                        StartPrice(a, r, under, uk);
                    Log.Write("scan ms: picture " + tCap + ", copy " + tCopy1 + "/" + tCopy2 + ", judge " + tJudge + ", page check " + tPage + ", shown " + scanW.ElapsedMilliseconds + ", window still " + (int)stall);
                }), DispatcherPriority.Send);
                // the debug files after the result is up, at low priority (17 Dec: ~135 ms of PNG used to come first)
                try { System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.BelowNormal; if (cfg.SaveDebug) SaveDebug(a, p, bmp, r, lay, sb); }
                finally { System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.Normal; if (bmp != null) bmp.Dispose(); }
            });
        }

        // find the item-name bar on our own copy of the picture while the game copies the text, then light it up
        // loading = the ripple around the mouse (owner 17 Dec; before: a bar on the item's header, found from the picture)
        void StartLoader()
        {
            var rp = new Ripple(cfg.Animations);
            loader.ShowAt(rp.Root, anchor.X - (int)(Ripple.W / 2), anchor.Y - (int)(Ripple.H / 2), Ripple.W, Ripple.H);
        }

        // returns where the market price line goes (screen px: left, top, width)
        Rect ShowResult(Result r, Layout lay, SD.Rectangle scr, out double k)
        {
            Rect area; Canvas cv; Rect under; k = 1;
            if (lay != null)
            {
                cv = Scene.Build(r, lay, new SD.Rectangle(0, 0, scr.Width, scr.Height), cfg.Animations, out area);
                ov.ShowAt(cv, scr.Left + (int)Math.Round(area.X), scr.Top + (int)Math.Round(area.Y), area.Width, area.Height);
                under = new Rect(scr.Left + Scene.Under.X, scr.Top + Scene.Under.Y, Scene.Under.Width, 0); k = Scene.UnderK;
            }
            else
            {
                cv = Scene.Panel(r, cfg.Animations, out area);
                int x = anchor.X + 24, y = anchor.Y - (int)(area.Height / 2);
                if (x + area.Width > scr.Right) x = anchor.X - 24 - (int)area.Width;
                y = Math.Max(scr.Top, Math.Min(y, scr.Bottom - (int)area.Height));
                ov.ShowAt(cv, x, y, area.Width, area.Height);
                under = new Rect(x, y + area.Height + 2, Math.Max(area.Width, 360), 0);
            }
            showing = true; shownAt = DateTime.Now;
            return under;
        }

        // ---------- the market price line (owner 18 Dec, design 5 + the ages of design 6):
        // "ราคาตลาด  10 [Ex] · 2 ชม. | 3 [Chaos] · 1 ชม. | 1 [Div] · 1 ชม.   เทียบ 9 ชิ้น · Standard" ----------
        void StartPrice(string adv, Result r, Rect under, double k)
        {
            int my = seq;
            ShowPriceLine(null, "กำลังค้นราคาตลาด…", under, k);
            var keys = r.Message == null ? r.Lines.Where(l => l.Key).Select(l => l.Text).ToList() : new List<string>();
            Task.Run(() =>
            {
                Market.PriceResult pr = null; string err = null;
                try
                {
                    trade.LoadStatic();
                    var it = Market.Parser.Parse((adv ?? "").Replace("\uFEFF", ""), trade.Stats, trade.Bases, trade.Statics);
                    if (it == null) err = "อ่านของชิ้นนี้ไปค้นราคาไม่ได้";
                    else { Market.Keys.Mark(it, keys); pr = trade.Check(it); }
                }
                catch (Exception ex) { err = "ค้นราคาไม่ได้"; Log.Write("market: " + ex.Message); }
                if (pr != null) Log.Write("market: " + (pr.Error ?? (pr.Cheapest.Count + " listings of " + pr.Similar)) + " · " + pr.Url);
                Dispatcher.BeginInvoke(new Action(() => { if (my == seq && showing) ShowPriceLine(pr, err, under, k); }));
            });
        }
        static string Age(DateTime at)
        {
            if (at == DateTime.MinValue) return "";
            var d = DateTime.UtcNow - at;
            return d.TotalMinutes < 60 ? Math.Max(1, (int)d.TotalMinutes) + " นาที" : d.TotalHours < 48 ? (int)d.TotalHours + " ชม." : (int)d.TotalDays + " วัน";
        }
        void ShowPriceLine(Market.PriceResult pr, string text, Rect under, double k)
        {
            var b = PriceLine(pr, text, under.Width, k, pdata, trade.League, Dispatcher);
            b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var scr = WF.Screen.FromPoint(new SD.Point((int)under.X + 5, (int)under.Y)).Bounds;
            int y = (int)under.Y; if (y + b.DesiredSize.Height > scr.Bottom) y = scr.Bottom - (int)Math.Ceiling(b.DesiredSize.Height);
            int xx = (int)Math.Max(scr.Left, Math.Min(under.X, scr.Right - b.DesiredSize.Width));
            pov.ShowAt(b, xx, y, b.DesiredSize.Width, b.DesiredSize.Height);
        }
        static Border PriceLine(Market.PriceResult pr, string text, double width, double k, PriceData pdata, string league, Dispatcher ui)
        {
            k = Math.Max(0.8, Math.Min(2, k));
            Func<string, double, string, TextBlock> T = (s, fs, c) => new TextBlock { Text = s, FontSize = fs * k, Foreground = Look.B(c), FontFamily = Look.Ui, VerticalAlignment = VerticalAlignment.Center };
            var wp = new WrapPanel { Width = Math.Max(width, 300 * k) - 24 * k };
            var lab = T("ราคาตลาด", 13, "#EFCF6A"); lab.FontWeight = FontWeights.SemiBold; lab.Margin = new Thickness(0, 0, 12 * k, 0); wp.Children.Add(lab);
            string err = text ?? (pr == null ? "ค้นราคาไม่ได้" : pr.Error);
            if (err != null || pr.Cheapest.Count == 0) wp.Children.Add(T(err ?? "ยังไม่มีคนขายของคล้ายกัน", 13.5, text != null && pr == null && text.EndsWith("…") ? "#C9C2B8" : "#E8A060"));
            else
            {
                var show = pr.Cheapest.Take(5).ToList();
                for (int i = 0; i < show.Count; i++)
                {
                    var x = show[i];
                    var one = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
                    if (i > 0) { var sep = T("|", 14, "#5A5F6A"); sep.Margin = new Thickness(9 * k, 0, 9 * k, 0); one.Children.Add(sep); }
                    var amt = T(Market.Trade.Num(x.Amount), 15, "#FFFFFF"); amt.FontWeight = FontWeights.Bold; one.Children.Add(amt);
                    PxItem cur = pdata != null ? pdata.Any(x.Cur) : null;
                    if (cur != null) { var im = pdata.Img(cur, 22 * k, ui); im.Margin = new Thickness(3 * k, 0, 2 * k, 0); im.VerticalAlignment = VerticalAlignment.Center; one.Children.Add(im); }
                    else { var cn = T(" " + x.Cur + " ", 13, "#E8D9A8"); one.Children.Add(cn); }
                    var age = Age(x.At); if (age.Length > 0) one.Children.Add(T("· " + age, 12.5, "#9A8F86"));
                    wp.Children.Add(one);
                }
                var note = T("เทียบ " + (pr.Similar >= 10000 ? "10,000+" : pr.Similar.ToString("#,0")) + " ชิ้น · " + league, 12, "#9A8F86"); note.Margin = new Thickness(12 * k, 0, 0, 0); wp.Children.Add(note);
                if (pr.Similar < 3) { var few = T("ข้อมูลน้อย ไม่แน่นอน", 12, "#E8A060"); few.Margin = new Thickness(10 * k, 0, 0, 0); wp.Children.Add(few); }
            }
            var b = new Border { Background = Look.B("#F00B0B0D"), BorderBrush = Look.B("#FFEFCF6A"), BorderThickness = new Thickness(0, 2 * k, 0, 0), Padding = new Thickness(12 * k, 6 * k, 12 * k, 7 * k), Child = wp };
            TextOptions.SetTextFormattingMode(b, TextFormattingMode.Display);
            return b;
        }

        // the price of the thing under the mouse (only what the currency exchange trades, owner 24 Dec): a card beside the mouse
        PxItem hoverIt; int hoverQ = 1;
        void ShowHover(PxItem it, int qty)
        {
            int my = seq;
            floater.Maybe();   // prices older than 30 min: fetch new ones, the card redraws when they are in
            PutHover(it, qty); showing = true; shownAt = DateTime.Now;
            floater.PricesNew = () => { if (my == seq && showing) PutHover(pdata.Any(it.Id) ?? it, qty); };
        }
        void PutHover(PxItem it, int qty)
        {
            var b = floater.HoverCard(it, qty);
            b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var at = HoverAt(new SD.Point(anchor.X, anchor.Y), shotScreen, b.DesiredSize);
            ov.ShowAt(b, at.X, at.Y, b.DesiredSize.Width, b.DesiredSize.Height);
        }
        // below-right of the mouse; at the right / bottom edge of the screen (the bag) it flips to the other side
        static SD.Point HoverAt(SD.Point m, SD.Rectangle scr, Size s)
        {
            int w = (int)Math.Ceiling(s.Width), h = (int)Math.Ceiling(s.Height), x = m.X + 24, y = m.Y + 24;
            if (x + w > scr.Right) x = m.X - 24 - w;
            if (y + h > scr.Bottom) y = m.Y - 24 - h;
            return new SD.Point(Math.Max(scr.Left, x), Math.Max(scr.Top, y));
        }

        Rect ShowNote(string text)
        {
            var b = new Painter(new Canvas(), 1, false).Note(text);
            b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            ov.ShowAt(b, anchor.X + 18, anchor.Y + 18, b.DesiredSize.Width, b.DesiredSize.Height);
            showing = true; shownAt = DateTime.Now;
            return new Rect(anchor.X + 18, anchor.Y + 18 + b.DesiredSize.Height + 2, Math.Max(b.DesiredSize.Width, 360), 0);
        }

        // keeps the last few captures + copies so the tooltip finder can be checked against real screens
        // the "ชุดรูปอักขระ" screen as read (debug\<time>-runes.png + .txt): to see what the game showed
        // a set whose rune icons are not in the book (data\runebook.json): the left part of the screen goes to runes-new\ (to send to Claude,
        // who adds it to test\runes\book), with what the text read
        static void SaveNewRunes(byte[] px, int stride, int w, int h, List<RuneReward> r)
        {
            try
            {
                var d = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runes-new"); Directory.CreateDirectory(d);
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss"); int cw = Math.Min(w, Math.Max(700, w * 40 / 100));
                using (var bmp = new SD.Bitmap(cw, h, SD.Imaging.PixelFormat.Format32bppRgb))
                {
                    var bd = bmp.LockBits(new SD.Rectangle(0, 0, cw, h), SD.Imaging.ImageLockMode.WriteOnly, SD.Imaging.PixelFormat.Format32bppRgb);
                    for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * stride, bd.Scan0 + y * bd.Stride, cw * 4);
                    bmp.UnlockBits(bd);
                    bmp.Save(System.IO.Path.Combine(d, stamp + ".png"), ImageFormat.Png);
                }
                File.WriteAllText(System.IO.Path.Combine(d, stamp + ".txt"), string.Join("\r\n", r.Select(z => (z.New ? "NEW  " : "     ") + z.Q + "x " + z.En + " / " + z.Th)), Encoding.UTF8);
                // keep the folder small: the newest 60 pictures
                foreach (var old in new DirectoryInfo(d).GetFiles("*.png").OrderByDescending(f => f.Name).Skip(60)) { old.Delete(); var t = System.IO.Path.ChangeExtension(old.FullName, ".txt"); if (File.Exists(t)) File.Delete(t); }
            }
            catch (Exception ex) { Log.Write("runes-new: " + ex.Message); }
        }
        static void SaveRunes(byte[] px, int stride, int w, int h, SD.Point cur, StringBuilder sb, string kind)
        {
            try
            {
                var d = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug"); Directory.CreateDirectory(d);
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                using (var bmp = new SD.Bitmap(w, h, SD.Imaging.PixelFormat.Format32bppRgb))
                {
                    var bd = bmp.LockBits(new SD.Rectangle(0, 0, w, h), SD.Imaging.ImageLockMode.WriteOnly, SD.Imaging.PixelFormat.Format32bppRgb);
                    for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * stride, bd.Scan0 + y * bd.Stride, w * 4);
                    bmp.UnlockBits(bd);
                    bmp.Save(System.IO.Path.Combine(d, stamp + "-" + kind + ".png"), ImageFormat.Png);
                }
                File.WriteAllText(System.IO.Path.Combine(d, stamp + "-" + kind + ".txt"), "cursor " + cur.X + " " + cur.Y + "\r\n" + sb, Encoding.UTF8);
            }
            catch (Exception ex) { Log.Write("runes save: " + ex.Message); }
        }
        void SaveDebug(string a, string p, SD.Bitmap bmp, Result r, Layout lay, StringBuilder sb)
        {
            try
            {
                var d = System.IO.Path.Combine(dir, "debug"); Directory.CreateDirectory(d);
                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.WriteAllText(System.IO.Path.Combine(d, stamp + "-adv.txt"), a ?? "", Encoding.UTF8);
                File.WriteAllText(System.IO.Path.Combine(d, stamp + "-plain.txt"), p ?? "", Encoding.UTF8);
                var info = new StringBuilder();
                info.AppendLine(r == null ? "no result" : Engine.Describe(r));
                info.Append(sb);
                info.AppendLine(lay == null ? "tooltip: not found" : "tooltip: x " + lay.Left + ".." + lay.Right + " header " + lay.HeaderTop + ".." + lay.HeaderBottom + " lines " + string.Join(", ", lay.Lines.Select(l => (int)l.Y + "[" + l.X0 + "-" + l.X1 + "]")));
                File.WriteAllText(System.IO.Path.Combine(d, stamp + "-info.txt"), info.ToString(), Encoding.UTF8);
                if (bmp != null)
                {
                    bmp.Save(System.IO.Path.Combine(d, stamp + "-screen.png"), ImageFormat.Png);   // png: jpg blurred thin frame lines away in tests
                }
                foreach (var f in new DirectoryInfo(d).GetFiles().OrderByDescending(x => x.Name).Skip(4 * 15)) f.Delete();
            }
            catch (Exception ex) { Log.Write("debug save: " + ex.Message); }
        }
    }
}
