// Order: work out which mod line sits on which row of the game's tooltip.
// The game's copy (Ctrl+C and Ctrl+Alt+C alike, Thai client 17 Dec) lists mods by prefix/suffix, but the tooltip
// shows them in its own stat order. So we draw each line's text ourselves and compare it with the ink of each
// row on screen (shape + width), then pick the pairing with the best total match.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SD = System.Drawing;

namespace Poe2Triage
{
    static class Order
    {
        const int GH = 6, GW = 96;   // comparison grid
        static double WW = Env("POE2T_WW", 0.5); static int BL = (int)Env("POE2T_BL", 2);
        static double Env(string k, double d) { double v; return double.TryParse(Environment.GetEnvironmentVariable(k), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : d; }

        // Of the tooltips found, take the one whose rows look most like this item's mod lines, and put the
        // lines in that tooltip's order. Runs off the UI thread (System.Drawing only).
        public static Layout Pick(Result r, List<Layout> cands, StringBuilder log)
        {
            if (cands == null || cands.Count == 0) return null;
            if (r.Lines.Count < 1) return cands[0];
            Layout best = null; int[] bestPick = null; double bestCost = double.MaxValue;
            var txt = r.Lines.Select(l => Draw(l.Text)).ToList();
            foreach (var lay in cands)
            {
                if (lay.Lines.Count != r.Lines.Count || lay.Lines.Any(t => t.Ink == null)) continue;
                double cost; var pick = Match(r, lay, txt, out cost);
                if (log != null) log.AppendLine("match x " + lay.Left + " y " + lay.HeaderTop + ": " + cost.ToString("0.000", CultureInfo.InvariantCulture));
                if (cost < bestCost - 0.02) { bestCost = cost; best = lay; bestPick = pick; }
            }
            if (best == null) return cands[0];
            // right tooltips matched at 0.11–0.23 (20 real captures), other items' tooltips at 0.29–0.51: a poor best
            // match means the hovered tooltip was not found, so show the side panel instead of a wrong overlay.
            // Short lines full of digits match worse (game's Thai letters are as tall as its digits, Tahoma's are not:
            // "มานาสูงสุด +126" 0.385, a charm 0.32), so the tooltip nearest the cursor may go up to 0.42 (17 Dec)
            if (bestCost > (best == cands[0] ? 0.42 : 0.30)) { if (log != null) log.AppendLine("no tooltip matches well enough"); return null; }
            if (!r.InGameOrder) r.Lines = bestPick.Select(j => r.Lines[j]).ToList();
            return best;
        }

        // average cost per row of the best pairing rows -> lines
        static int[] Match(Result r, Layout lay, List<bool[,]> txt, out double avg)
        {
            int n = r.Lines.Count;
            var rowG = lay.Lines.Select(t => Grid(t.Ink)).ToList();
            var rowW = lay.Lines.Select(t => (double)(t.X1 - t.X0 + 1)).ToList();
            var txtG = txt.Select(m => Grid(m)).ToList();
            var txtW = txt.Select(m => (double)m.GetLength(1)).ToList();
            double k = rowW.Sum() / Math.Max(1, txtW.Sum());
            var cost = new double[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                cost[i, j] = lay.Lines[i].Count == 0 ? 0.6   // a row hidden behind the game's hint box: no clue, takes what is left
                    : (1 - Cos(rowG[i], txtG[j])) + WW * Math.Abs(Math.Log(rowW[i] / Math.Max(1, txtW[j] * k)));
            var pick = r.InGameOrder ? Enumerable.Range(0, n).ToArray() : Assign(cost);
            avg = Enumerable.Range(0, n).Average(i => cost[i, pick[i]]);
            var dbg = Environment.GetEnvironmentVariable("POE2T_ORDER");
            if (!string.IsNullOrEmpty(dbg))
            {
                var sb = new StringBuilder();
                for (int j = 0; j < n; j++) sb.AppendLine("line " + j + " w" + Math.Round(txtW[j] * k) + " " + r.Lines[j].Text);
                for (int i = 0; i < n; i++) sb.AppendLine("row " + i + " w" + rowW[i] + " ->" + pick[i] + " cost " + cost[i, pick[i]].ToString("0.000", CultureInfo.InvariantCulture));
                if (Environment.GetEnvironmentVariable("POE2T_INK") != null)
                    for (int i = 0; i < n; i++) { sb.AppendLine("row " + i + " ink:"); Ascii(sb, lay.Lines[i].Ink); sb.AppendLine("line " + pick[i] + " text:"); Ascii(sb, txt[pick[i]]); }
                System.IO.File.AppendAllText(dbg, sb.ToString());
            }
            return pick;
        }

        static void Ascii(StringBuilder sb, bool[,] m)
        {
            if (m == null) return;
            for (int y = 0; y < m.GetLength(0); y++)
            {
                var line = new StringBuilder();
                for (int x = 0; x < m.GetLength(1); x += 2) line.Append(m[y, x] || (x + 1 < m.GetLength(1) && m[y, x + 1]) ? '#' : '.');
                sb.AppendLine(line.ToString());
            }
        }

        // text drawn white on black, cropped to its ink
        static bool[,] Draw(string s)
        {
            using (var font = new SD.Font("Tahoma", 24f, SD.GraphicsUnit.Pixel))
            {
                SD.SizeF size;
                using (var tmp = new SD.Bitmap(1, 1)) using (var g0 = SD.Graphics.FromImage(tmp)) size = g0.MeasureString(s, font);
                int w = (int)Math.Ceiling(size.Width) + 8, h = (int)Math.Ceiling(size.Height) + 8;
                using (var bmp = new SD.Bitmap(w, h, SD.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = SD.Graphics.FromImage(bmp))
                    {
                        g.Clear(SD.Color.Black); g.TextRenderingHint = SD.Text.TextRenderingHint.AntiAliasGridFit;
                        g.DrawString(s, font, SD.Brushes.White, 4, 4);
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
                    return Scale(m, 0.8);   // same scale for every line
                }
            }
        }

        static bool[,] Scale(bool[,] m, double f)
        {
            int h = m.GetLength(0), w = m.GetLength(1), nh = Math.Max(1, (int)Math.Round(h * f)), nw = Math.Max(1, (int)Math.Round(w * f));
            var o = new bool[nh, nw];
            for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) o[y, x] = m[Math.Min(h - 1, (int)(y / f)), Math.Min(w - 1, (int)(x / f))];
            return o;
        }

        // ink density on a small grid (rows: marks above / letters / marks below)
        static double[] Grid(bool[,] m)
        {
            int h = m.GetLength(0), w = m.GetLength(1); var g = new double[GH * GW];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                if (m[y, x]) g[Math.Min(GH - 1, y * GH / h) * GW + Math.Min(GW - 1, x * GW / w)] += 1;
            if (BL <= 0) return g;
            // blur sideways: the game's font is not ours, so letters land a little off
            var o = new double[g.Length];
            for (int y = 0; y < GH; y++) for (int x = 0; x < GW; x++)
            {
                double sum = 0; for (int d = -BL; d <= BL; d++) { int xx = x + d; if (xx >= 0 && xx < GW) sum += g[y * GW + xx]; }
                o[y * GW + x] = sum;
            }
            return o;
        }

        static double Cos(double[] a, double[] b)
        {
            double ab = 0, aa = 0, bb = 0;
            for (int i = 0; i < a.Length; i++) { ab += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
            return aa == 0 || bb == 0 ? 0 : ab / Math.Sqrt(aa * bb);
        }

        // cheapest one-to-one pairing (rows i -> lines result[i]); Hungarian method
        static int[] Assign(double[,] c)
        {
            int n = c.GetLength(0);
            var u = new double[n + 1]; var v = new double[n + 1]; var p = new int[n + 1]; var way = new int[n + 1];
            for (int i = 1; i <= n; i++)
            {
                p[0] = i; int j0 = 0; var minv = Enumerable.Repeat(double.MaxValue, n + 1).ToArray(); var used = new bool[n + 1];
                do
                {
                    used[j0] = true; int i0 = p[j0], j1 = 0; double delta = double.MaxValue;
                    for (int j = 1; j <= n; j++) if (!used[j])
                    {
                        double cur = c[i0 - 1, j - 1] - u[i0] - v[j];
                        if (cur < minv[j]) { minv[j] = cur; way[j] = j0; }
                        if (minv[j] < delta) { delta = minv[j]; j1 = j; }
                    }
                    for (int j = 0; j <= n; j++) if (used[j]) { u[p[j]] += delta; v[j] -= delta; } else minv[j] -= delta;
                    j0 = j1;
                } while (p[j0] != 0);
                do { int j1 = way[j0]; p[j0] = p[j1]; j0 = j1; } while (j0 != 0);
            }
            var res = new int[n];
            for (int j = 1; j <= n; j++) res[p[j] - 1] = j - 1;
            return res;
        }
    }
}
