// Finds the game's item tooltip in a screen capture: the name header (two long frame lines) and the
// rows of blue mod text under it, so the overlay can be drawn right next to each line.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Poe2Triage
{
    class TextRow { public int Top, Bottom, X0, X1; public double Y; public int Count; public bool[,] Ink; }   // Ink[y, x] = mod-text pixel

    class Layout
    {
        public int Left, Right, HeaderTop, HeaderBottom;   // pixels in the captured image
        public int TopStripEnd, BottomStripStart;          // rows (inclusive) of the header frame we copy into our band
        public Color[] HeaderColumn;                        // header colours top..bottom, sampled near the left edge
        public List<TextRow> Lines = new List<TextRow>();   // the explicit mod lines, in order
        public double Pitch;
        public string Why;
    }

    static class Detect
    {
        class Px
        {
            public int W, H, Stride; public byte[] D;
            public void Get(int x, int y, out int r, out int g, out int b) { int i = y * Stride + x * 4; b = D[i]; g = D[i + 1]; r = D[i + 2]; }
        }

        static Px Lock(Bitmap bmp)
        {
            var bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var p = new Px { W = bmp.Width, H = bmp.Height, Stride = bd.Stride, D = new byte[bd.Stride * bmp.Height] };
            Marshal.Copy(bd.Scan0, p.D, 0, p.D.Length);
            bmp.UnlockBits(bd);
            return p;
        }

        // the coloured frame lines of a rare (gold) / magic (blue) header
        static bool Frame(int r, int g, int b)
        {
            int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
            int lum = (r * 299 + g * 587 + b * 114) / 1000;
            return lum >= 50 && lum <= 235 && mx - mn >= 22;
        }

        // the lavender text of mods (about #8888FF)
        // (measured in game 17 Dec: text core ~140,140,220 — red and green equal; socket icons and portals are a purer blue)
        static bool Blue(int r, int g, int b) { return b >= 150 && b - r >= 45 && r >= 80 && Math.Abs(r - g) <= 28; }

        class Run { public int Y, X0, X1; }
        class Band { public int Top, Bottom, X0, X1; public Band Edge; }   // Edge: made-up top line at the screen edge, for this bottom line

        public static Layout Find(Bitmap bmp, Point cursor, int wantLines, StringBuilder log)
        {
            var all = FindAll(bmp, cursor, wantLines, log);
            return all.Count == 0 ? null : all[0];
        }

        // every tooltip on screen with the right number of mod lines, nearest the cursor first
        // (the game shows the equipped item's tooltip beside the hovered one when comparing)
        // just the item-name headers (no mod rows), for the "working on it" light while the copy is still running
        public static List<Layout> Headers(Bitmap bmp, Point cursor) { return FindAll(bmp, cursor, 0, null, true); }

        public static List<Layout> FindAll(Bitmap bmp, Point cursor, int wantLines, StringBuilder log, bool headersOnly = false)
        {
            var cands = new List<KeyValuePair<double, Layout>>();
            var p = Lock(bmp);
            int minRun = Math.Max(160, p.H / 6);
            // 1. long horizontal frame runs
            var runs = new List<Run>();
            // a frame line keeps one colour all the way along; the game world behind it changes, so a run
            // only goes on while each pixel stays close to the run's average colour (17 Dec: dirt ground made
            // one 400-row "band" without this)
            for (int y = 0; y < p.H; y++)
            {
                int start = -1, gap = 0, r, g, b, fn = 0, pr = 0, pg = 0, pb = 0; long sr = 0, sg = 0, sb = 0;
                for (int x = 0; x <= p.W; x++)
                {
                    bool f = false, near = false;
                    if (x < p.W)
                    {
                        p.Get(x, y, out r, out g, out b); f = Frame(r, g, b);
                        near = f && fn > 0 && Math.Abs(r - sr / fn) + Math.Abs(g - sg / fn) + Math.Abs(b - sb / fn) <= 70;
                    }
                    else r = g = b = 0;
                    if (f && (start < 0 || near)) { if (start < 0) { start = x; fn = 0; sr = sg = sb = 0; } gap = 0; fn++; sr += r; sg += g; sb += b; pr = r; pg = g; pb = b; continue; }
                    if (start >= 0)
                    {
                        gap++;
                        if (gap > 2 || x == p.W || f)
                        {
                            int end = x - gap;
                            if (end - start + 1 >= minRun) runs.Add(new Run { Y = y, X0 = start, X1 = end });
                            start = -1; gap = 0;
                            if (f) { start = x; fn = 1; sr = r; sg = g; sb = b; pr = r; pg = g; pb = b; }
                        }
                    }
                }
            }
            // 2. group runs of neighbouring rows into bands
            var bands = new List<Band>();
            foreach (var ru in runs)
            {
                var bd = bands.FirstOrDefault(x => ru.Y - x.Bottom <= 2 && ru.Y >= x.Top && Math.Min(ru.X1, x.X1) - Math.Max(ru.X0, x.X0) >= 0.8 * Math.Min(ru.X1 - ru.X0, x.X1 - x.X0));
                if (bd != null) { bd.Bottom = ru.Y; bd.X0 = Math.Min(bd.X0, ru.X0); bd.X1 = Math.Max(bd.X1, ru.X1); }
                else bands.Add(new Band { Top = ru.Y, Bottom = ru.Y, X0 = ru.X0, X1 = ru.X1 });
            }
            bands = bands.Where(x => x.Bottom - x.Top <= 10).ToList();   // frame lines are thin
            if (log != null) log.AppendLine("frame bands: " + string.Join("  ", bands.Select(x => x.X0 + ".." + x.X1 + "@" + x.Top + "-" + x.Bottom)));
            // 3. header = a band with another band of the same width 20..120 px under it, and mod text below
            // the two lines of one header lie over each other; an end may be hidden behind something drawn on
            // top of the game (or the ornamented corners), so they only have to overlap most of the way
            Func<Band, Band, bool> pair = (a, c) =>
            {
                int dy = c.Top - a.Bottom;
                int ov = Math.Min(a.X1, c.X1) - Math.Max(a.X0, c.X0), len = Math.Max(a.X1 - a.X0, c.X1 - c.X0);
                return !(dy < 18 || dy > 130 || ov < 0.6 * len || (a.Bottom - a.Top) + (c.Bottom - c.Top) < 2);   // thin single lines = underlined words
            };
            // a tooltip pushed against the top of the screen has its top line at y 0..4, often hidden behind something
            // drawn over the game (17 Dec: the build overlay's Act strip) -> also try the screen edge as its top line
            var tops = new List<Band>(bands);
            // (bottom line ≥2 rows: a magic item's one-line name bar has a thin one)
            foreach (var c in bands)
                if (c.Top >= 18 && c.Top <= 75 && c.Bottom - c.Top >= 1) tops.Add(new Band { Top = 0, Bottom = 0, X0 = c.X0, X1 = c.X1, Edge = c });
            foreach (var a in tops)
                foreach (var c in bands)
                {
                    if (a.Edge != null ? a.Edge != c : !pair(a, c)) continue;
                    // the nearest line above is the header's top; one further up belongs to something else (17 Dec: the
                    // stash grid's top line + a shield's header bottom made a 94 px header and a giant overlay)
                    if (a.Edge == null && bands.Any(d => d != a && d.Top > a.Bottom && pair(d, c))) continue;
                    // a line that is itself the top of a header below is not this header's bottom (17 Dec: the stash
                    // tab bar + a ring's header top made a 106 px "header" and a giant overlay)
                    if (bands.Any(d => d != c && pair(c, d))) continue;
                    // the lower frame line is centred on the tooltip; the upper one can run on into the game's own HUD
                    int mid = (c.X0 + c.X1) / 2, half = Math.Max(c.X1 - mid, Math.Min(Math.Abs(a.X1 - mid), Math.Abs(mid - a.X0)));
                    // the gold ornaments at each end of the line change colour, so the runs stop short of them by
                    // ~0.4 × header height (measured on 4 tooltips, 17 Dec)
                    half += (int)Math.Round(0.4 * (c.Bottom + 1 - a.Top));
                    var lay = new Layout { Left = mid - half, Right = mid + half, HeaderTop = a.Top, HeaderBottom = Math.Min(p.H - 1, c.Bottom + 1) };
                    lay.TopStripEnd = Math.Min(a.Bottom + 2, c.Top - 1); lay.BottomStripStart = Math.Max(c.Top - 1, lay.TopStripEnd + 1);
                    if (!headersOnly && !Rows(p, lay, wantLines, log)) continue;
                    double cx = (lay.Left + lay.Right) / 2.0, cy = headersOnly ? lay.HeaderBottom + 150 : (lay.HeaderTop + lay.Lines.Last().Y) / 2.0;
                    double dist = Math.Abs(cursor.X - cx) + Math.Abs(cursor.Y - cy) * 0.5;
                    if (!cands.Any(q => Math.Abs(q.Value.Left - lay.Left) < 30 && Math.Abs(q.Value.HeaderTop - lay.HeaderTop) < 10)) cands.Add(new KeyValuePair<double, Layout>(dist, lay));
                }
            var list = cands.OrderBy(q => q.Key).Select(q => q.Value).ToList();
            foreach (var best in list)
            {
                // header colours, sampled a little inside the left edge (average of a few columns)
                int n = best.HeaderBottom - best.HeaderTop + 1;
                best.HeaderColumn = new Color[n];
                for (int i = 0; i < n; i++)
                {
                    int sr = 0, sg = 0, sb = 0, k = 0;
                    int sx = best.Left + (best.Right - best.Left) / 8;
                    for (int x = sx; x < sx + 20 && x < p.W; x++) { int r, g, b; p.Get(x, best.HeaderTop + i, out r, out g, out b); sr += r; sg += g; sb += b; k++; }
                    best.HeaderColumn[i] = k == 0 ? Color.Black : Color.FromArgb(sr / k, sg / k, sb / k);
                }
                foreach (var t in best.Lines)
                {
                    int h = t.Bottom - t.Top + 1, w = t.X1 - t.X0 + 1; t.Ink = new bool[h, w];
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int r, g, b; p.Get(t.X0 + x, t.Top + y, out r, out g, out b); t.Ink[y, x] = Blue(r, g, b); }
                }
            }
            return list;
        }

        static bool Rows(Px p, Layout lay, int want, StringBuilder log)
        {
            int x0 = Math.Max(0, lay.Left + 3), x1 = Math.Min(p.W - 1, lay.Right - 3);
            var rows = new List<TextRow>();
            var xs = new List<int>();
            double mid = (lay.Left + lay.Right) / 2.0; int maxGap = Math.Max(14, (lay.HeaderBottom - lay.HeaderTop) / 2);
            TextRow cur = null; int lastText = lay.HeaderBottom, gapRows = 0;
            int maxScan = Math.Min(p.H - 1, lay.HeaderBottom + p.H);
            for (int y = lay.HeaderBottom + 2; y <= maxScan; y++)
            {
                int cnt = 0, mn = int.MaxValue, mx = -1, r, g, b;
                // only the text around the middle counts: walk out from the centre while the gaps stay word-sized
                xs.Clear();
                // keywords such as "น้ำแข็ง" are drawn in their own colour: bright pixels of any colour bridge the gap
                for (int x = x0; x <= x1; x++) { p.Get(x, y, out r, out g, out b); if (Blue(r, g, b) || Math.Max(r, Math.Max(g, b)) >= 150) xs.Add(x); }
                if (xs.Count >= 2)
                {
                    int ci = 0; double bestD = double.MaxValue;
                    for (int i = 0; i < xs.Count; i++) { double dd = Math.Abs(xs[i] - mid); if (dd < bestD) { bestD = dd; ci = i; } }
                    if (bestD <= maxGap * 2)
                    {
                        int lo = ci, hi = ci;
                        while (lo > 0 && xs[lo] - xs[lo - 1] <= maxGap) lo--;
                        while (hi < xs.Count - 1 && xs[hi + 1] - xs[hi] <= maxGap) hi++;
                        for (int i = lo; i <= hi; i++) { p.Get(xs[i], y, out r, out g, out b); if (Blue(r, g, b)) { cnt++; if (xs[i] < mn) mn = xs[i]; mx = Math.Max(mx, xs[i]); } }
                        if (cnt >= 2) { mn = Math.Min(mn, xs[lo]); mx = Math.Max(mx, xs[hi]); }
                    }
                }
                if (cnt >= 2)
                {
                    if (cur == null || y - cur.Bottom > 3) { cur = new TextRow { Top = y, Bottom = y, X0 = mn, X1 = mx }; rows.Add(cur); cur.Y = 0; }
                    cur.Bottom = y; cur.X0 = Math.Min(cur.X0, mn); cur.X1 = Math.Max(cur.X1, mx);
                    cur.Y += (double)y * cnt; cur.Count += cnt;
                    lastText = y; gapRows = 0;
                }
                else if (++gapRows > 260) break;   // far below the last text: the tooltip has ended
            }
            foreach (var t in rows) t.Y = t.Y / Math.Max(1, t.Count);
            // tooltip text is centred under the name; blue things in the game world (portals, orbs) are not
            double cx = (lay.Left + lay.Right) / 2.0, tol = Math.Max(14, (lay.Right - lay.Left) * 0.035);
            // the line step the header size gives: a one-line name bar is ~1.07 line steps tall, a two-line one ~1.8 (17 Dec)
            int hh0 = lay.HeaderBottom - lay.HeaderTop;
            double est = hh0 < 45 ? hh0 / 1.07 : hh0 / 1.8;
            // a mod line is wider than ~2 line steps ("Strength +9" is ~3.3); a blue item icon just under the tooltip is
            // not (17 Dec: a magic ring at the top of the screen took a 35 px icon in the stash as its last mod row)
            rows = rows.Where(t => t.Bottom - t.Top >= 4 && t.Count >= 12 && Math.Abs((t.X0 + t.X1) / 2.0 - cx) <= tol && t.X1 - t.X0 >= est * 1.8).ToList();
            if (rows.Count == 0) return false;
            // split rows that are two lines glued together by Thai vowel marks
            var hs = rows.Select(t => t.Bottom - t.Top + 1).OrderBy(h => h).ToList();
            double medH = hs[hs.Count / 2];
            // a long gap means we have left the tooltip (bits of blue further down are something else)
            for (int i = 1; i < rows.Count; i++) if (rows[i].Top - rows[i - 1].Bottom > medH * 4) { rows = rows.Take(i).ToList(); break; }
            var split = new List<TextRow>();
            foreach (var t in rows)
            {
                // two glued lines are a line step + a line tall; one line with marks above and below is not (17 Dec: a 26 px
                // spear row was cut in two)
                int h = t.Bottom - t.Top + 1, parts = (int)Math.Round((h - medH) / est) + 1;
                if (parts >= 2 && h > est * 1.15)
                    for (int i = 0; i < parts; i++)
                        split.Add(new TextRow { Top = t.Top + h * i / parts, Bottom = t.Top + h * (i + 1) / parts - 1, X0 = t.X0, X1 = t.X1, Y = t.Top + h * (i + 0.5) / parts, Count = t.Count / parts });
                else split.Add(t);
            }
            rows = split;
            var gaps = new List<double>();
            for (int i = 1; i < rows.Count; i++) gaps.Add(rows[i].Y - rows[i - 1].Y);
            double pitch = gaps.Count > 0 ? gaps.OrderBy(g => g).ElementAt(gaps.Count / 2) : medH * 1.5;
            // a line hidden behind something the game draws on top (its ALT/CTRL hint box) leaves a gap of two
            // line steps; section dividers are only ~1.3 steps. Put a row back where the hidden line is.
            double step = gaps.Count > 0 ? gaps.OrderBy(g => g).ElementAt(gaps.Count / 4) : pitch;   // the plain line step
            for (int i = rows.Count - 1; i >= 1; i--)
            {
                double gap = rows[i].Y - rows[i - 1].Y;
                if (gap < step * 1.75 || gap > step * 2.3) continue;
                double y = (rows[i].Y + rows[i - 1].Y) / 2; int hh = (int)(medH / 2);
                rows.Insert(i, new TextRow { Top = (int)y - hh, Bottom = (int)y + hh, X0 = Math.Min(rows[i].X0, rows[i - 1].X0), X1 = Math.Max(rows[i].X1, rows[i - 1].X1), Y = y, Count = 0 });
            }
            if (rows.Count > gaps.Count + 1) { gaps.Clear(); for (int i = 1; i < rows.Count; i++) gaps.Add(rows[i].Y - rows[i - 1].Y); pitch = gaps.OrderBy(g => g).ElementAt(gaps.Count / 2); }
            // explicit block = the last group of lines (a section divider makes a bigger gap)
            int s = rows.Count - 1;
            // a few rows give a poor median: a divider gap (~1.3 steps) then counts as a step, so use the plain step too
            // with only two rows (magic ring: implicit + one mod) both "steps" are the divider gap itself, so also use est
            double brk = Math.Min(Math.Min(pitch, step), est) * 1.2;
            while (s > 0 && rows[s].Y - rows[s - 1].Y <= brk) s--;
            var block = rows.Skip(s).ToList();
            // too few rows in the last group: it may be a blue item icon under the tooltip (17 Dec: magic amulet at the
            // top of the screen) -> take the last earlier group with exactly the right number of rows
            if (block.Count < want)
                for (int e = s - 1; e >= 0; )
                {
                    int b0 = e; while (b0 > 0 && rows[b0].Y - rows[b0 - 1].Y <= brk) b0--;
                    if (e - b0 + 1 == want) { block = rows.Skip(b0).Take(want).ToList(); break; }
                    e = b0 - 1;
                }
            if (block.Count > want)
            {
                // a long line wrapped onto two rows: merge the widest row with the one under it
                while (block.Count > want && want > 0 && block.Count - want <= 2)
                {
                    int wi = 0; for (int i = 1; i < block.Count - 1; i++) if (block[i].X1 - block[i].X0 > block[wi].X1 - block[wi].X0) wi = i;
                    var a = block[wi]; var c = block[wi + 1];
                    block[wi] = new TextRow { Top = a.Top, Bottom = c.Bottom, X0 = Math.Min(a.X0, c.X0), X1 = Math.Max(a.X1, c.X1), Y = (a.Y + c.Y) / 2, Count = a.Count + c.Count };
                    block.RemoveAt(wi + 1);
                }
                if (block.Count > want) return false;   // more mod rows than mods: some other tooltip (17 Dec: magic ring took the last 2 rows of a compared rare)
            }
            else if (block.Count < want && rows.Count >= want) block = rows.Skip(rows.Count - want).ToList();
            if (log != null) log.AppendLine("  rows: " + string.Join(" ", rows.Select(t => (int)t.Y + "[" + t.X0 + "-" + t.X1 + " h" + (t.Bottom - t.Top + 1) + "]")));
            if (log != null) log.AppendLine("header " + lay.Left + ".." + lay.Right + " y " + lay.HeaderTop + ".." + lay.HeaderBottom + ": " + rows.Count + " blue rows, pitch " + pitch.ToString("0.0") + ", block " + block.Count + "/" + want);
            if (block.Count != want) return false;
            lay.Lines = block; lay.Pitch = pitch;
            return true;
        }
    }
}
