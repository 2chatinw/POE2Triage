// Runes: read the game's "ชุดรูปอักขระ" page (Runeshape Combinations, Runes of Aldur league) off a screen picture.
// The page lists rewards as light parchment bars (~38 px tall at 1080p, ~47 px apart) with dark text right-aligned,
// e.g. "1x Orb of Transmutation ชั้นสูง" or "หินสกิลหยาบ". Windows has no Thai OCR here, so (like Order.cs) we draw
// every possible reward name (data\runeshape.json, from poe2db) and pick the one whose shape matches each bar's ink.
// Middle mouse on that page -> the price strip shows those rewards (17 Dec, owner chose "press the button").
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using SD = System.Drawing;

namespace Poe2Triage
{
    class RuneReward { public string En, Th; public int Q; public double Cost; public string Alt; public bool New; }   // Alt: a close second (Thai) when the read is unsure; New: its rune icons are not in the book (RuneIcons.cs)
    class RowNote { public int Y; public List<RuneTile> Tiles; public string Outcome = "-"; }   // --runes-book: each row's icons and what the text said

    // Windows' own text reader (English only on this PC): reads "1x Orb of Transmutation" off the page, Thai comes out as junk
    static class Ocr
    {
        static Windows.Media.Ocr.OcrEngine eng; static bool tried;
        public static string Text(byte[] bgra, int w, int h)   // all lines, joined
        {
            try
            {
                if (!tried) { tried = true; eng = Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US")) ?? Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); }
                if (eng == null || w < 8 || h < 8) return "";
                // (no Windows SDK here, so no AsTask/AsBuffer helpers: the buffer comes from a Windows API, the result is polled)
                var buf = Windows.Security.Cryptography.CryptographicBuffer.CreateFromByteArray(bgra);
                var bmp = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(buf, Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, w, h, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied);
                var op = eng.RecognizeAsync(bmp); var until = DateTime.Now.AddSeconds(5);
                while (op.Status == Windows.Foundation.AsyncStatus.Started && DateTime.Now < until) System.Threading.Thread.Sleep(5);
                if (op.Status != Windows.Foundation.AsyncStatus.Completed) { op.Cancel(); return ""; }
                return string.Join(" ", op.GetResults().Lines.Select(l => l.Text));
            }
            catch (Exception ex) { Log.Write("ocr: " + ex.Message); return ""; }
        }
    }

    // Thai: Windows has no Thai reader here, Tesseract (free, installed 17 Dec) with tha.traineddata does
    static class Tess
    {
        static string exe; static bool looked; static string DataArg = "";
        public static string Exe
        {
            get
            {
                if (looked) return exe; looked = true;
                // first: the trimmed copy shipped next to the program (for friends, 17 Dec: tesseract\ + tessdata\tha, eng)
                foreach (var d in new[] { Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tesseract"), Environment.GetEnvironmentVariable("LOCALAPPDATA") + @"\Programs\Tesseract-OCR", @"C:\Program Files\Tesseract-OCR", @"C:\Program Files (x86)\Tesseract-OCR" })
                    if (File.Exists(Path.Combine(d, "tesseract.exe")) && File.Exists(Path.Combine(d, @"tessdata\tha.traineddata"))) { exe = Path.Combine(d, "tesseract.exe"); DataArg = "--tessdata-dir \"" + Path.Combine(d, "tessdata") + "\" "; break; }
                if (Environment.GetEnvironmentVariable("POE2T_NOTESS") == "1") exe = null;
                return exe;
            }
        }
        // one line of text: part of the screen, twice the size, on a light margin
        public static string Thai(byte[] px, int stride, int x0, int y0, int w, int h)
        {
            if (Exe == null || w < 4 || h < 4) return null;
            try
            {
                byte[] png;
                using (var src = new SD.Bitmap(w, h, SD.Imaging.PixelFormat.Format32bppArgb))
                {
                    var bd = src.LockBits(new SD.Rectangle(0, 0, w, h), SD.Imaging.ImageLockMode.WriteOnly, SD.Imaging.PixelFormat.Format32bppArgb);
                    for (int y = 0; y < h; y++)
                    {
                        var row = new byte[w * 4]; Array.Copy(px, (y0 + y) * stride + x0 * 4, row, 0, w * 4);
                        for (int i = 3; i < row.Length; i += 4) row[i] = 255;
                        System.Runtime.InteropServices.Marshal.Copy(row, 0, bd.Scan0 + y * bd.Stride, w * 4);
                    }
                    src.UnlockBits(bd);
                    using (var big = new SD.Bitmap(w * 2 + 32, h * 2 + 32))
                    using (var g = SD.Graphics.FromImage(big))
                    using (var ms = new MemoryStream())
                    {
                        g.Clear(SD.Color.FromArgb(195, 185, 170)); g.InterpolationMode = SD.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(src, new SD.Rectangle(16, 16, w * 2, h * 2), new SD.Rectangle(0, 0, w, h), SD.GraphicsUnit.Pixel);
                        big.Save(ms, SD.Imaging.ImageFormat.Png); png = ms.ToArray();
                    }
                }
                var si = new System.Diagnostics.ProcessStartInfo(Exe, "stdin stdout " + DataArg + "-l tha --psm 7")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
                using (var p = System.Diagnostics.Process.Start(si))
                {
                    var outTask = p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync();
                    p.StandardInput.BaseStream.Write(png, 0, png.Length); p.StandardInput.Close();
                    if (!p.WaitForExit(4000)) { try { p.Kill(); } catch { } return null; }
                    return outTask.Result.Trim();
                }
            }
            catch (Exception ex) { Log.Write("tesseract: " + ex.Message); return null; }
        }
        // part of the screen x3 as a PNG: invert = light text made dark on light; thr > 0 = only pixels brighter than thr, as black
        public static byte[] Png(byte[] px, int stride, int W, int H, SD.Rectangle r, bool invert, int thr)
        {
            r.Intersect(new SD.Rectangle(0, 0, W, H)); if (r.Width < 4 || r.Height < 4) return null;
            int k = 3, ow = r.Width * k + 40, oh = r.Height * k + 40;
            using (var src = new SD.Bitmap(r.Width, r.Height, SD.Imaging.PixelFormat.Format32bppArgb))
            using (var big = new SD.Bitmap(ow, oh, SD.Imaging.PixelFormat.Format32bppArgb))
            {
                var bd = src.LockBits(new SD.Rectangle(0, 0, r.Width, r.Height), SD.Imaging.ImageLockMode.WriteOnly, SD.Imaging.PixelFormat.Format32bppArgb);
                for (int y = 0; y < r.Height; y++)
                {
                    var row = new byte[r.Width * 4]; Array.Copy(px, (r.Y + y) * stride + r.X * 4, row, 0, row.Length);
                    for (int i = 0; i < row.Length; i += 4)
                    {
                        int l = (row[i + 2] * 30 + row[i + 1] * 59 + row[i] * 11) / 100;
                        int v = invert && thr <= 0 ? 255 - l : l;
                        row[i] = row[i + 1] = row[i + 2] = (byte)v; row[i + 3] = 255;
                    }
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, bd.Scan0 + y * bd.Stride, row.Length);
                }
                src.UnlockBits(bd);
                using (var g = SD.Graphics.FromImage(big))
                using (var ms = new MemoryStream())
                {
                    g.Clear(thr > 0 ? SD.Color.Black : SD.Color.White); g.InterpolationMode = SD.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = SD.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(src, new SD.Rectangle(20, 20, r.Width * k, r.Height * k), new SD.Rectangle(0, 0, r.Width, r.Height), SD.GraphicsUnit.Pixel);
                    if (thr > 0)   // the cut after the enlarging (smooth edges): brighter than thr = black ink, the rest white
                    {
                        var bb = big.LockBits(new SD.Rectangle(0, 0, ow, oh), SD.Imaging.ImageLockMode.ReadWrite, SD.Imaging.PixelFormat.Format32bppArgb);
                        var all = new byte[bb.Stride * oh]; System.Runtime.InteropServices.Marshal.Copy(bb.Scan0, all, 0, all.Length);
                        for (int i = 0; i < all.Length; i += 4) { byte v = all[i + 1] > thr ? (byte)0 : (byte)255; all[i] = all[i + 1] = all[i + 2] = v; all[i + 3] = 255; }
                        System.Runtime.InteropServices.Marshal.Copy(all, 0, bb.Scan0, all.Length); big.UnlockBits(bb);
                    }
                    big.Save(ms, SD.Imaging.ImageFormat.Png); return ms.ToArray();
                }
            }
        }
        public static string Run(byte[] png, string args)
        {
            if (Exe == null || png == null) return null;
            try
            {
                var si = new System.Diagnostics.ProcessStartInfo(Exe, "stdin stdout " + DataArg + args)
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
                using (var p = System.Diagnostics.Process.Start(si))
                {
                    var outTask = p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync();
                    p.StandardInput.BaseStream.Write(png, 0, png.Length); p.StandardInput.Close();
                    if (!p.WaitForExit(4000)) { try { p.Kill(); } catch { } return null; }
                    return outTask.Result.Trim();
                }
            }
            catch (Exception ex) { Log.Write("tesseract: " + ex.Message); return null; }
        }
        // whole-name edits (Levenshtein)
        public static int Lev(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++) d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }
        // Thai letters only; marks above the line that the reader mixes up are dropped (น้ำ comes back as น้้า)
        public static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
            {
                if (c < '\u0E01' || c > '\u0E4F') continue;
                if ("\u0E48\u0E49\u0E4A\u0E4B\u0E4D\u0E47\u0E4C".IndexOf(c) >= 0) continue;
                sb.Append(c == '\u0E33' ? '\u0E32' : c);
            }
            return sb.ToString();
        }
        // edits to turn the name into the end part of what was read (what comes before it is free: "1x", stray marks)
        public static int Dist(string read, string name)
        {
            int n = read.Length, m = name.Length; var d = new int[m + 1, n + 1];
            for (int j = 0; j <= n; j++) d[0, j] = 0;
            for (int i = 1; i <= m; i++) { d[i, 0] = i; for (int j = 1; j <= n; j++) d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (name[i - 1] == read[j - 1] ? 0 : 1)); }
            return d[m, n];
        }
    }

    // the "ค้าเงินตรา" window (Currency Exchange): what is wanted, what is given, and the market rate "1 : 19"
    // (17 Dec, owner's 1920x1080 screen: the window sits at a fixed place; scaled by height for other screens)
    class ExchRead { public string Want, Have, WantEn, HaveEn, Rate; public double L, R; public int WantTier, HaveTier; public SD.Rectangle Box; }   // Box: the whole window on the picture   // Tier: II = 2 (ชั้นสูง), III = 3 (ไร้ที่ติ), else 0   // ..En: the same boxes read as English only
    static class Exch
    {
        // the window can sit anywhere and be any size (owner 17 Dec): find its title bar first by its look
        // (data\exchange-head.png = the bar at 1080p, x 240 y 112 on the owner's screen), then every part is measured from there
        static float[] head; static int hw, hh;
        static void LoadHead()
        {
            if (head != null) return;
            var f = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "exchange-head.png");
            if (!File.Exists(f)) { head = new float[0]; return; }
            using (var b = new SD.Bitmap(f))
            {
                hw = b.Width; hh = b.Height; var t = new float[hw * hh];
                for (int y = 0; y < hh; y++) for (int x = 0; x < hw; x++) { var c = b.GetPixel(x, y); t[y * hw + x] = (c.R * 30 + c.G * 59 + c.B * 11) / 100f; }
                head = t;
            }
        }
        // grey picture made k times smaller (average of k x k)
        static float[] Small(Func<int, int, float> get, int W, int H, double k, out int w, out int h)
        {
            w = (int)(W / k); h = (int)(H / k); var o = new float[Math.Max(0, w * h)];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int x0 = (int)(x * k), y0 = (int)(y * k), x1 = Math.Max(x0 + 1, (int)((x + 1) * k)), y1 = Math.Max(y0 + 1, (int)((y + 1) * k)); float sum = 0; int n = 0;
                for (int yy = y0; yy < y1 && yy < H; yy++) for (int xx = x0; xx < x1 && xx < W; xx++) { sum += get(xx, yy); n++; }
                o[y * w + x] = n > 0 ? sum / n : 0;
            }
            return o;
        }
        // the screen in grey, k times smaller, only the part x0,y0 w x h (in small cells) — straight from the bytes (fast)
        static float[] SmallScreen(byte[] px, int stride, int W, int H, int k, int x0, int y0, int w, int h)
        {
            var o = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                int sy = (y0 + y) * k; if (sy + k > H) break;
                for (int x = 0; x < w; x++)
                {
                    int sx = (x0 + x) * k; if (sx + k > W) break;
                    int sum = 0;
                    for (int yy = 0; yy < k; yy += k > 2 ? 2 : 1) { int i = (sy + yy) * stride + sx * 4; for (int xx = 0; xx < k; xx += k > 2 ? 2 : 1, i += k > 2 ? 8 : 4) sum += px[i + 2] * 30 + px[i + 1] * 59 + px[i] * 11; }
                    int n = k > 2 ? ((k + 1) / 2) * ((k + 1) / 2) : k * k;
                    o[y * w + x] = sum / (100f * n);
                }
            }
            return o;
        }
        static readonly Dictionary<int, Tuple<float[], int, int>> heads = new Dictionary<int, Tuple<float[], int, int>>();
        static float[] HeadAt(double k, out int tw, out int th)
        {
            int key = (int)Math.Round(k * 1000); Tuple<float[], int, int> v;
            lock (heads)
            {
                if (!heads.TryGetValue(key, out v)) { int a, b; var t = Small((x, y) => head[y * hw + x], hw, hh, k, out a, out b); v = Tuple.Create(t, a, b); heads[key] = v; }
            }
            tw = v.Item2; th = v.Item3; return v.Item1;
        }
        // best place of template t (tw x th) in picture a (aw x ah): normalized correlation, the place and its score
        static double Match(float[] a, int aw, int ah, float[] t, int tw, int th, int xa, int xb, int ya, int yb, out int bx, out int by)
        {
            bx = by = -1; double best = -1; int n = tw * th; if (n == 0) return -1;
            double mt = t.Average(); var tz = t.Select(v => v - mt).ToArray(); double st = Math.Sqrt(tz.Sum(v => v * v)); if (st < 1e-6) return -1;
            xa = Math.Max(0, xa); ya = Math.Max(0, ya); xb = Math.Min(aw - tw, xb); yb = Math.Min(ah - th, yb);
            for (int y = ya; y <= yb; y++) for (int x = xa; x <= xb; x++)
            {
                double s = 0, s1 = 0, s2 = 0;
                for (int j = 0; j < th; j++) { int ai = (y + j) * aw + x, ti = j * tw; for (int i = 0; i < tw; i++) { float v = a[ai + i]; s += v * tz[ti + i]; s1 += v; s2 += v * v; } }
                double var = s2 - s1 * s1 / n; if (var < 1e-3) continue;
                double r = s / (Math.Sqrt(var) * st); if (r > best) { best = r; bx = x; by = y; }
            }
            return best;
        }
        // the title bar on screen: its top-left corner and size (1 = as on a 1080p screen), or null
        public static double[] Find(byte[] px, int stride, int W, int H, StringBuilder log)
        {
            LoadHead(); if (head.Length == 0) return null;
            // 1) coarse: 1/8 of the screen, sizes 80-128 % of "fits the screen height" (8 % steps: the fine pass covers ±4 %)
            int k = 8, sw = W / k, sh = H / k; var sm = SmallScreen(px, stride, W, H, k, 0, 0, sw, sh);
            double s0 = H / 1080.0, bestR = -1, bestS = 0; int bx = 0, by = 0;
            foreach (double f in new[] { 1.0, 0.92, 1.08, 0.84, 1.16, 1.24 })
            {
                double s = s0 * f; int tw, th; var t = HeadAt(k / s, out tw, out th);
                if (th < 3) continue;
                int x, y; double r = Match(sm, sw, sh, t, tw, th, 0, sw, 0, sh, out x, out y);
                if (r > bestR) { bestR = r; bestS = s; bx = x; by = y; }
            }
            if (log != null) log.AppendLine("exchange head coarse " + bestR.ToString("0.00", CultureInfo.InvariantCulture) + " at " + bx * k + "," + by * k + " size " + bestS.ToString("0.00", CultureInfo.InvariantCulture));
            if (bestR < 0.6) return null;   /* other screens <= 0.50, the window 0.73-1.00 (moved/sized copies, 17 Dec) */
            // 2) fine: 1/2 of the screen near that place, the size within +-4 %
            // (only the part of the screen round that place)
            int k2 = 2, rx0 = Math.Max(0, bx * k / k2 - 12), ry0 = Math.Max(0, by * k / k2 - 12);
            int rw = Math.Min(W / k2 - rx0, (int)(hw * bestS * 1.05 / k2) + 26), rh = Math.Min(H / k2 - ry0, (int)(hh * bestS * 1.05 / k2) + 26);
            if (rw < 4 || rh < 4) return null;
            var fm = SmallScreen(px, stride, W, H, k2, rx0, ry0, rw, rh);
            double fr = -1, fs = bestS; int fx = 0, fy = 0;
            foreach (double f in new[] { 0.96, 0.98, 1.0, 1.02, 1.04 })
            {
                double s = bestS * f; int tw, th; var t = HeadAt(k2 / s, out tw, out th);
                int x, y;
                double r = Match(fm, rw, rh, t, tw, th, 0, rw, 0, rh, out x, out y);
                if (r > fr) { fr = r; fs = s; fx = x + rx0; fy = y + ry0; }
            }
            if (log != null) log.AppendLine("exchange head fine " + fr.ToString("0.00", CultureInfo.InvariantCulture) + " at " + fx * k2 + "," + fy * k2 + " size " + fs.ToString("0.00", CultureInfo.InvariantCulture));
            if (fr < 0.6) return null;
            return new double[] { fx * k2, fy * k2, fs };
        }
        public static ExchRead Read(byte[] px, int stride, int W, int H, StringBuilder log)
        {
            if (Tess.Exe == null) return null;
            var hd = Find(px, stride, W, H, log); if (hd == null) return null;
            Func<int, int, int, int, int, int, SD.Rectangle> Sc = (x, y, w, h, W_, H_) =>   // a place given on the owner's 1080p screen -> this screen
                new SD.Rectangle((int)Math.Round(hd[0] + (x - 240) * hd[2]), (int)Math.Round(hd[1] + (y - 112) * hd[2]), (int)Math.Round(w * hd[2]), (int)Math.Round(h * hd[2]));
            // 1) the title says ค้าเงินตรา (one quick read; every other screen stops here)
            string title = Tess.Run(Tess.Png(px, stride, W, H, Sc(520, 118, 230, 32, W, H), true, 0), "-l tha --psm 7");
            string tn = Tess.Norm(title), want = Tess.Norm("ค้าเงินตรา");
            if (log != null) log.AppendLine("exchange title \"" + title + "\"");
            if (tn.Length < 5 || Tess.Dist(tn, want) > 2) return null;
            // 2) the two names and the rate, all at once (the rate: a few brightness cuts, digits only, the answer most of them give)
            var tw = System.Threading.Tasks.Task.Factory.StartNew(() => Tess.Run(Tess.Png(px, stride, W, H, Sc(308, 226, 182, 32, W, H), true, 0), "-l tha+eng --psm 7"));
            var th = System.Threading.Tasks.Task.Factory.StartNew(() => Tess.Run(Tess.Png(px, stride, W, H, Sc(805, 226, 180, 32, W, H), true, 0), "-l tha+eng --psm 7"));
            // English-only reads too: with Thai on, an all-English name can come out as Thai letters (18 Dec: "Vaal Orb" -> "เปลลเอห")
            var tw2 = System.Threading.Tasks.Task.Factory.StartNew(() => Tess.Run(Tess.Png(px, stride, W, H, Sc(308, 226, 182, 32, W, H), true, 0), "-l eng --psm 7"));
            var th2 = System.Threading.Tasks.Task.Factory.StartNew(() => Tess.Run(Tess.Png(px, stride, W, H, Sc(805, 226, 180, 32, W, H), true, 0), "-l eng --psm 7"));
            var cuts = new[] { 150, 130, 170, 190 };
            // votes: the market-rate box, and the first (best) row of the offers table under it, which shows the same rate
            var boxes = new[] { Sc(575, 196, 130, 28, W, H), Sc(545, 255, 85, 24, W, H) };
            var tr = boxes.SelectMany(bx => cuts.Select(c => System.Threading.Tasks.Task.Factory.StartNew(() => Tess.Run(Tess.Png(px, stride, W, H, bx, false, c), "-l eng --psm 7 -c tessedit_char_whitelist=0123456789.:")))).ToArray();
            System.Threading.Tasks.Task.WaitAll(new System.Threading.Tasks.Task[] { tw, th, tw2, th2 }.Concat(tr).ToArray(), 6000);
            var rx = new System.Text.RegularExpressions.Regex(@"^(\d+(?:\.\d+)?):(\d+(?:\.\d+)?)$");
            var rates = tr.Select(t => t.IsCompleted && t.Result != null ? t.Result.Replace(" ", "") : "").Where(x => rx.IsMatch(x)).ToList();
            string we = tw2.IsCompleted ? tw2.Result : null, he = th2.IsCompleted ? th2.Result : null;
            if (log != null) log.AppendLine("exchange want \"" + tw.Result + "\" / \"" + we + "\" have \"" + th.Result + "\" / \"" + he + "\" rate " + string.Join(" / ", tr.Select(t => t.IsCompleted ? t.Result : "?")));
            if (rates.Count == 0 || string.IsNullOrEmpty(tw.Result) || string.IsNullOrEmpty(th.Result)) return null;
            string best = rates.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key;
            var m = rx.Match(best);
            double l = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), r = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (l <= 0 || r <= 0) return null;
            // the II / III marks at the bottom-right of each icon (18 Dec: the names under them read badly, the marks don't)
            int wt = Tier(px, stride, W, H, Sc(294, 238, 15, 16, W, H)), ht = Tier(px, stride, W, H, Sc(794, 238, 15, 16, W, H));
            if (log != null) log.AppendLine("exchange tier want " + wt + " have " + ht);
            var box = Sc(236, 112, 784, 856, W, H); if (log != null) log.AppendLine("exchange window " + box.Left + "," + box.Top + " .. " + box.Right + "," + box.Bottom);
            return new ExchRead { Want = tw.Result, Have = th.Result, WantEn = we, HaveEn = he, Rate = best, L = l, R = r, WantTier = wt, HaveTier = ht, Box = box };
        }
        // white bars standing up (most of the box's height), counted left to right
        static int Tier(byte[] px, int stride, int W, int H, SD.Rectangle r)
        {
            int bars = 0; bool inBar = false;
            for (int x = Math.Max(0, r.Left); x < Math.Min(W, r.Right); x++)
            {
                int run = 0, best = 0;
                for (int y = Math.Max(0, r.Top); y < Math.Min(H, r.Bottom); y++)
                {
                    int i = y * stride + x * 4, b = px[i], g = px[i + 1], rr = px[i + 2];
                    bool white = b > 185 && g > 185 && rr > 185 && Math.Max(rr, Math.Max(g, b)) - Math.Min(rr, Math.Min(g, b)) < 45;
                    run = white ? run + 1 : 0; if (run > best) best = run;
                }
                bool bar = best >= r.Height * 0.45;
                if (bar && !inBar) bars++;
                inBar = bar;
            }
            return bars == 2 || bars == 3 ? bars : 0;
        }
    }

    static class Runes
    {
        static int GH = (int)Env("POE2T_RGH", 6), GW = (int)Env("POE2T_RGW", 64), BL = (int)Env("POE2T_RBL", 1); static double WW = Env("POE2T_RWW", 0.5); static bool Fine = Env("POE2T_RFINE", 0) > 0;
        class Cand { public string En, Th; public int Q; public double[] G; public double W; public bool[,] M; public HashSet<string> Words; }
        static HashSet<string> vocab = new HashSet<string>();
        static HashSet<string> WordsOf(string s) { return new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(s, "[A-Za-z'][A-Za-z']+").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value.ToLowerInvariant())); }
        static List<Cand> cands;
        // game text width / our Tahoma 24 px drawing, on a 38 px bar (measured on the owner's page, 17 Dec)
        public static double F = Env("POE2T_RF", 0.78);
        static string FontName = Environment.GetEnvironmentVariable("POE2T_RFONT") ?? "Tahoma";
        static bool FontBold = Environment.GetEnvironmentVariable("POE2T_RBOLD") == "1";
        static double Env(string k, double d) { double v; return double.TryParse(Environment.GetEnvironmentVariable(k), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : d; }

        // the game's Thai is a loopless face: Noto Sans Thai (data\fonts, Google Fonts, OFL) is drawn for Thai letters when present
        static SD.Text.PrivateFontCollection fonts; static SD.FontFamily thaiFamily;
        public static void Load(string dataDir)
        {
            try
            {
                var ff = Path.Combine(dataDir, "fonts", "NotoSansThai.ttf");
                if (File.Exists(ff) && Environment.GetEnvironmentVariable("POE2T_RTHAI") != "tahoma") { fonts = new SD.Text.PrivateFontCollection(); fonts.AddFontFile(ff); thaiFamily = fonts.Families[0]; }
            }
            catch (Exception ex) { Log.Write("thai font: " + ex.Message); }
            try
            {
                var arr = (object[])new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Path.Combine(dataDir, "runeshape.json"), Encoding.UTF8));
                var list = new List<Cand>();
                foreach (Dictionary<string, object> r in arr)
                {
                    string en = Convert.ToString(r["en"]), th = Convert.ToString(r["th"]);
                    var qs = ((object[])r["qty"]).Select(q => Convert.ToInt32(q)).ToList();
                    bool stack = !en.StartsWith("Uncut ", StringComparison.Ordinal);   // gems show no "1x"
                    if (!stack) { list.Add(Make(en, th, 1, th)); continue; }
                    // every usual stack size, not only the ones poe2db lists: the game gives "3x Greater Exalted Orb" though poe2db
                    // has it as 1x only, and the reader then took the nearest 3x name, Perfect (owner's picture 18 Dec)
                    foreach (var q in qs.Union(new[] { 1, 2, 3, 5, 10 })) list.Add(Make(en, th, q, q + "x " + th));
                }
                cands = list;
            }
            catch (Exception ex) { Log.Write("runeshape data: " + ex.Message); cands = new List<Cand>(); }
            if (Environment.GetEnvironmentVariable("POE2T_NOBOOK") == null) RuneIcons.Load(dataDir);
        }
        static Cand Make(string en, string th, int q, string text) { var m = Draw(text); var ws = WordsOf(th); vocab.UnionWith(ws); return new Cand { En = en, Th = th, Q = q, G = Grid(m), W = m.GetLength(1), M = m, Words = ws }; }

        // px = 32bpp BGRA screen picture. Returns the rewards top to bottom, or null when that page isn't on screen.
        public static List<RuneReward> Read(byte[] px, int stride, int W, int H, SD.Point cur, StringBuilder log)
        {
            if (cands == null || cands.Count == 0) return null;
            Func<int, int, int> lum = (x, y) => { int i = y * stride + x * 4; return (px[i + 2] * 3 + px[i + 1] * 6 + px[i]) / 10; };
            Func<int, int, bool> parch = (x, y) =>
            {
                int i = y * stride + x * 4, b = px[i], g = px[i + 1], r = px[i + 2], l = (r * 3 + g * 6 + b) / 10;
                return l >= 160 && l <= 240 && r >= b + 6 && r - b <= 70 && r >= g - 4;
            };
            // 1) per scanline: the longest mostly-parchment run (dark letters / icons inside it are bridged)
            int gap = Math.Max(20, H * 45 / 1080), minLen = Math.Max(200, W * 15 / 100);
            var runs = new int[H, 2];
            for (int y = 0; y < H; y++)
            {
                runs[y, 0] = runs[y, 1] = -1; int best = 0;
                int s = -1, last = -100, cnt = 0;
                for (int x = 0; x <= W; x++)
                {
                    bool p = x < W && parch(x, y);
                    if (p) { if (s < 0 || x - last > gap) { Close(runs, y, s, last, cnt, minLen, ref best); s = x; cnt = 0; } last = x; cnt++; }
                }
                Close(runs, y, s, last, cnt, minLen, ref best);
            }
            if (log != null && Environment.GetEnvironmentVariable("POE2T_RUNES") != null)
                for (int y = 0; y < H; y++) if (runs[y, 0] >= 0) log.AppendLine("run y " + y + " " + runs[y, 0] + ".." + runs[y, 1]);
            // 2) bars = runs of scanlines with about the same span, 2.5–5% of the screen tall
            var bars = new List<int[]>();   // top, bottom, x0, x1
            int tol = Math.Max(6, W / 160);
            // (the bar's left end wobbles at its rounded corners, the right end is steady; a scanline or two inside a bar may be missing)
            for (int y = 0; y < H; )
            {
                if (runs[y, 0] < 0) { y++; continue; }
                int y0 = y, last = y, px1 = runs[y, 1];
                var xs0 = new List<int>(); var xs1 = new List<int>();
                while (y < H && y - last <= 5)
                {
                    // a scanline whose right end sticks out (the page's close button, another program's icon) counts as missing;
                    // the edge to compare with = the middle of the bar's lines so far (one stray line must not move it: 17 Dec page6 row 8)
                    if (runs[y, 0] >= 0 && Math.Abs(runs[y, 1] - px1) <= tol * 3) { xs0.Add(runs[y, 0]); xs1.Add(runs[y, 1]); var srt = xs1.OrderBy(v => v).ToList(); px1 = srt[srt.Count / 2]; last = y; }
                    y++;
                }
                y = last + 1;
                int h = last - y0 + 1;
                if (h >= H * 25 / 1080 && h <= H * 55 / 1080) { xs0.Sort(); xs1.Sort(); bars.Add(new[] { y0, last, xs0[xs0.Count / 2], xs1[xs1.Count / 2] }); }
            }
            if (log != null && Environment.GetEnvironmentVariable("POE2T_RUNES") != null) foreach (var b in bars) log.AppendLine("bar " + b[0] + ".." + b[1] + " x " + b[2] + ".." + b[3]);
            // 3) a stack: bars with the same left/right edges, evenly spaced; the one nearest the cursor
            List<int[]> stack = null; double bestD = double.MaxValue;
            foreach (var b in bars)
            {
                // same right edge (the left end may hide behind another program's icons); a bar at least half as wide
                var st = bars.Where(o => Math.Abs(o[3] - b[3]) <= tol && Math.Abs(o[2] - b[2]) <= (b[3] - b[2]) / 2).OrderBy(o => o[0]).ToList();
                var keep = new List<int[]> { st[0] };
                for (int i = 1; i < st.Count; i++)
                {
                    var pv = keep[keep.Count - 1]; int d = st[i][0] - pv[0], bh = Math.Max(st[i][1] - st[i][0], pv[1] - pv[0]);
                    /* a bar partly covered reads short (17 Dec: row 5, 27 px) */
                    if (d <= bh * 1.6) { keep.Add(st[i]); continue; }
                    // a whole row hidden by another program (18 Dec: Discord's overlay cut row 6 into two short pieces): rows are
                    // evenly spaced, so one or two missing rows are put back where they must be
                    if (keep.Count >= 2)
                    {
                        var dif = new List<int>(); for (int j = 1; j < keep.Count; j++) dif.Add(keep[j][0] - keep[j - 1][0]); dif.Sort();
                        double pitch = dif[dif.Count / 2]; int k = (int)Math.Round(d / pitch);
                        if ((k == 2 || k == 3) && Math.Abs(d - k * pitch) <= pitch * 0.15)
                        {
                            int fh = keep.Select(o => o[1] - o[0]).Max();
                            for (int j = 1; j < k; j++) { int t = pv[0] + (int)Math.Round(j * pitch); keep.Add(new[] { t, t + fh, pv[2], pv[3] }); }
                            keep.Add(st[i]); continue;
                        }
                    }
                    // a two-line row (6 runes: the icons get a line of their own above the name, owner's picture 19 Dec): that upper
                    // line is often too dark to be found as a bar, but the parchment goes on up from the name's bar
                    if (d <= bh * 2.9)
                    {
                        var nb = st[i]; Func<int, double> band = yy => { double s = 0; int n = 0; for (int x = Math.Max(0, nb[3] - 60); x <= nb[3] - 10; x += 2) { s += lum(x, yy); n++; } return n == 0 ? 0 : s / n; };
                        if (nb[0] - bh >= 0 && band(nb[0] - 6) > 135 && band(nb[0] - bh / 2) > 135 && band(nb[0] - bh + 6) > 135) { keep.Add(nb); continue; }
                    }
                    if (keep.Contains(b)) break; else keep = new List<int[]> { st[i] };
                }
                if (!keep.Contains(b)) continue;
                int top = keep[0][0], bot = keep[keep.Count - 1][1];
                double dx = cur.X < b[2] ? b[2] - cur.X : cur.X > b[3] ? cur.X - b[3] : 0, dy = cur.Y < top ? top - cur.Y : cur.Y > bot ? cur.Y - bot : 0;
                double dd = dx + dy - keep.Count * 5;
                if (dd < bestD) { bestD = dd; stack = keep; }
            }
            if (stack == null) { if (log != null) log.AppendLine("runes: no parchment bars (" + bars.Count + " bars)"); return null; }
            // the page darkens towards its bottom: its last rows (lum ~150) fail the parchment test and were never read (owner's pictures
            // 19 Dec: the 2 bottom rows of every page). Below the stack, lines that are mostly paper by a gentler test make more bars.
            {
                int x0 = stack.Min(o => o[2]), x1 = stack.Max(o => o[3]), bh0 = stack.Select(o => o[1] - o[0] + 1).OrderBy(v => v).ElementAt(stack.Count / 2);
                Func<int, bool> paperLine = yy =>
                {
                    int ok = 0, n = 0;
                    for (int x = x0; x <= x1; x += 3)
                    {
                        int i = yy * stride + x * 4, bb = px[i], gg = px[i + 1], rr = px[i + 2], l = (rr * 3 + gg * 6 + bb) / 10; n++;
                        if (l >= 130 && l <= 240 && rr >= bb + 6 && rr - bb <= 70 && rr >= gg - 4) ok++;
                    }
                    return ok >= n * 6 / 10;
                };
                var last = stack.OrderBy(o => o[0]).Last(); int ly = last[1] + 1;
                while (ly < H && ly - last[1] < bh0 / 2 && paperLine(ly)) ly++;   // the last bar's own darker bottom
                while (ly < H - 2)
                {
                    while (ly < H && !paperLine(ly) && ly - last[1] < bh0) ly++;
                    if (ly >= H || !paperLine(ly)) { if (log != null) log.AppendLine("runes: below " + last[1] + ": no paper line by " + ly); break; }
                    int top = ly, end = ly, miss = 0;
                    while (ly < H && miss <= 2) { if (paperLine(ly)) { end = ly; miss = 0; } else miss++; ly++; }
                    int h2 = end - top + 1;
                    if (h2 < H * 25 / 1080 || h2 > H * 55 / 1080) { if (log != null) log.AppendLine("runes: below: paper " + top + ".." + end + " is no bar"); break; }
                    if (top - last[0] > bh0 * 2.9) break;
                    var nb = new[] { top, end, x0, x1 }; stack.Add(nb); last = nb; ly = end + 1;
                    if (log != null) log.AppendLine("runes: one more row below " + top + ".." + end);
                }
                stack = stack.OrderBy(o => o[0]).ToList();
            }
            // the cursor must be on that page (its rows sit near the top of a ~680 px tall book page at 1080p)
            {
                int top = stack[0][0], wdt = stack[0][3] - stack[0][2];
                if (cur.X < stack[0][2] - wdt / 6 || cur.X > stack[0][3] + wdt / 6 || cur.Y < top - H * 130 / 1080 || cur.Y > top + H * 640 / 1080)
                { if (log != null) log.AppendLine("runes: cursor is not on the page"); return null; }
            }
            if (log != null) log.AppendLine("runes: stack of " + stack.Count + " bars x " + stack[0][2] + ".." + stack[0][3] + " y " + stack[0][0] + ".." + stack[stack.Count - 1][1]);
            // 4) each bar: the dark text block at its right end -> best matching reward
            var res = new List<RuneReward>();
            var rows = new List<Row>(); double[] grid = null; bool prevIcons = false;
            foreach (var b in stack)
            {
                bool aboveIsMine = prevIcons; prevIcons = false;
                int bh = b[1] - b[0] + 1, yA = b[0] + 2, yB = b[1] - 2, xA = stack.Min(o => o[2]), xB = b[3];
                var col = new int[xB - xA + 1];
                for (int x = xA; x <= xB; x++) for (int y = yA; y <= yB; y++) if (lum(x, y) < 80) col[x - xA]++;
                // the bar's own dark right edge is no ink (owner's picture 22 Dec: it made an icons-only line look like it had a name)
                int xr = col.Length - 4; while (xr >= 0 && col[xr] == 0) xr--;
                if (xr < 0) continue;
                // the rune icons on the left -> the book (owner 19 Dec: those pictures never change); not in the book = a new set
                RowNote note = null; string key = null; string[] booked = null; List<RuneTile> tiles = null;
                if (RuneIcons.Glyphs.Count > 0 || Notes != null)
                {
                    if (grid == null) { grid = RuneIcons.Grid(lum, W, H, stack, xA, H / 1080.0); if (log != null) log.AppendLine("runes: icon columns x " + grid[0] + " step " + grid[1].ToString("0.0", CultureInfo.InvariantCulture)); }
                    tiles = RuneIcons.Tiles(lum, W, H, b, grid, H / 1080.0, log);
                    // icons found on the line above belong to this row only when that line was this row's icons-only line
                    // (owner's picture 22 Dec: a locked "ยังไม่ถูกค้นพบ" row took the row above's icons and became a 2nd 2x Exalted Orb)
                    if (tiles.Count > 0 && tiles[0].Y + tiles[0].Size < b[0] + 4 && !aboveIsMine)
                    { if (log != null) log.AppendLine("bar y " + b[0] + " icons above belong to the row before: none here"); tiles = new List<RuneTile>(); }
                    if (Notes != null) { note = new RowNote { Y = b[0], Tiles = tiles }; Notes.Add(note); }
                    if (tiles.Count > 0 && RuneIcons.Glyphs.Count > 0)
                    {
                        double worst; key = RuneIcons.Key(lum, tiles, out worst);
                        // an icon like none of the book's (covered by another program's name tag, a mouse cursor): the icons can't be
                        // read, which is not a new set
                        if (key.Contains("?")) { if (log != null) log.AppendLine("bar y " + b[0] + " icons " + key + " (an icon can't be read) worst " + worst.ToString("0.00", CultureInfo.InvariantCulture)); key = null; }
                        else
                        {
                            RuneIcons.Book.TryGetValue(key, out booked);
                            if (log != null) log.AppendLine("bar y " + b[0] + " icons " + key + (booked != null ? " = " + string.Join(" / ", booked) : " (not in the book: a new set)") + " worst " + worst.ToString("0.00", CultureInfo.InvariantCulture));
                        }
                    }
                }
                // the icons' own line of a two-line row (its name is on the bar below): no name here
                if (log != null && tiles != null && tiles.Count > 0) log.AppendLine("bar y " + b[0] + ".." + b[1] + " ink to x " + (xA + xr) + " bar end " + xB + ", icons end " + (tiles[tiles.Count - 1].X + tiles[tiles.Count - 1].Size));
                if (tiles != null && tiles.Count > 0 && xA + xr <= tiles[tiles.Count - 1].X + tiles[tiles.Count - 1].Size + 8)
                { if (log != null) log.AppendLine("bar y " + b[0] + " only icons, the name is on the next bar"); if (note != null) { note.Outcome = "skip"; } prevIcons = true; continue; }
                if (booked != null && booked.All(z => z == "-")) { if (log != null) log.AppendLine("bar y " + b[0] + " book: no price (gem / unique), skipped"); continue; }
                if (booked != null && booked.Length == 1)
                {
                    var bp = booked[0].Split('|'); int bq = int.Parse(bp[0], CultureInfo.InvariantCulture);
                    // "Uncut Skill Gem (Level 19)": the Thai name + "(เลเวล 19)"
                    var lv = System.Text.RegularExpressions.Regex.Match(bp[1], @"^(.*) \(Level (\d+)\)$"); string ben = lv.Success ? lv.Groups[1].Value : bp[1];
                    var bk = cands.FirstOrDefault(c => c.En == ben);
                    string bth = (bk != null ? bk.Th : ben) + (lv.Success ? " (\u0E40\u0E25\u0E40\u0E27\u0E25 " + lv.Groups[2].Value + ")" : "");
                    rows.Add(new Row { B = b, Note = note, Fixed = new RuneReward { En = bp[1], Th = bth, Q = bq, Cost = 0 } });
                    continue;
                }

                int xl = xr, empty = 0;
                for (int x = xr; x >= 0; x--) { if (col[x] > 0) { xl = x; empty = 0; } else if (++empty > bh) break; }
                int ty0 = yB, ty1 = yA;
                for (int y = yA; y <= yB; y++) for (int x = xA + xl; x <= xA + xr; x++) if (lum(x, y) < 80) { if (y < ty0) ty0 = y; if (y > ty1) ty1 = y; break; }
                if (ty1 < ty0) continue;
                var m = new bool[ty1 - ty0 + 1, xr - xl + 1];
                for (int y = ty0; y <= ty1; y++) for (int x = xl; x <= xr; x++) m[y - ty0, x - xl] = lum(xA + x, y) < 80;
                var g = Grid(m); double w = m.GetLength(1);
                // the English, read by Windows (one bar at a time)
                // (twice the size with a light margin: a tight 38 px strip came back empty)
                int sw = xB - xA + 1, sh = b[1] - b[0] + 1, pad = 16, ow = sw * 2 + pad * 2, oh = sh * 2 + pad * 2; var crop = new byte[ow * oh * 4];
                for (int i = 0; i < crop.Length; i += 4) { crop[i] = 170; crop[i + 1] = 185; crop[i + 2] = 195; crop[i + 3] = 255; }
                for (int y = 0; y < sh * 2; y++) for (int x = 0; x < sw * 2; x++)
                {
                    int si = (b[0] + y / 2) * stride + (xA + x / 2) * 4, di = ((y + pad) * ow + x + pad) * 4;
                    crop[di] = px[si]; crop[di + 1] = px[si + 1]; crop[di + 2] = px[si + 2];
                }
                string said = Ocr.Text(crop, ow, oh);
                int q = 0; var qm = System.Text.RegularExpressions.Regex.Match(said, @"^\s*([0-9lIi|!]{1,3})\s*[xX×]");
                if (qm.Success) int.TryParse(qm.Groups[1].Value.Replace('l', '1').Replace('I', '1').Replace('i', '1').Replace('|', '1').Replace('!', '1'), out q);
                var heard = new HashSet<string>(WordsOf(said).Where(vocab.Contains));
                // English words heard: only names made of those words (most heard, fewest unheard); none heard: Thai-only names
                IEnumerable<Cand> pool; bool tailUnsure = false;
                if (heard.Count == 0) pool = cands.Where(c => c.Words.Count == 0);
                else
                {
                    int top = cands.Max(c => c.Words.Count(heard.Contains) * 2 - c.Words.Count(x => !heard.Contains(x)));
                    pool = cands.Where(c => c.Words.Count(heard.Contains) * 2 - c.Words.Count(x => !heard.Contains(x)) == top);
                }
                // gem rewards read "เสริม: Fist of Kalguur", "สกิล: …": no reward name has a colon (owner's picture 19 Dec: one came out as
                // Rune of Culmination)
                // (English words after it: the reader also turns Thai "อักขระ" into "5nUS:…")
                if (System.Text.RegularExpressions.Regex.IsMatch(said, @":\s*[A-Z][a-z]+(\s+[A-Za-z][a-z']+)*\s*$")) { if (log != null) log.AppendLine("bar y " + b[0] + " ocr \"" + said + "\" has a colon = a skill gem, skipped"); if (note != null) note.Outcome = "-gem"; continue; }
                // the Thai end of a name ("Exalted Orb ชั้นสูง", "Orb of Transmutation ไร้ที่ติ") comes back from the English reader as junk
                // after the last English word ("Üuao"); nothing after it = the plain name (owner's picture 19 Dec: plain Transmutation
                // was read as the Perfect one by width alone)
                if (heard.Count > 0)
                {
                    var lastW = System.Text.RegularExpressions.Regex.Matches(said, "[A-Za-z'][A-Za-z']+").Cast<System.Text.RegularExpressions.Match>().LastOrDefault(x => vocab.Contains(x.Value.ToLowerInvariant()));
                    if (lastW != null)
                    {
                        bool tail = System.Text.RegularExpressions.Regex.IsMatch(said.Substring(lastW.Index + lastW.Length), @"\S\S");
                        var same = pool.Where(c => ThaiEnd(c) == tail).ToList();
                        // nothing after it, yet the same words also make a name with a Thai end: the English reader sometimes drops the Thai
                        // word whole (owner's picture 22 Dec: "Orb of Transmutation ไร้ที่ติ" came back as "3x Orb of Transmutation") ->
                        // the Thai reader decides, below
                        if (!tail && same.Count > 0 && pool.Any(c => ThaiEnd(c))) tailUnsure = true;
                        else if (same.Count > 0) pool = same;
                        // every name left differs only in its Thai end ("Jeweller's Orb ชั้นต่ำ / ชั้นสูง / ไร้ที่ติ", there is no plain one): the
                        // width alone took ชั้นต่ำ for ไร้ที่ติ (owner's picture 27 Dec) -> the Thai reader decides here too
                        if (pool.Where(c => ThaiEnd(c)).Select(c => c.En).Distinct().Count() > 1) tailUnsure = true;
                    }
                }
                // the book has several rewards for these icons (e.g. one gem at levels 5–18): only those
                if (booked != null) { var bn = booked.Where(z => z != "-").Select(z => z.Split('|')[1]).ToList(); if (pool.Any(c => bn.Contains(c.En))) pool = pool.Where(c => bn.Contains(c.En)); }
                if (q > 0 && pool.Any(c => c.Q == q)) pool = pool.Where(c => c.Q == q);
                if (log != null) log.AppendLine("bar y " + b[0] + " ocr \"" + said + "\" heard " + string.Join(",", heard) + " qty " + q);
                // first pass: coarse shape + width on the default scale -> a short list
                var shortList = pool.Select(c => new { c, k = (1 - Cos(g, c.G)) + WW * Math.Abs(Math.Log(w / (c.W * bh / 38.0 * F))) }).OrderBy(z => z.k).Take(25).ToList();
                if (shortList.Count == 0) { if (note != null) note.Outcome = "-nomatch"; continue; }
                System.Threading.Tasks.Task<string> thai = null;
                if ((heard.Count == 0 || tailUnsure) && Tess.Exe != null)
                {
                    int tx0 = Math.Max(0, xA + xl - 8), tx1 = Math.Min(W - 1, xA + xr + 8), by0 = b[0], by1 = b[1];
                    thai = System.Threading.Tasks.Task.Factory.StartNew(() => Tess.Thai(px, stride, tx0, by0, tx1 - tx0 + 1, by1 - by0 + 1));
                }
                rows.Add(new Row { B = b, M = m, Bh = bh, W = w, Q = q, Heard = heard.Count, Short = shortList.Select(z => z.c).ToList(), First = shortList[0].c, FirstCost = shortList[0].k, Pool = pool.ToList(), Thai = thai, Note = note, New = key != null && booked == null, TailUnsure = tailUnsure && thai != null });
            }
            // the page's text scale: rows whose English was read are sure; else every row's first guess (median)
            var sure = rows.Where(r => r.Heard > 0 && r.First != null).ToList(); if (sure.Count == 0) sure = rows.Where(r => r.First != null).ToList();
            double scale = sure.Count == 0 ? F : sure.Select(r => r.W / (r.First.W * r.Bh / 38.0)).OrderBy(x => x).ElementAt(sure.Count / 2);
            if (log != null) log.AppendLine("runes: text scale " + scale.ToString("0.000", CultureInfo.InvariantCulture));
            foreach (var row in rows)
            {
                if (row.Fixed != null) { if (log != null) log.AppendLine("bar y " + row.B[0] + " book -> " + row.Fixed.Q + "x " + row.Fixed.En); res.Add(row.Fixed); continue; }
                var b = row.B; var m = row.M; int bh = row.Bh, q = row.Q; double w = row.W; var g = Grid(m);
                // second pass: our drawing at the page's scale laid over the ink, right ends together
                Cand best = null; double bc = double.MaxValue; var scored = new List<KeyValuePair<double, Cand>>();
                foreach (var c in row.Short)
                {
                    double cost = Fine ? Overlay(m, c.M, scale * bh / 38.0) : (1 - Cos(g, c.G)) + WW * Math.Abs(Math.Log(w / (c.W * bh / 38.0 * scale)));
                    scored.Add(new KeyValuePair<double, Cand>(cost, c));
                    if (cost < bc) { bc = cost; best = c; }
                }
                var heard = new HashSet<string>(); if (row.Heard > 0) heard.Add("x");
                string alt = null; bool byText = false; double nameGap = 0;
                // the Thai text read by Tesseract beats the shape guess when it is close to a name
                string read = row.Thai != null && row.Thai.Wait(5000) ? row.Thai.Result : null;
                // skill-gem rewards ("สกิลเลเวล 20: …", "สกิล: …", "เสริม: …") have no price here: skip the row instead of taking the
                // nearest rune's shape (owner's picture 19 Dec: a page of level-20 gems came out as Warding Rune / Hedgewitch Rune …)
                // (or a colon in its first words: "สกิสส: มิเนียน…" with ล misread as ส)
                if (!string.IsNullOrEmpty(read) && (GemRow.Any(gw => Tess.Norm(read).StartsWith(Tess.Norm(gw), StringComparison.Ordinal)) || read.IndexOf(':') >= 0 && read.IndexOf(':') <= 16))
                { if (log != null) log.AppendLine("bar y " + b[0] + " thai \"" + read + "\" = a skill gem, skipped"); if (row.Note != null) row.Note.Outcome = "-gem"; continue; }
                // "มนต์มณีไหลเวียน (เลเวล 20)", "หินสกิลหยาบ (เลเวล 20)": the level off before matching the name, back on the reward after
                // (owner's picture 22 Dec: with "(เลเวล 20)" on, no name was close and the width guess gave Warding Rune / Fenumus' Rune …)
                // the reader may write the level in Thai digits ("๒๐"): \d takes them, int.Parse does not and the whole scan fell over (27 Dec)
                if (!string.IsNullOrEmpty(read)) read = new string(read.Select(ch => ch >= '\u0E50' && ch <= '\u0E59' ? (char)('0' + (ch - '\u0E50')) : ch).ToArray());
                int level = 0;
                if (!string.IsNullOrEmpty(read))
                {
                    var lm = System.Text.RegularExpressions.Regex.Match(read, @"\s*\([^()]{0,12}?(\d{1,2})\s*\)?[\s|!.,'""\]\[]*$");
                    if (lm.Success && lm.Index > 0 && read.IndexOf('(', lm.Index) >= 0) { level = int.Parse(lm.Groups[1].Value); read = read.Substring(0, lm.Index); }
                }
                if (row.TailUnsure)
                {
                    // the English name was heard: only its Thai end is in doubt. Thai letters read = the name with that Thai end, else the plain one
                    string rt = Tess.Norm(read ?? "");
                    var ends = row.Pool.Where(c => ThaiEnd(c)).GroupBy(c => c.En).Select(gr => gr.OrderBy(c => c.Q == (q > 0 ? q : 1) ? 0 : 1).First())
                        .Select(c => { string cn = Tess.Norm(c.Th); return new { c, r = cn.Length == 0 ? 1.0 : (double)Tess.Dist(rt, cn) / cn.Length }; }).OrderBy(z => z.r).ToList();
                    if (log != null) log.AppendLine("bar y " + b[0] + " thai end? \"" + read + "\" -> " + string.Join(", ", ends.Take(3).Select(z => z.c.En + " " + z.r.ToString("0.00", CultureInfo.InvariantCulture))));
                    if (rt.Length >= 2 && ends.Count > 0 && ends[0].r <= 0.4) { best = ends[0].c; bc = Math.Min(bc, 0.2); byText = true; if (ends.Count > 1 && ends[1].r - ends[0].r < 0.1) alt = ends[1].c.Th; }
                    else
                    {
                        var plain = scored.Where(z => !ThaiEnd(z.Value)).OrderBy(z => z.Key).ToList();
                        if (plain.Count > 0) { best = plain[0].Value; bc = plain[0].Key; }
                    }
                    read = null;
                }
                if (!string.IsNullOrEmpty(read))
                {
                    string rn = Tess.Norm(read);
                    var byName = row.Pool.GroupBy(c => c.En).Select(gr => gr.OrderBy(c => c.Q == (q > 0 ? q : 1) ? 0 : 1).First())
                        .Select(c => { string cn = Tess.Norm(c.Th); return new { c, r = cn.Length == 0 ? 1.0 : (double)Tess.Dist(rn, cn) / cn.Length }; })
                        .OrderBy(z => z.r).ThenByDescending(z => z.c.Th.Length).ToList();
                    if (log != null) log.AppendLine("bar y " + b[0] + " thai \"" + read + "\" -> " + string.Join(", ", byName.Take(3).Select(z => z.c.En + " " + z.r.ToString("0.00", CultureInfo.InvariantCulture))));
                    nameGap = rn.Length >= 4 && byName.Count > 0 ? byName[0].r : 0;
                    if (byName.Count > 0 && byName[0].r <= 0.34)
                    {
                        best = byName[0].c; bc = byName[0].r * 0.5; byText = true;
                        if (byName.Count > 1 && byName[1].r - byName[0].r < 0.1) alt = byName[1].c.Th;
                    }
                }
                // the Thai name was read well and is no reward at all (18 Dec: unique-item lists "ไม้กายสิทธิ์ยูนิค", "แหวนยูนิค"):
                // skip the row, don't guess one from the shape
                if (!byText && row.Heard == 0 && nameGap > 0.55) { if (log != null) log.AppendLine("bar y " + b[0] + " not a reward name, skipped"); if (row.Note != null) row.Note.Outcome = "-notreward"; continue; }
                if (log != null) log.AppendLine("bar y " + b[0] + " w " + w + " -> " + best.Q + "x " + best.En + " cost " + bc.ToString("0.000", CultureInfo.InvariantCulture) + " ratio " + (w / (best.W * bh / 38.0)).ToString("0.000", CultureInfo.InvariantCulture));
                if (log != null && Environment.GetEnvironmentVariable("POE2T_RUNES") != null)
                    foreach (var c in scored.OrderBy(z => z.Key).Take(6))
                        log.AppendLine("   " + c.Key.ToString("0.000", CultureInfo.InvariantCulture) + " " + c.Value.Q + "x " + c.Value.En);
                if (log != null && Environment.GetEnvironmentVariable("POE2T_RUNES") == "2") { Ascii(log, m); Ascii(log, best.M); }
                // a close second with another name: say so (the owner checks that one)
                var second = scored.Where(z => z.Value.En != best.En).OrderBy(z => z.Key).Select(z => (KeyValuePair<double, Cand>?)z).FirstOrDefault();
                if (!byText) alt = second.HasValue && second.Value.Key - bc < 0.015 ? second.Value.Value.Th : null;
                string en = best.En, th = best.Th;
                if (level > 0 && byText && !en.EndsWith(")", StringComparison.Ordinal)) { en += " (Level " + level + ")"; th += " (เลเวล " + level + ")"; }
                res.Add(new RuneReward { En = en, Th = th, Q = q > 0 ? q : best.Q, Cost = heard.Count > 0 ? Math.Min(bc, 0.2) : bc, Alt = alt, New = row.New });
                if (row.Note != null) row.Note.Outcome = (q > 0 ? q : best.Q) + "|" + en;
            }
            // a page of other bars (stash tabs, menus) matches badly: need most rows to look like reward names
            if (res.Count == 0 || res.Average(r => r.Cost) > 0.45) { if (log != null) log.AppendLine("runes: text does not match the reward list"); return null; }
            return res;
        }
        static readonly string[] GemRow = { "\u0E2A\u0E01\u0E34\u0E25\u0E40\u0E25\u0E40\u0E27\u0E25", "\u0E2A\u0E01\u0E34\u0E25:", "\u0E2A\u0E01\u0E34\u0E25 :", "\u0E40\u0E2A\u0E23\u0E34\u0E21:", "\u0E40\u0E2A\u0E23\u0E34\u0E21 :" };   // สกิลเลเวล, สกิล:, เสริม:
        static bool ThaiEnd(Cand c) { string t = c.Th.TrimEnd(); return t.Length > 0 && t[t.Length - 1] >= '\u0E00' && t[t.Length - 1] <= '\u0E7F'; }
        class Row { public int[] B; public bool[,] M; public int Bh, Q, Heard; public double W, FirstCost; public List<Cand> Short, Pool; public Cand First; public System.Threading.Tasks.Task<string> Thai; public RowNote Note; public RuneReward Fixed; public bool New, TailUnsure; }
        public static List<RowNote> Notes;   // set by --runes-book: every row of the next Read is noted here

        // our drawing scaled by k, laid over the ink with right ends and middles together; 2 px cells, blurred one cell
        static double Overlay(bool[,] ink, bool[,] txt, double k)
        {
            int ih = ink.GetLength(0), iw = ink.GetLength(1), th = Math.Max(1, (int)Math.Round(txt.GetLength(0) * k)), tw = Math.Max(1, (int)Math.Round(txt.GetLength(1) * k));
            int W = Math.Max(iw, tw) + 4, H = Math.Max(ih, th) + 4, cw = (W + 1) / 2, ch = (H + 1) / 2;
            var a = new double[ch * cw]; var b = new double[ch * cw];
            int ay = (H - ih) / 2, by = (H - th) / 2;
            for (int y = 0; y < ih; y++) for (int x = 0; x < iw; x++) if (ink[y, x]) a[((ay + y) / 2) * cw + (W - 2 - iw + x) / 2] += 1;
            int sh = txt.GetLength(0), sw = txt.GetLength(1);
            for (int y = 0; y < th; y++) for (int x = 0; x < tw; x++) if (txt[Math.Min(sh - 1, (int)(y / k)), Math.Min(sw - 1, (int)(x / k))]) b[((by + y) / 2) * cw + (W - 2 - tw + x) / 2] += 1;
            return 1 - Cos(Blur(a, cw, ch), Blur(b, cw, ch));
        }
        static double[] Blur(double[] g, int w, int h)
        {
            var o = new double[g.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                double s = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int yy = y + dy, xx = x + dx; if (yy >= 0 && yy < h && xx >= 0 && xx < w) s += g[yy * w + xx] * (dx == 0 && dy == 0 ? 2 : 1); }
                o[y * w + x] = s;
            }
            return o;
        }
        static void Ascii(StringBuilder sb, bool[,] m)
        {
            for (int y = 0; y < m.GetLength(0); y++) { var l = new StringBuilder(); for (int x = 0; x < m.GetLength(1); x += 2) l.Append(m[y, x] || (x + 1 < m.GetLength(1) && m[y, x + 1]) ? '#' : '.'); sb.AppendLine(l.ToString()); }
        }
        static void Close(int[,] runs, int y, int s, int last, int cnt, int minLen, ref int best)
        {
            if (s < 0) return;
            int len = last - s + 1;
            if (len >= minLen && cnt >= len * 0.45 && len > best)   /* 0.55 lost a darker bar (17 Dec page6 row 5: 45-55 %) */ { best = len; runs[y, 0] = s; runs[y, 1] = last; }
        }

        // text drawn white on black, cropped to its ink. The page shows English in small caps ("ORB OF TRANSMUTATION",
        // capitals a size bigger), Thai as is: lower-case runs are drawn as capitals at 0.78 of the size, on one baseline.
        static bool[,] Draw(string s)
        {
            using (var big = new SD.Font(FontName, 24f, FontBold ? SD.FontStyle.Bold : SD.FontStyle.Regular, SD.GraphicsUnit.Pixel))
            using (var small = new SD.Font(FontName, 24f * 0.78f, FontBold ? SD.FontStyle.Bold : SD.FontStyle.Regular, SD.GraphicsUnit.Pixel))
            using (var thai = thaiFamily != null ? new SD.Font(thaiFamily, 24f * (float)Env("POE2T_RTSIZE", 1.0), FontBold ? SD.FontStyle.Bold : SD.FontStyle.Regular, SD.GraphicsUnit.Pixel) : null)
            using (var fmt = (SD.StringFormat)SD.StringFormat.GenericTypographic.Clone())
            {
                fmt.FormatFlags |= SD.StringFormatFlags.MeasureTrailingSpaces;
                // runs: (text, small?)
                var segs = new List<KeyValuePair<string, int>>();
                foreach (char ch in s)
                {
                    // ("1x" keeps its small x)
                    bool lo = ch >= 'a' && ch <= 'z' && !(ch == 'x' && segs.Count > 0 && segs.Count <= 2 && char.IsDigit(segs[segs.Count - 1].Key[segs[segs.Count - 1].Key.Length - 1]));
                    int sm = lo ? 1 : thai != null && ch >= '\u0E00' && ch <= '\u0E7F' ? 2 : ch == ' ' && segs.Count > 0 ? segs[segs.Count - 1].Value : 0;
                    string t = sm == 1 ? char.ToUpperInvariant(ch).ToString() : ch.ToString();
                    if (segs.Count > 0 && segs[segs.Count - 1].Value == sm) segs[segs.Count - 1] = new KeyValuePair<string, int>(segs[segs.Count - 1].Key + t, sm);
                    else segs.Add(new KeyValuePair<string, int>(t, sm));
                }
                Func<SD.Font, float> asc = f => f.Size * f.FontFamily.GetCellAscent(SD.FontStyle.Regular) / f.FontFamily.GetEmHeight(SD.FontStyle.Regular);
                float total = 0;
                using (var tmp = new SD.Bitmap(1, 1)) using (var g0 = SD.Graphics.FromImage(tmp)) foreach (var sg in segs) total += g0.MeasureString(sg.Key, sg.Value == 1 ? small : sg.Value == 2 ? thai : big, 10000, fmt).Width;
                int w = (int)Math.Ceiling(total) + 16, h = 90;
                using (var bmp = new SD.Bitmap(w, h, SD.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = SD.Graphics.FromImage(bmp))
                    {
                        g.Clear(SD.Color.Black); g.TextRenderingHint = SD.Text.TextRenderingHint.AntiAliasGridFit;
                        float x = 6, baseY = 24 + asc(big);
                        foreach (var sg in segs)
                        {
                            var f = sg.Value == 1 ? small : sg.Value == 2 ? thai : big;
                            g.DrawString(sg.Key, f, SD.Brushes.White, x, baseY - asc(f), fmt);
                            x += g.MeasureString(sg.Key, f, 10000, fmt).Width;
                        }
                    }
                    var data = bmp.LockBits(new SD.Rectangle(0, 0, w, h), SD.Imaging.ImageLockMode.ReadOnly, SD.Imaging.PixelFormat.Format32bppArgb);
                    var px = new byte[data.Stride * h]; System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
                    int st = data.Stride; bmp.UnlockBits(data);
                    int x0 = w, x1 = -1, y0 = h, y1 = -1;
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                        if (px[y * st + x * 4 + 1] > 110) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                    if (x1 < 0) return new bool[1, 1];
                    var m = new bool[y1 - y0 + 1, x1 - x0 + 1];
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) m[y - y0, x - x0] = px[y * st + x * 4 + 1] > 110;
                    return m;
                }
            }
        }
        static double[] Grid(bool[,] m)
        {
            int h = m.GetLength(0), w = m.GetLength(1); var g = new double[GH * GW];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (m[y, x]) g[Math.Min(GH - 1, y * GH / h) * GW + Math.Min(GW - 1, x * GW / w)] += 1;
            var o = new double[g.Length];
            for (int y = 0; y < GH; y++) for (int x = 0; x < GW; x++) { double s = 0; for (int d = -BL; d <= BL; d++) { int xx = x + d; if (xx >= 0 && xx < GW) s += g[y * GW + xx]; } o[y * GW + x] = s; }
            return o;
        }
        static double Cos(double[] a, double[] b)
        {
            double ab = 0, aa = 0, bb = 0;
            for (int i = 0; i < a.Length; i++) { ab += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
            return aa == 0 || bb == 0 ? 0 : ab / Math.Sqrt(aa * bb);
        }
    }
}
