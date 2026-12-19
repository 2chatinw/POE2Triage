// RuneIcons: the rune icons left of each reward on the "ชุดรูปอักขระ" page (owner 19 Dec: "the pictures on the left never change").
// Each icon is a framed square (~33 px at 1080p, 40.6 px apart) starting at the page's left; a row of 5–6 icons puts them on a line of
// their own above the name. Each icon -> the nearest glyph of data/runebook.json; the row's glyphs in order = a key -> the reward the
// owner's pictures showed for that key (the book, built with --runes-book from test/runes/book/*.png + test/runes/book-labels.txt).
// A key not in the book = a set never seen: the name is read from the text as before and the strip says so (owner: tell me every time).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Poe2Triage
{
    class RuneTile { public int X, Y, Size; public double Score; }

    static class RuneIcons
    {
        public const int GN = 12;                     // feature grid (GN x GN cells over the icon's inside)
        public const double Same = 0.75;              // a glyph matches its prototype at least this well
        public static List<float[]> Glyphs = new List<float[]>();
        public static Dictionary<string, string[]> Book = new Dictionary<string, string[]>();   // key "3.7.12" -> "1|Greater Exalted Orb" ("-" = no price: gems, uniques)

        public static void Load(string dataDir)
        {
            Glyphs = new List<float[]>(); Book = new Dictionary<string, string[]>();
            try
            {
                var f = Path.Combine(dataDir, "runebook.json"); if (!File.Exists(f)) return;
                var o = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(f, Encoding.UTF8));
                foreach (string s in (object[])o["glyphs"]) Glyphs.Add(s.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray());
                foreach (var kv in (Dictionary<string, object>)o["book"]) Book[kv.Key] = ((object[])kv.Value).Select(Convert.ToString).ToArray();
            }
            catch (Exception ex) { Log.Write("runebook: " + ex.Message); Glyphs = new List<float[]>(); Book = new Dictionary<string, string[]>(); }
        }

        static double In(int inside, int line) { return Math.Max(0, Math.Min(inside - line, 80)); }

        // a framed square with its left frame line at x, top frame line at y, the right/bottom lines sz further: dark lines, lighter both sides
        public static double Frame(Func<int, int, int> lum, int W, int H, int x, int y, int sz)
        {
            if (x < 4 || y < 4 || x + sz + 4 >= W || y + sz + 4 >= H) return 0;
            // each side on its own: letters have upright strokes but no square around them; a faint ("not found yet") icon has weak sides
            // against the icon's light inside only: the first row's icons touch the dark gap above them (no light outside)
            double l = 0, r = 0, u = 0, d = 0; int n = 0;
            for (int t = 3; t <= sz - 3; t++)
            {
                int yy = y + t, xx = x + t;
                l += In(lum(x + 3, yy), Math.Min(lum(x, yy), Math.Min(lum(x - 1, yy), lum(x + 1, yy))));
                r += In(lum(x + sz - 3, yy), Math.Min(lum(x + sz, yy), Math.Min(lum(x + sz - 1, yy), lum(x + sz + 1, yy))));
                u += In(lum(xx, y + 3), Math.Min(lum(xx, y), Math.Min(lum(xx, y - 1), lum(xx, y + 1))));
                d += In(lum(xx, y + sz - 3), Math.Min(lum(xx, y + sz), Math.Min(lum(xx, y + sz - 1), lum(xx, y + sz + 1))));
                n++;
            }
            return Math.Min(Math.Min(l, r), Math.Min(u, d)) / n;
        }

        // the page's icon columns: the first icon's left frame x0 and the step between icons, the same on every row (owner's 18 pictures:
        // searching each row on its own found half icons). Also each row's icon line (the name's own line, or the line above it).
        public static double[] Grid(Func<int, int, int> lum, int W, int H, List<int[]> stack, int left, double s)
        {
            int sz = (int)Math.Round(32 * s), xa = left - (int)(12 * s), xb = left + (int)(16 * s);
            double bestS = -1; int bx = left;
            for (int x = xa; x <= xb; x++)
            {
                double sum = 0;
                foreach (var bar in stack) sum += RowY(lum, W, H, bar, x, sz, s).Score;
                if (sum > bestS) { bestS = sum; bx = x; }
            }
            var ys = stack.Select(bar => RowY(lum, W, H, bar, bx, sz, s)).ToList();
            double bp = 40.6 * s, bpS = -1;
            for (double p = 39.4 * s; p <= 41.8 * s; p += 0.1 * s)
            {
                double sum = 0;
                foreach (var t in ys)
                {
                    if (t.Score < 25) continue;
                    for (int k = 1; k <= 3; k++) { double m = 0; for (int dy = -1; dy <= 1; dy++) m = Math.Max(m, Frame(lum, W, H, bx + (int)Math.Round(k * p), t.Y + dy, sz)); sum += m; }
                }
                if (sum > bpS) { bpS = sum; bp = p; }
            }
            return new double[] { bx, bp };
        }
        // the first icon's frame at x on this row: on the name's own line, or the line above it (two-line rows)
        static RuneTile RowY(Func<int, int, int> lum, int W, int H, int[] bar, int x, int sz, double s)
        {
            // the own line first: the line above a one-line row is the row before it
            RuneTile best = null;
            foreach (var ys in new[] { new[] { bar[0] - 3, bar[0] + 9 }, new[] { bar[0] - (int)(48 * s), bar[0] - (int)(28 * s) } })
            {
                for (int y = ys[0]; y <= ys[1]; y++) { double f = Frame(lum, W, H, x, y, sz); if (best == null || f > best.Score) best = new RuneTile { X = x, Y = y, Size = sz, Score = f }; }
                if (best.Score >= 25) return best;
                best = null;
            }
            return new RuneTile { X = x, Y = bar[0], Size = sz, Score = 0 };
        }

        // the icons of one row, on the page's columns (grid = {x0, step})
        public static List<RuneTile> Tiles(Func<int, int, int> lum, int W, int H, int[] bar, double[] grid, double s, StringBuilder log)
        {
            var res = new List<RuneTile>(); const double th = 25;
            int sz = (int)Math.Round(32 * s);
            var first = RowY(lum, W, H, bar, (int)grid[0], sz, s);
            if (first.Score < th) return res;
            for (int k = 0; k < 8; k++)
            {
                RuneTile nb = null; int ex = (int)grid[0] + (int)Math.Round(k * grid[1]);
                for (int y = first.Y - 1; y <= first.Y + 1; y++)
                    for (int x = ex - 2; x <= ex + 2; x++)
                    {
                        double f = Frame(lum, W, H, x, y, sz);
                        if (nb == null || f > nb.Score) nb = new RuneTile { X = x, Y = y, Size = sz, Score = f };
                    }
                if (log != null) log.AppendLine("   icon " + k + " at " + nb.X + "," + nb.Y + " frame " + nb.Score.ToString("0.0"));
                if (nb.Score < th) break;
                res.Add(nb);
            }
            // the row's height from all its icons together (one icon alone was sometimes taken 5 px high, at the bar's own edge)
            if (res.Count > 1)
            {
                int by = first.Y; double bs = -1;
                for (int y = first.Y - 6; y <= first.Y + 6; y++) { double sum = res.Sum(t => Frame(lum, W, H, t.X, y, sz)); if (sum > bs) { bs = sum; by = y; } }
                foreach (var t in res) t.Y = by;
            }
            return res;
        }

        // the icon's inside: how much darker than its own paper each cell is, mean 0, length 1
        public static float[] Feature(Func<int, int, int> lum, RuneTile t, int dx, int dy)
        {
            int m = Math.Max(3, (int)Math.Round(t.Size * 0.1)), x0 = t.X + m + dx, y0 = t.Y + m + dy, n = t.Size - 2 * m + 1;
            var ls = new List<int>(n * n);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) ls.Add(lum(x0 + x, y0 + y));
            var srt = ls.OrderBy(v => v).ToList(); int paper = srt[srt.Count * 8 / 10];
            var v2 = new float[GN * GN]; var cnt = new int[GN * GN];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int c = (y * GN / n) * GN + x * GN / n; v2[c] += Math.Max(0, paper - ls[y * n + x]); cnt[c]++;
            }
            double mean = 0; for (int i = 0; i < v2.Length; i++) { v2[i] /= Math.Max(1, cnt[i]); mean += v2[i]; }
            mean /= v2.Length; double l2 = 0;
            for (int i = 0; i < v2.Length; i++) { v2[i] -= (float)mean; l2 += v2[i] * v2[i]; }
            l2 = Math.Sqrt(l2); if (l2 < 1e-6) return v2;
            for (int i = 0; i < v2.Length; i++) v2[i] = (float)(v2[i] / l2);
            return v2;
        }
        public static double Dot(float[] a, float[] b) { double s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * b[i]; return s; }

        // the icon's features at small shifts (the frame is found to a pixel or two)
        public static List<float[]> Shifts(Func<int, int, int> lum, RuneTile t)
        {
            var l = new List<float[]>();
            for (int dy = -3; dy <= 3; dy++) for (int dx = -2; dx <= 2; dx++) l.Add(Feature(lum, t, dx, dy));
            return l;
        }
        public static double Match(List<float[]> shifts, float[] proto) { return shifts.Max(f => Dot(f, proto)); }

        // the row's key: glyph numbers in order; "?" where an icon is like none of the book's glyphs
        public static string Key(Func<int, int, int> lum, List<RuneTile> tiles, out double worst)
        {
            worst = 1; var parts = new List<string>();
            foreach (var t in tiles)
            {
                var sh = Shifts(lum, t); int bi = -1; double bs = -1;
                for (int g = 0; g < Glyphs.Count; g++) { double d = Match(sh, Glyphs[g]); if (d > bs) { bs = d; bi = g; } }
                worst = Math.Min(worst, bs);
                parts.Add(bs >= Same ? bi.ToString(CultureInfo.InvariantCulture) : "?");
            }
            return string.Join(".", parts);
        }
    }
}
