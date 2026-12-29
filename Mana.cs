// Mana.cs - รุ้งไหลในหลอดมานาบนหัวตัวละคร ตอนมานาล้นเกินสูงสุด (3,723/2,482) · ย้ายมาจาก POE2BuildOverlay 29 ธ.ค. 2569
// ทำงานตลอดที่โปรแกรมนี้เปิด (P2bGlow.Start) · อ่านเลข "ปัจจุบัน/สูงสุด" จากภาพมุมขวาล่างของเกมเท่านั้น (ไม่แตะตัวเกม ไม่กดปุ่ม)
// ตัวเลขในเกมวาดเหมือนกันทุกครั้ง → เทียบรูปเลขตรง ๆ ทีละตัวจากขวาไปซ้าย (ต้องเป็น C# 5)
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GDI = System.Drawing;

public static class P2bMana {
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);

    // # = ตัวเลข (สว่าง), . = ต้องมืด, ? = ไม่สน · สูง 16 จุด ที่จอสูง 1080
    static readonly Dictionary<string, string> Src = new Dictionary<string, string> {
        { "0", "...........|..######...|.########?.|###....###.|##?.....##?|##......###|##......###|##......###|##......###|##?.....##?|###....###.|.########?.|..######...|???????????|???????????|???????????" },
        { "1", "....|####|####|.?##|.?##|.?##|.?##|.?##|.?##|.?##|.?##|.?##|.?##|????|????|????" },
        { "2", "........|######..|#######.|.....###|.....?##|.....###|.....##.|....###.|..###?..|.###....|?##.....|########|########|????????|????????|????????" },
        { "3", "........|######?.|#######?|.....###|.....?##|.....###|.?#####.|.######.|.....###|......##|.....###|########|######?.|????????|????????|????????" },
        { "4", "..........|......###.|.....####.|.....####.|....##?##.|...##.?##.|..###.?##.|.?##..?##.|.##...?##.|##########|##########|......###.|......###.|??????????|??????????|??????????" },
        { "5", "........|#######.|#######.|##......|##......|######..|#######.|.....###|.....?##|.....?##|.....###|#######.|######..|????????|????????|????????" },
        { "6", ".........|..######.|.#######.|###......|##.......|#######?.|#########|##?....##|##.....##|##.....##|###...###|########?|.?#####?.|?????????|?????????|?????????" },
        { "7", ".........|#########|#########|......###|......##.|.....###.|.....##..|....###..|....##...|...###...|?..##?.??|..?##....|..###....|?????????|?????????|?????????" },
        { "8", "..........|.?######..|?########.|###....##.|##.....##.|##?....##.|.#######..|.#######?.|##.....##.|##.....##?|##.....##?|#########.|.#######..|??????????|??????????|??????????" },
        { "9", ".........|.?#####?.|########?|##....###|##.....##|##.....##|###...###|#########|..####.##|.......##|......###|.#######.|.######..|?????????|?????????|?????????" },
        { ",", "..|..|..|..|..|..|..|..|..|..|..|##|##|##|##|??" },
        { "/", "....##|...?##|...###|...##.|..?##.|..###.|..##..|.?##..|.###..|.##...|?##...|###...|##....|??????|??????|??????" },
    };
    public const int W = 160, H = 16, RX = 1908, TY = 816;   // กรอบอ่านที่จอ 1920x1080 (นับจากขอบขวา)
    class Glyph { public char C; public int Wd; public string[] Rows; }
    static readonly List<Glyph> Glyphs = Load();
    static readonly Regex Shape = new Regex(@"^\d{1,3}(,?\d{3})*/\d{1,3}(,?\d{3})*$");   // ลูกน้ำหายได้: "4,4" ชิดกันจนอ่านได้ 4415/2,943 (28 ธ.ค. ทำให้รุ้งขึ้นบ้างไม่ขึ้นบ้าง)
    static List<Glyph> Load() {
        var l = new List<Glyph>();
        foreach (var k in Src) { var r = k.Value.Split('|'); l.Add(new Glyph { C = k.Key[0], Rows = r, Wd = r[0].Length }); }
        return l;
    }

    // px = ค่าสีต่ำสุดของ RGB แต่ละจุด (ตัวหนังสือขาว = สูงทั้งสามสี ลาวา/ไฟ = ต่ำ)
    // ข้อความเควสมุมขวาเลื่อนมาทับเลขได้ (29 ธ.ค. รุ้งไม่ขึ้นเพราะอ่านเป็น ",4415/2,943"): ข้อความเควสสว่างไม่เกิน ~210 เนื้อตัวเลข 240-255
    // → ตัวที่ไม่มีเนื้อขาวจริงพอ = ไม่ใช่ตัวเลข · busy = รอบสอง ไม่หักคะแนนจุดเทาของข้อความที่ทับ
    static double Cost(byte[] px, Glyph g, int x, bool busy) {
        double ink = 0, off = 0; int ni = 0, no = 0, white = 0, lim = busy ? 212 : 125;
        for (int y = 0; y < H; y++) for (int i = 0; i < g.Wd; i++) {
            char m = g.Rows[y][i]; if (m == '?') continue;
            int v = px[y * W + x + i];
            if (m == '#') { ni++; if (v < 190) ink += (190 - v) / 190.0; if (v >= 222) white++; }
            else { no++; if (v > lim) off += (v - lim) / (255.0 - lim); }
        }
        if (white < ni * .2) return 9;   // ตัวเลขจริงต่ำสุด 37% (ลูกน้ำ) · เศษข้อความเควส 0%
        return ink / ni * 2 + (no > 0 ? off / no : 0);
    }
    public static string Decode(byte[] px) {
        string s = Decode(px, false); if (Shape.IsMatch(s)) return s;
        string t = Decode(px, true); return Shape.IsMatch(t) ? t : s;
    }
    static string Decode(byte[] px, bool busy) {
        string s = ""; int e = -1;
        while (s.Length < 20) {
            Glyph best = null; double bc = 9; int bx = 0;
            int hi = e < 0 ? W : e, lo = e < 0 ? W - 6 : e - 4;
            for (int r = hi; r >= lo; r--) foreach (var g in Glyphs) {
                int x = r - g.Wd; if (x < 0) continue;
                double c = Cost(px, g, x, busy);
                if (c < bc) { bc = c; best = g; bx = x; }
            }
            if (best == null || bc > 0.30) break;
            s = best.C + s; e = bx;
        }
        return s;
    }
    public static bool Parse(string s, out int cur, out int max) {
        cur = max = 0; if (!Shape.IsMatch(s)) return false;
        var p = s.Replace(",", "").Split('/');
        return int.TryParse(p[0], out cur) && int.TryParse(p[1], out max) && max > 0;
    }
    // เจ้าของสั่ง 28 ธ.ค.: ขึ้นเฉพาะตอนมานาล้นเกินสูงสุด (เท่ากันพอดี/ไม่เต็ม = ไม่ขึ้น) · รอบก่อนหน้าเคยให้ขึ้นตอนเท่ากัน เปลี่ยนแล้ว
    public static bool Show(int cur, int max) { return cur > max; }
    public static byte[] Pixels(GDI.Bitmap b, int x0, int y0) {
        var px = new byte[W * H];
        var d = b.LockBits(new GDI.Rectangle(x0, y0, W, H), GDI.Imaging.ImageLockMode.ReadOnly, GDI.Imaging.PixelFormat.Format32bppRgb);
        try {
            var row = new byte[W * 4];
            for (int y = 0; y < H; y++) {
                Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length);
                for (int x = 0; x < W; x++) px[y * W + x] = Math.Min(row[x * 4], Math.Min(row[x * 4 + 1], row[x * 4 + 2]));
            }
        } finally { b.UnlockBits(d); }
        return px;
    }

    // ---- หาหลอดบนหัวตัวละคร: ดูแค่กรอบซ้าย-ขวาของ "หลอดเลือด" (แถวบน) เพราะแก้วของเราทับแค่หลอดมานา (แถวล่าง) จึงไม่บังตัวเอง ----
    public const int BarW = 82;              // ช่องสีกว้าง 82 จุดที่จอ 1080p · หลอดมานาเริ่มต่ำกว่าแถวแรกของเลือด 6 จุด
    static bool Near(byte[] p, int i, int r, int g, int b) { return Math.Abs(p[i + 2] - r) <= 9 && Math.Abs(p[i + 1] - g) <= 9 && Math.Abs(p[i] - b) <= 9; }
    // p = BGRX กว้าง w สูง h · คืนตำแหน่งช่องสีซ้ายสุดของแถวเลือดแถวแรก ที่ใกล้ (tx,ty) ที่สุด
    public static bool FindBar(byte[] p, int w, int h, int tx, int ty, out int fx, out int fy) {
        fx = fy = 0; long best = long.MaxValue;
        for (int y = 0; y + 5 <= h; y++) for (int x = 2; x + BarW + 2 <= w; x++) {
            int i = (y * w + x) * 4;
            if (p[i - 2] < 49) continue;                                             // แถวแรกต้องสีเต็ม = ตำแหน่งแม่นระดับ 1 จุด
            if (!Near(p, i - 8, 20, 9, 7) || !Near(p, i - 4, 52, 32, 26) || !Near(p, i + BarW * 4, 54, 34, 29) || !Near(p, i + BarW * 4 + 4, 16, 7, 6)) continue;
            bool ok = true;
            for (int k = 1; k < 4 && ok; k++) { int j = i + k * w * 4; ok = Near(p, j - 8, 20, 9, 7) && Near(p, j - 4, 52, 32, 26) && Near(p, j + BarW * 4, 54, 34, 29) && Near(p, j + BarW * 4 + 4, 16, 7, 6); }
            if (!ok) continue;
            if (y > 0) { int u = i - w * 4; if (p[u - 2] >= 49 && Near(p, u - 8, 20, 9, 7) && Near(p, u - 4, 52, 32, 26)) continue; }   // เอาแถวบนสุดเสมอ
            if (!Life(p, w, h, x, y, BarW)) continue;
            long d = (long)(x - tx) * (x - tx) + (long)(y - ty) * (y - ty);
            if (d < best) { best = d; fx = x; fy = y; }
        }
        return best != long.MaxValue || FindMoving(p, w, h, tx, ty, out fx, out fy);
    }
    // ตอนวิ่ง/กล้องเลื่อน เกมวาดหลอดกว้าง 82 หรือ 83 จุด และกรอบซ้ายจางลง (วัดจากเกมจริง 28 ธ.ค.: ซ้าย 38,22,18 · ขวา 50,30,26 แล้ว 3,1,1) → เทียบหลวมขึ้น แต่ข้างในต้องเป็นเลือดสีเขียว
    static bool FindMoving(byte[] p, int w, int h, int tx, int ty, out int fx, out int fy) {
        fx = fy = 0; long best = long.MaxValue;
        for (int y = 0; y + 4 <= h; y++) for (int x = 2; x + BarW + 3 <= w; x++) {
            if (!Green(p, ((y + 1) * w + x + 2) * 4)) continue;
            for (int bw = BarW; bw <= BarW + 1; bw++) {
                bool ok = true;
                for (int k = 0; k < 4 && ok; k++) ok = Side(p, (y + k) * w + x, bw);
                if (!ok || (y > 0 && Side(p, (y - 1) * w + x, bw) && Green(p, (y * w + x + 2) * 4))) continue;   // เอาแถวบนสุด
                if (!Life(p, w, h, x, y, bw)) continue;
                long d = (long)(x - tx) * (x - tx) + (long)(y - ty) * (y - ty);
                if (d < best) { best = d; fx = x; fy = y; }
            }
        }
        return best != long.MaxValue;
    }
    // กรอบหลอดเลือดกับหลอดมานาสีเหมือนกันเป๊ะ → ต้องแยก ไม่งั้นไปเกาะหลอดมานาแล้วรุ้งโผล่ใต้หลอด (เจ้าของเจอ 28 ธ.ค.)
    // หลอดเลือด = ข้างในเขียวล้วน หรือมีกรอบอีกอันอยู่ข้างล่าง (หลอดมานาไม่มีอะไรอยู่ใต้มัน)
    static bool Life(byte[] p, int w, int h, int x, int y, int bw) {
        int i = ((y + 1) * w + x + 2) * 4;
        if (p[i + 1] >= 75 && p[i + 2] <= 50 && p[i] <= 70) return true;
        for (int up = 5; up <= 8; up++) if (y >= up && Side(p, (y - up + 1) * w + x, bw) && Side(p, (y - up + 2) * w + x, bw)) {   // มีกรอบอยู่ข้างบนด้วย = นี่คือหลอดมานา
            bool gap = false; for (int k = 1; k < up && !gap; k++) gap = !Side(p, (y - k) * w + x, bw);
            if (gap) return false;
        }
        for (int dn = 6; dn <= 8; dn++) if (y + dn + 3 < h && Side(p, (y + dn + 1) * w + x, bw) && Side(p, (y + dn + 2) * w + x, bw)) return true;
        return false;
    }
    static bool Green(byte[] p, int i) { return p[i + 1] >= 75 && p[i + 1] > p[i + 2] * 2 && p[i + 1] > p[i] * 2; }
    static bool Side(byte[] p, int c, int bw) { int r = (c + bw) * 4; return Brown(p, (c - 1) * 4, 33) && Brown(p, r, 44) && p[r + 6] <= 22 && p[r + 5] <= 12 && p[r + 4] <= 12; }
    static bool Brown(byte[] p, int i, int min) {
        int v = p[i + 2]; if (v < min || v > 60) return false; double f = (v - 20) / 32.0;
        return Math.Abs(p[i + 1] - (9 + 23 * f)) <= 6 && Math.Abs(p[i] - (7 + 19 * f)) <= 6;
    }
    public static byte[] Raw(GDI.Bitmap b) {
        var px = new byte[b.Width * b.Height * 4];
        var d = b.LockBits(new GDI.Rectangle(0, 0, b.Width, b.Height), GDI.Imaging.ImageLockMode.ReadOnly, GDI.Imaging.PixelFormat.Format32bppRgb);
        try { for (int y = 0; y < b.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * b.Width * 4, b.Width * 4); } finally { b.UnlockBits(d); }
        return px;
    }
    static int lx, ly, lastHit; static bool have; static int lastWide = -10000;
    static readonly GDI.Bitmap near = new GDI.Bitmap(150, 60, GDI.Imaging.PixelFormat.Format32bppRgb), wide = new GDI.Bitmap(1400, 420, GDI.Imaging.PixelFormat.Format32bppRgb);
    // หาใกล้ ๆ ที่เดิมก่อน (เร็ว) ไม่เจอค่อยหาทั้งกลางจอ (ไม่เกิน 3 ครั้ง/วิ)
    static bool Track(RECT r, POINT o, int now) {
        int x, y;
        if (have) {
            int sx = lx - 34, sy = ly - 28;
            using (var g = GDI.Graphics.FromImage(near)) g.CopyFromScreen(sx, sy, 0, 0, near.Size);
            if (FindBar(Raw(near), near.Width, near.Height, 34, 28, out x, out y)) { lastHit = now; lx = sx + x; ly = sy + y; BX = lx; BY = ly + 6; return true; }
        }
        if (now - lastWide < (have ? 120 : 330)) return false; lastWide = now;                  // เพิ่งเจออยู่ = หาซ้ำถี่ขึ้น
        int wx = o.X + (r.R - wide.Width) / 2, wy = o.Y + 170;
        using (var g = GDI.Graphics.FromImage(wide)) g.CopyFromScreen(wx, wy, 0, 0, wide.Size);
        if (!FindBar(Raw(wide), wide.Width, wide.Height, wide.Width / 2 - BarW / 2, 188, out x, out y)) { if (now - lastHit > 1000) have = false; return false; }
        have = true; lastHit = now; lx = wx + x; ly = wy + y; BX = lx; BY = ly + 6; return true;
    }

    // ---- ตัวเฝ้า (เธรดแยก ไม่หน่วงหน้าต่าง) ----
    public static volatile bool Want;        // P2bGlow.Start ตั้งเป็น true ตลอด
    public static volatile bool Full;        // ผลล่าสุด
    public static volatile bool Gone = true;  // หลอด/เลขมานาไม่อยู่บนจอ (เปิดกระเป๋า แผนที่ สลับจอ)
    public static volatile string Last = "";
    public static volatile int BX, BY;       // มุมซ้ายบนของหลอดมานาบนหัว (พิกเซลจริงบนจอ)
    static Thread th;
    static uint gamePid; static bool gameOk;
    static bool Game(out RECT r, out POINT o) {
        r = new RECT(); o = new POINT();
        IntPtr h = GetForegroundWindow(); uint pid; GetWindowThreadProcessId(h, out pid);
        if (pid == 0) return false;
        if (pid != gamePid) {
            gamePid = pid; gameOk = false;
            try { using (var p = System.Diagnostics.Process.GetProcessById((int)pid)) gameOk = p.ProcessName.StartsWith("PathOfExile", StringComparison.OrdinalIgnoreCase); } catch { }
        }
        return gameOk && GetClientRect(h, out r) && r.B > 400 && ClientToScreen(h, ref o);
    }
    public static void Start() {
        if (th != null) return;
        th = new Thread(Loop); th.IsBackground = true; th.Priority = ThreadPriority.BelowNormal; th.Start();
    }
    static void Loop() {
        int lastOk = 0, lastFull = 0, lastBar = 0; bool full = false;
        using (var b = new GDI.Bitmap(W, H, GDI.Imaging.PixelFormat.Format32bppRgb))
        using (var g = GDI.Graphics.FromImage(b)) {
            while (true) {
                try {
                    RECT r; POINT o;
                    if (!Want || !Game(out r, out o)) { Gone = true; Full = full = false; Thread.Sleep(300); continue; }
                    double k = r.B / 1080.0; int now = Environment.TickCount;
                    int sx = o.X + r.R - (int)Math.Round((1920 - RX + W) * k), sy = o.Y + (int)Math.Round(TY * k);
                    if (r.B == 1080) g.CopyFromScreen(sx, sy, 0, 0, new GDI.Size(W, H));
                    else using (var t = new GDI.Bitmap((int)Math.Round(W * k), (int)Math.Round(H * k))) {
                        using (var tg = GDI.Graphics.FromImage(t)) tg.CopyFromScreen(sx, sy, 0, 0, t.Size);
                        g.InterpolationMode = GDI.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(t, 0, 0, W, H);
                    }
                    string s = Decode(Pixels(b, 0, 0)); int cur, max;
                    if (Parse(s, out cur, out max)) {
                        Last = s; lastOk = now;
                        if (Show(cur, max)) { lastFull = now; full = true; }
                        else if (now - lastFull > 200) full = false;      // กันกะพริบตอนมานาขยับนิดเดียว
                    }
                    else if (now - lastOk > 600) full = false;            // เลขโดนบัง (เปิดกระเป๋า/แผนที่/โหลดฉาก) = ซ่อน
                    if (full && Track(r, o, now)) lastBar = now;
                    Gone = now - lastOk > 600 || (full && now - lastBar >= 400);
                    Full = full && now - lastBar < 400;                   // หลอดบนหัวหาย (เปิดหน้าต่างทับ) = ซ่อนด้วย
                } catch { Gone = true; Full = false; }
                Thread.Sleep(Full ? 45 : 90);
            }
        }
    }
}

// กระแสพลังงานสีรุ้งในช่องสีหลอดมานา 82x6 จุดพอดี (เจ้าของเลือก "1Mก" 28 ธ.ค.: เติมจากซ้าย + รุ้ง + ไหลไปขวา)
// อยู่ในหลอดเท่านั้น ห้ามล้นกรอบ/ห้ามมีแสงฟุ้ง · ต้นแบบ = POE2Help\guides\mana-glass\index.html (energy, band, trans[0])
public class P2bGlass : FrameworkElement {
    public const double W = P2bMana.BarW, H = 6, WinW = W, WinH = 7, Speed = 58, Gap = 40;   // หน้าต่างเริ่มที่ขอบบนหลอดมานา ห้ามสูงกว่านี้ (จะบังกรอบเลือดที่ใช้หาตำแหน่ง)
    public double K, Time;       // K = 0..1 เติมจากซ้ายไปถึงไหน, Time = วินาที
    static T Fz<T>(T f) where T : Freezable { f.Freeze(); return f; }
    static Color C(double a, int r, int g, int b) { return Color.FromArgb((byte)Math.Round(a * 255), (byte)r, (byte)g, (byte)b); }
    static Brush G(double angle, params object[] v) { var s = new GradientStopCollection(); for (int i = 0; i < v.Length; i += 2) s.Add(new GradientStop((Color)v[i], (double)v[i + 1])); return Fz(new LinearGradientBrush(s, angle)); }
    static Brush Col(int r, int g, int b) { return G(0, C(0, r, g, b), 0.0, C(.9, r, g, b), .5, C(0, r, g, b), 1.0); }
    static readonly Brush[] Rainbow = { Col(90, 165, 255), Col(60, 240, 255), Col(60, 255, 140), Col(255, 225, 60), Col(255, 130, 40), Col(255, 70, 140), Col(180, 90, 255) };
    static readonly Brush Body = G(90, C(.4, 200, 236, 255), 0.0, C(.15, 70, 150, 255), .35, C(.12, 40, 120, 255), .65, C(.35, 130, 212, 255), 1.0);
    static readonly Brush Spec = G(0, C(.15, 255, 255, 255), 0.0, C(.65, 255, 255, 255), .16, C(.35, 255, 255, 255), .55, C(.6, 255, 255, 255), .86, C(.15, 255, 255, 255), 1.0);
    static readonly Brush Head = G(0, C(0, 255, 255, 255), 0.0, C(1, 255, 255, 255), .5, C(0, 255, 255, 255), 1.0);
    static readonly Brush Spark = Fz(new RadialGradientBrush(C(1, 255, 255, 255), C(0, 255, 255, 255)));
    static readonly Geometry Box = Fz(new RectangleGeometry(new Rect(0, 0, W, H)));
    static double Rnd(double n) { double x = Math.Sin(n * 127.1) * 43758.5453; return x - Math.Floor(x); }
    protected override void OnRender(DrawingContext dc) {
        double x = W * Math.Max(0, Math.Min(1, K)); if (x < .5) return;
        dc.PushTransform(new TranslateTransform(0, 1)); dc.PushClip(Box);
        dc.PushClip(Fz(new RectangleGeometry(new Rect(0, 0, x, H))));
        dc.DrawRectangle(Body, null, new Rect(0, 0, W, H));
        double loop = Gap * Rainbow.Length, p = -loop + Time * Speed % loop;
        for (int i = 0; p < W + Gap; p += Gap, i++) if (p > -Gap * 1.25) dc.DrawRectangle(Rainbow[i % Rainbow.Length], null, new Rect(p - Gap * .25, 0, Gap * 1.5, H));
        for (int i = 0; i < 9; i++) {
            double q = (Time * (.75 + Rnd(i) * .6) + Rnd(i + 9)) % 1;
            dc.PushOpacity(Math.Sin(q * Math.PI)); dc.DrawEllipse(Spark, null, new Point(q * W, 1.2 + Rnd(i + 3) * 3.6), 3.2, .75); dc.Pop();
        }
        dc.DrawRectangle(Spec, null, new Rect(0, .3, W, .8));
        dc.Pop();
        if (K < 1) {
            dc.DrawRectangle(Head, null, new Rect(x - 6, 0, 12, H));
            dc.PushOpacity(.5); dc.DrawRectangle(Head, null, new Rect(x - 11, 0, 12, H)); dc.Pop();
        }
        dc.Pop(); dc.Pop();
    }
}

public class P2bGlassWindow : Window {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    readonly P2bGlass gl = new P2bGlass();
    readonly System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
    readonly double op; double pr, last; bool on; int px = int.MinValue, py;
    public bool TestMode; IntPtr hwnd;
    public P2bGlassWindow(double opacity) {
        op = opacity; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = null;
        ShowInTaskbar = false; ShowActivated = false; IsHitTestVisible = false; Focusable = false; Title = "POE2 Mana Glass";
        Width = P2bGlass.WinW; Height = P2bGlass.WinH; Left = Top = -20000; WindowStartupLocation = WindowStartupLocation.Manual;
        gl.Opacity = 0; Content = gl;
        SourceInitialized += delegate {
            hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x20 | 0x80 | 0x08000000);   // คลิกทะลุ + ไม่อยู่ใน Alt+Tab + ไม่แย่งเกม
        };
    }
    // เรียกจากตัวจับเวลาใน P2bGlow (120 ms)
    public void Sync(bool full, int bx, int by) {
        if (full && !on) {
            on = true;
            pr = 1 - Math.Pow(1 - gl.K, 1 / 3.0);                                            // กลับทิศกลางทาง = เดินต่อจากที่ค้าง ไม่กระโดด
            last = sw.Elapsed.TotalSeconds;
            if (!IsVisible) { Show(); CompositionTarget.Rendering += Frame; }
        } else if (!full && on) { on = false; pr = .5 - Math.Sin(Math.Asin(1 - 2 * gl.K) / 3); }
        if (!full && P2bMana.Gone) pr = gl.K = 0;                                            // หลอดหาย/สลับจอ = หายทันที ไม่เหลือแถบค้างบนจอ
        if (IsVisible && !TestMode && full && (bx != px || by != py)) { px = bx; py = by; Place(); }
    }
    void Place() {
        var s = PresentationSource.FromVisual(this); double k = s == null ? 1 : s.CompositionTarget.TransformToDevice.M11;
        if (Math.Abs(k - 1) > .01) gl.LayoutTransform = new ScaleTransform(1 / k, 1 / k);   // จอที่ตั้งซูม Windows: วาดเท่าพิกเซลจริง
        SetWindowPos(hwnd, new IntPtr(-1), px, py, 0, 0, 0x0001 | 0x0010);
    }
    public void KeepTop() { if (IsVisible && !TestMode) SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
    void Frame(object s, EventArgs e) {
        double n = sw.Elapsed.TotalSeconds, d = n - last; if (d < .014) return; last = n; Step(d, n);
        if (on && !TestMode && P2bMana.Full && (P2bMana.BX != px || P2bMana.BY != py)) { px = P2bMana.BX; py = P2bMana.BY; Place(); }   // ตามหลอดทุกเฟรม ไม่รอตัวจับเวลา 120 ms
        if (!on && pr <= 0) { CompositionTarget.Rendering -= Frame; Hide(); }
    }
    public void Step(double d, double t) {
        pr = Math.Max(0, Math.Min(1, pr + (on ? d / .55 : -d / .45)));
        gl.K = on ? 1 - Math.Pow(1 - pr, 3) : pr * pr * (3 - 2 * pr);                         // เติมพุ่งเร็วแล้วผ่อน · หายไหลกลับนุ่ม ๆ
        gl.Time = t; gl.Opacity = op; gl.InvalidateVisual();
    }
}

// ตัวเปิดใช้: เรียกครั้งเดียวจาก App.Start บนเธรดหน้าจอ · หน้าต่างรุ้งโผล่เฉพาะตอนมานาล้นและเกมอยู่หน้าสุด
public static class P2bGlow {
    static P2bGlassWindow w; static System.Windows.Threading.DispatcherTimer t;
    public static void Start() {
        if (w != null) return;
        w = new P2bGlassWindow(.95); int n = 0;
        t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        t.Tick += delegate {
            w.Sync(P2bMana.Full, P2bMana.BX, P2bMana.BY);
            if (++n % 12 == 0) w.KeepTop();                                                  // เกมชอบดึงตัวเองขึ้นบนสุด → ดึงกลับทุก ~1.5 วิ
        };
        P2bMana.Want = true; P2bMana.Start(); t.Start();
    }
    // --test-mana <ภาพจอ 1920x1080> <out.txt>: อ่านเลข + หาหลอด
    public static int Test(string png, string outTxt) {
        string say;
        using (var b = new GDI.Bitmap(png)) using (var c = b.Clone(new GDI.Rectangle(260, 170, 1400, 420), GDI.Imaging.PixelFormat.Format32bppRgb)) {
            string s = P2bMana.Decode(P2bMana.Pixels(b, P2bMana.RX - P2bMana.W, P2bMana.TY)); int cur, max, x, y;
            bool ok = P2bMana.Parse(s, out cur, out max), bar = P2bMana.FindBar(P2bMana.Raw(c), c.Width, c.Height, c.Width / 2 - P2bMana.BarW / 2, 188, out x, out y);
            say = "read " + s + " show " + (ok && P2bMana.Show(cur, max)) + " bar " + bar + " " + (x + 260) + "," + (y + 170 + 6);
        }
        System.IO.File.WriteAllText(outTxt, say, new System.Text.UTF8Encoding(true)); return 0;
    }
}
