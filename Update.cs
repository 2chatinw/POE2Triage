// Auto-update for friends' copies (24 Dec, owner: "ทุกครั้งที่เพื่อนเปิด ให้อัปเดตตามที่ฉันพัฒนาใหม่", chose: silent, no question).
// Every start asks the latest GitHub release for update.txt (3 lines: version, SHA256 and size of POE2Triage.zip). Newer than this
// exe = download the zip, check it, swap the files, start the new one. Anything that goes wrong = the copy already here opens.
// Compiled into BOTH the program and the one-file launcher (setup\Portable.cs), so a broken release can still be fixed by the next.
// The version lives in the exe (build.ps1 -Version, only release builds have one). No version = the owner's own build or a build
// from source: never touched.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Poe2Triage
{
    static class Update
    {
#if LOCALTEST   // test builds only: another server, another mutex, no window on the screen (test\update\run.ps1)
        static readonly string Base = Environment.GetEnvironmentVariable("POE2T_BASE");
        public const string AppMutex = "Local\\POE2Triage_Mutex_LT";
#else
        const string Base = "https://github.com/2chatinw/POE2Triage/releases/";
        public const string AppMutex = "Local\\POE2Triage_Mutex";
#endif
        const string ExeName = "POE2Triage.exe";
        const int CheckMs = 6000, DownloadMs = 120000;   // no net = 6 s at most, a very slow net = 2 min, then the old copy opens
        static readonly string[] Keep = { "config.json", "price.json", "slots-custom.json" };   // the friend's own settings

        public static Version VersionOf(string exe)
        {
            try { var v = FileVersionInfo.GetVersionInfo(exe); return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart); }
            catch { return new Version(0, 0, 0, 0); }
        }
        public static Version Parse(string s)
        {
            s = (s ?? "").Trim();
            if (!Regex.IsMatch(s, @"^\d{4}\.\d{1,2}\.\d{1,2}(\.\d{1,3})?$")) return null;
            var p = s.Split('.').Select(int.Parse).ToArray();
            return new Version(p[0], p[1], p[2], p.Length > 3 ? p[3] : 0);
        }

        // the program was just replaced or handed over (--fresh): wait for the copy that started us to let go
        public static bool Take(Mutex m) { try { return m.WaitOne(15000); } catch (AbandonedMutexException) { return true; } }

        // true = a newer version is in place in dir (start it again). Never throws. The caller holds AppMutex.
        public static bool Run(string dir, Action<string> log)
        {
            string zip = null;
            try
            {
                var have = VersionOf(Path.Combine(dir, ExeName));
                if (have.Major < 2000) return false;
                CleanUp(dir);
                string info = null; var t = Task.Run(() => { using (var ms = new MemoryStream()) { Get(Base + "latest/download/update.txt", ms, 4096, CheckMs, null); info = System.Text.Encoding.ASCII.GetString(ms.ToArray()); } });
                if (!t.Wait(CheckMs)) { log("update: no answer, skipped"); return false; }
                var l = info.Split('\n').Select(x => x.Trim()).ToArray();
                var want = Parse(l[0]); long size;
                if (want == null || l.Length < 3 || !Regex.IsMatch(l[1], "^[0-9A-Fa-f]{64}$") || !long.TryParse(l[2], out size) || size <= 0 || size > 200L * 1024 * 1024) { log("update: update.txt not understood"); return false; }
                if (want <= have) { log("update: " + have + " is the latest"); return false; }

                log("update: " + have + " -> " + want);
                var box = Path.Combine(dir, "update"); Directory.CreateDirectory(box);   // no right to write here = stop before the download
                zip = Path.Combine(box, Guid.NewGuid().ToString("N") + ".zip");
                using (var ui = new Splash("กำลังอัปเดต POE2Triage " + l[0]))
                {
                    using (var f = File.Create(zip)) Get(Base + "download/v" + l[0] + "/POE2Triage.zip", f, size, DownloadMs, n => ui.Set((double)n / size));
                    if (new FileInfo(zip).Length != size || !Hash(zip).Equals(l[1], StringComparison.OrdinalIgnoreCase)) { log("update: the download is damaged, not used"); return false; }
                    ui.Set(1);
                    using (var f = File.OpenRead(zip)) Install(f, dir, want);
                }
                log("update: " + want + " in place"); return true;
            }
            catch (Exception ex) { var e = ex is AggregateException ? ex.GetBaseException() : ex; log("update: " + e.GetType().Name + " " + e.Message); return false; }
            finally { if (zip != null) CleanUp(dir); }
        }

        static void Get(string url, Stream to, long max, int ms, Action<long> progress)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var clock = Stopwatch.StartNew();
            var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "POE2Triage"; q.Timeout = Math.Min(ms, 20000); q.ReadWriteTimeout = Math.Min(ms, 20000);
            q.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using (var a = q.GetResponse()) using (var s = a.GetResponseStream())
            {
#if !LOCALTEST
                if (a.ResponseUri.Scheme != Uri.UriSchemeHttps) throw new IOException("not https");
#endif
                var b = new byte[65536]; long n = 0; int k;
                while ((k = s.Read(b, 0, b.Length)) > 0)
                {
                    n += k; if (n > max) throw new IOException("bigger than expected");
                    if (clock.ElapsedMilliseconds > ms) throw new TimeoutException("too slow, next time");
                    to.Write(b, 0, k); if (progress != null) progress(n);
                }
            }
        }

        static string Hash(string f) { using (var s = File.OpenRead(f)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", ""); }

        // Unpacks beside the program first, then swaps file by file (the exe last). A file in use — the game watcher runs from the same
        // exe — can still be renamed away. One failure = every file goes back.
        public static void Install(Stream zip, string dir, Version expect)
        {
            dir = Path.GetFullPath(dir).TrimEnd('\\');
            string work = Path.Combine(dir, "update", Guid.NewGuid().ToString("N")), fresh = Path.Combine(work, "new"), old = Path.Combine(work, "old");
            Directory.CreateDirectory(fresh);
            var names = new List<string>();
            using (var z = new ZipArchive(zip, ZipArchiveMode.Read, true))
                foreach (var e in z.Entries)
                {
                    var name = e.FullName.Replace('/', '\\');
                    if (name.StartsWith("POE2Triage\\", StringComparison.OrdinalIgnoreCase)) name = name.Substring(11);
                    if (name.Length == 0 || name.EndsWith("\\")) continue;
                    var path = Path.GetFullPath(Path.Combine(fresh, name));
                    if (!path.StartsWith(fresh + "\\", StringComparison.OrdinalIgnoreCase)) throw new IOException("bad name in the zip");
                    if (Keep.Contains(name, StringComparer.OrdinalIgnoreCase) && File.Exists(Path.Combine(dir, name))) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (var src = e.Open()) using (var dst = File.Create(path)) src.CopyTo(dst);
                    names.Add(name);
                }
            if (VersionOf(Path.Combine(fresh, ExeName)) != expect) throw new IOException("the zip holds another version");

            var done = new List<string>();
            try
            {
                foreach (var name in names.OrderBy(n => n.Equals(ExeName, StringComparison.OrdinalIgnoreCase) ? 1 : 0))
                {
                    string to = Path.Combine(dir, name), back = Path.Combine(old, name);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    if (File.Exists(to)) { Directory.CreateDirectory(Path.GetDirectoryName(back)); Move(to, back); }
                    done.Add(name);
                    Move(Path.Combine(fresh, name), to);
                }
            }
            catch
            {
                foreach (var name in Enumerable.Reverse(done))
                    try { string to = Path.Combine(dir, name), back = Path.Combine(old, name); if (File.Exists(to)) File.Delete(to); if (File.Exists(back)) Move(back, to); } catch { }
                throw;
            }
            CleanUp(dir);
        }
        static void Move(string a, string b)   // virus scanners hold a new file for a moment
        {
            for (int i = 0; ; i++) try { File.Move(a, b); return; } catch (IOException) { if (i == 10) throw; Thread.Sleep(200); }
        }
        // what is still in use (the watcher's old exe) stays until a later start
        static void CleanUp(string dir)
        {
            var box = Path.Combine(dir, "update"); if (!Directory.Exists(box)) return;
            foreach (var f in Directory.GetFiles(box, "*", SearchOption.AllDirectories)) try { File.Delete(f); } catch { }
            foreach (var d in Directory.GetDirectories(box, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length)) try { Directory.Delete(d); } catch { }
            try { Directory.Delete(box); } catch { }
        }
    }

    // the small "updating" line at the bottom of the screen; its own thread, never takes the keyboard from the game
    sealed class Splash : IDisposable
    {
        readonly Thread th; Box f; readonly ManualResetEvent up = new ManualResetEvent(false);
        public Splash(string text)
        {
            th = new Thread(() => { try { f = new Box(text); var h = f.Handle; up.Set(); Application.Run(f); } catch { up.Set(); } }) { IsBackground = true };
            th.SetApartmentState(ApartmentState.STA); th.Start(); up.WaitOne(3000);
        }
        public void Set(double v) { Post(() => f.Value = v); }
        public void Dispose() { Post(() => f.Close()); th.Join(1000); }
        void Post(Action a) { try { if (f != null && f.IsHandleCreated) f.BeginInvoke(a); } catch { } }

        public static void Snap(string text, double v, string png)   // test: the picture without showing it
        {
            using (var b = new Box(text) { Value = v }) using (var bmp = new Bitmap(b.Width, b.Height)) { var h = b.Handle; b.DrawToBitmap(bmp, new Rectangle(0, 0, b.Width, b.Height)); bmp.Save(png); }
        }

        sealed class Box : Form
        {
            readonly string text; readonly float k; double v;
            public double Value { get { return v; } set { v = Math.Max(0, Math.Min(1, value)); Invalidate(); } }
            public Box(string t)
            {
                text = t; using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
                AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; DoubleBuffered = true;
                BackColor = Color.FromArgb(0x16, 0x1A, 0x22); Size = new Size((int)(340 * k), (int)(56 * k));
                var a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Left + (a.Width - Width) / 2, a.Bottom - Height - (int)(60 * k));
#if LOCALTEST
                Left = -20000;
#endif
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80 | 0x8 | 0x20 | 0x80000; return c; } }   // no activate, tool window, topmost, click-through, layered
            protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Opacity = 0.95; }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using (var p = new Pen(Color.FromArgb(0x3A, 0x42, 0x52))) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
                using (var ft = new Font("Leelawadee UI", 13.5f * k, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    TextRenderer.DrawText(g, text, ft, new Rectangle((int)(14 * k), (int)(8 * k), Width - (int)(70 * k), (int)(26 * k)), Color.FromArgb(0xEA, 0xEC, 0xF0), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g, (int)(v * 100) + "%", ft, new Rectangle(Width - (int)(64 * k), (int)(8 * k), (int)(50 * k), (int)(26 * k)), Color.FromArgb(0xEF, 0xCF, 0x6A), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                }
                int x = (int)(14 * k), y = (int)(40 * k), w = Width - 2 * x, hh = Math.Max(3, (int)(4 * k));
                using (var b = new SolidBrush(Color.FromArgb(0x2C, 0x33, 0x40))) g.FillRectangle(b, x, y, w, hh);
                using (var b = new SolidBrush(Color.FromArgb(0xEF, 0xCF, 0x6A))) g.FillRectangle(b, x, y, (int)(w * v), hh);
            }
        }
    }
}
