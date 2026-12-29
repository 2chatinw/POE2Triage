// Waystone Regex (28 Dec, owner: "ทำโปรแกรมนี้เข้ามาในโปรแกรมของเราด้วย" = https://poe2.re/waystone): pick what a waystone must / must not have ->
// a line for the search box of the stash. Same choices and order as that page; the code and the search words are our own (it is AGPL).
// Unlike the page every word is Thai for the Thai client: there only the mods are translated, "m rar.*" or "le: 2" never hit a Thai waystone.
// How the game searches (seen in the game's own copied text): line by line, "a" "b" = both, a|b = either, ! = not, at most 250 letters;
// a mod's roll is followed by its range, 23(20-25)%, a property's is not, +40%. data\waystone.json: tools\make-waystone.py.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Poe2Triage
{
    public class WayMod
    {
        public string Id, Cat; public int Pay, Drop; public string[] Text = new string[2], Short = new string[2], Word = new string[2], A = new string[2], B = new string[2]; public int Lo, Hi; public bool Neg;   // [0] Thai, [1] English · A number / number B · Cat + Pay = the one reward the mod gives, Drop = waystone drop chance
        public bool Num { get { return Hi > 0; } }
    }
    public class WayPick   // what is chosen: saved in price.json, and once more for every kept set
    {
        public int?[] Prop = new int?[5]; public int Tier1 = 1, Tier2 = 16, Rev1 = 0, Rev2 = 6;
        public bool Rare, Magic, Normal, Corrupted, Clean, Delirious, Round, All, UseText; public string Text = "";
        public Dictionary<string, int?> No = new Dictionary<string, int?>(), Want = new Dictionary<string, int?>();   // mod id -> at least (null = any)

        static Dictionary<string, object> Mods(Dictionary<string, int?> m) { return m.ToDictionary(x => x.Key, x => (object)(x.Value ?? 0)); }
        public Dictionary<string, object> Save()
        {
            return new Dictionary<string, object> { { "prop", Prop.Select(x => (object)(x ?? 0)).ToArray() }, { "tier", new object[] { Tier1, Tier2 } }, { "rev", new object[] { Rev1, Rev2 } },
                { "on", string.Join(" ", new[] { Rare ? "rare" : "", Magic ? "magic" : "", Normal ? "normal" : "", Corrupted ? "corrupted" : "", Clean ? "clean" : "", Delirious ? "delirious" : "", Round ? "round" : "", All ? "all" : "", UseText ? "text" : "" }.Where(x => x != "")) },
                { "text", Text }, { "no", Mods(No) }, { "want", Mods(Want) } };
        }
        static int[] Ints(Dictionary<string, object> d, string k, int n) { object v; return d.TryGetValue(k, out v) && v is object[] && ((object[])v).Length == n ? ((object[])v).Select(x => Convert.ToInt32(x)).ToArray() : null; }
        static Dictionary<string, int?> Mods(Dictionary<string, object> d, string k)
        {
            object v; var o = new Dictionary<string, int?>();
            if (d.TryGetValue(k, out v) && v is Dictionary<string, object>) foreach (var e in (Dictionary<string, object>)v) { int n = Convert.ToInt32(e.Value); o[e.Key] = n > 0 ? n : (int?)null; }
            return o;
        }
        public static WayPick Load(Dictionary<string, object> d)
        {
            var p = new WayPick(); object v; int[] a;
            if ((a = Ints(d, "prop", 5)) != null) p.Prop = a.Select(x => x > 0 ? Math.Min(999, x) : (int?)null).ToArray();
            if ((a = Ints(d, "tier", 2)) != null) { p.Tier1 = Math.Max(1, Math.Min(16, a[0])); p.Tier2 = Math.Max(1, Math.Min(16, a[1])); }
            if ((a = Ints(d, "rev", 2)) != null) { p.Rev1 = Math.Max(0, Math.Min(6, a[0])); p.Rev2 = Math.Max(0, Math.Min(6, a[1])); }
            var on = d.TryGetValue("on", out v) ? (Convert.ToString(v) ?? "").Split(' ') : new string[0];
            p.Rare = on.Contains("rare"); p.Magic = on.Contains("magic"); p.Normal = on.Contains("normal"); p.Corrupted = on.Contains("corrupted"); p.Clean = on.Contains("clean"); p.Delirious = on.Contains("delirious");
            p.Round = on.Contains("round"); p.All = on.Contains("all"); p.UseText = on.Contains("text"); if (d.TryGetValue("text", out v)) p.Text = Convert.ToString(v) ?? "";
            p.No = Mods(d, "no"); p.Want = Mods(d, "want"); return p;
        }
    }

    public class WayBook
    {
        public List<WayMod> Mods = new List<WayMod>(); public string[][] Prop = { new string[5], new string[5] }; public string[] Rev = new string[2], Deli = new string[2];
        public static readonly string[] PropKeys = { "iir", "pack", "mrar", "eff", "drop" };
        public const int Max = 250;   // the game's search box

        public static WayBook Load(string file)
        {
            var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(file, Encoding.UTF8)); var b = new WayBook(); var ls = new[] { "th", "en" };
            for (int l = 0; l < 2; l++)
            {
                var w = (Dictionary<string, object>)d[ls[l]]; for (int i = 0; i < 5; i++) b.Prop[l][i] = (string)w[PropKeys[i]];
                b.Rev[l] = (string)w["rev"]; b.Deli[l] = (string)w["deli"];
            }
            foreach (Dictionary<string, object> m in (object[])d["mods"])
            {
                var x = new WayMod { Id = (string)m["id"], Cat = (string)m["cat"], Pay = Convert.ToInt32(m["pay"]), Drop = Convert.ToInt32(m["drop"]), Neg = m.ContainsKey("neg") }; if (m.ContainsKey("lo")) { x.Lo = Convert.ToInt32(m["lo"]); x.Hi = Convert.ToInt32(m["hi"]); }
                for (int l = 0; l < 2; l++)
                {
                    x.Text[l] = (string)m[ls[l]] + (m.ContainsKey(ls[l] + "2") ? " • " + m[ls[l] + "2"] : ""); x.Word[l] = (string)m[ls[l] + "T"]; x.Short[l] = (string)m[ls[l] + "S"];
                    object n; if (m.TryGetValue(ls[l] + "N", out n)) { var p = (Dictionary<string, object>)n; if (p.ContainsKey("a")) x.A[l] = (string)p["a"]; if (p.ContainsKey("b")) x.B[l] = (string)p["b"]; }
                }
                b.Mods.Add(x);
            }
            return b;
        }

        static string Set(int a, int b) { return a == b ? a.ToString() : b == a + 1 ? "[" + a + b + "]" : "[" + a + "-" + b + "]"; }
        // a number of up to `digits` digits that is at least x. any = "." (shorter) or "\d" where a dot could swallow the bracket of a range
        public static string AtLeast(int x, int digits, string any)
        {
            if (x <= 0) return "\\d+";
            var s = x.ToString(); digits = Math.Max(digits, s.Length); var o = new List<string>(); int same = s.TrimEnd('0').Length;   // 40: only the 4 counts
            for (int i = 0; i < s.Length && i < Math.Max(1, same); i++)
            {
                bool last = i == Math.Max(1, same) - 1; int c = s[i] - '0' + (last ? 0 : 1); if (c > 9) continue;
                o.Insert(0, s.Substring(0, i) + Set(c, 9) + string.Concat(Enumerable.Repeat(any, s.Length - i - 1)));
            }
            for (int n = s.Length + 1; n <= digits; n++) o.Add("\\d" + string.Concat(Enumerable.Repeat(any, n - 1)));
            return o.Count == 1 ? o[0] : "(" + string.Join("|", o) + ")";
        }
        // a whole number from a to b, both 0..19
        public static string Between(int a, int b)
        {
            if (a > b) { int t = a; a = b; b = t; } var o = new List<string>();
            if (a <= 9) o.Add(Set(a, Math.Min(9, b))); if (b >= 10) o.Add("1" + Set(Math.Max(10, a) - 10, b - 10));
            return o.Count == 1 ? o[0] : "(" + string.Join("|", o) + ")";
        }
        static string One(WayMod m, int? at, int l, bool round)
        {
            int x = at ?? 0; if (round) x = x / 10 * 10; if (!m.Num || x <= 0) return m.Word[l];
            string n = AtLeast(x, m.Hi.ToString().Length, "\\d") + "[(%]"; return m.A[l] != null ? m.A[l] + n : n + m.B[l];
        }
        // l: 0 = the Thai client, 1 = the English one
        public string Make(WayPick p, int l)
        {
            var o = new List<string>(); Action<string> add = s => o.Add("\"" + s + "\"");
            if (p.Tier1 != 1 || p.Tier2 != 16) if (!(p.Tier1 == 16 && p.Tier2 == 1)) add((l == 0 ? "ดับ " : "Tier ") + Between(p.Tier1, p.Tier2) + "\\)");
            if (Math.Min(p.Rev1, p.Rev2) != 0 || Math.Max(p.Rev1, p.Rev2) != 6) add(Rev[l] + Between(p.Rev1, p.Rev2));
            for (int i = 0; i < 5; i++) { int x = p.Prop[i] ?? 0; if (p.Round) x = x / 10 * 10; if (x > 0) add(Prop[l][i] + ".*" + AtLeast(x, 3, ".") + "%"); else if (p.Prop[i] > 0) add(Prop[l][i]); }
            var r = new List<string>(); if (p.Rare) r.Add(l == 0 ? "แ" : "r"); if (p.Magic) r.Add(l == 0 ? "เ" : "m"); if (p.Normal) r.Add(l == 0 ? "ป|ธ" : "n");   // ปกติ on the item, ธรรมดา on the trade site
            if (r.Count == 1 || r.Count == 2) { var j = string.Join("|", r); add((l == 0 ? "หายาก: " : "Rarity: ") + (j.Length > 1 ? "(" + j + ")" : j)); }
            if (p.Corrupted != p.Clean) add((p.Clean ? "!" : "") + (l == 0 ? "มีมลทิน" : "Corrupted"));
            if (p.Delirious) add(Deli[l]);
            var no = Mods.Where(m => p.No.ContainsKey(m.Id)).Select(m => One(m, p.No[m.Id], l, p.Round)).ToList(); if (no.Count > 0) add("!" + string.Join("|", no));
            var want = Mods.Where(m => p.Want.ContainsKey(m.Id)).Select(m => One(m, p.Want[m.Id], l, p.Round)).ToList();
            if (want.Count > 0) { if (p.All) foreach (var w in want) add(w); else add(string.Join("|", want)); }
            if (p.UseText && p.Text.Trim() != "") o.Add(p.Text.Trim());
            return string.Join(" ", o);
        }

        // the same wishes as a search on the official trade site, opened in the browser
        static readonly string[] TradeProp = { "map_iir", "map_packsize", "map_rare_monsters", "map_magic_monsters", "map_bonus" };   // the site calls Monster Effectiveness map_magic_monsters
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        public string TradeUrl(WayPick p, int l, string league, int priceMax, string cur)
        {
            var map = new Dictionary<string, object>(); int a = Math.Min(p.Tier1, p.Tier2), b = Math.Max(p.Tier1, p.Tier2), c = Math.Min(p.Rev1, p.Rev2), e = Math.Max(p.Rev1, p.Rev2);
            if (a != 1 || b != 16) map["map_tier"] = D("min", a, "max", b); if (c != 0 || e != 6) map["map_revives"] = D("min", c, "max", e);
            for (int i = 0; i < 5; i++) if (p.Prop[i] > 0) map[TradeProp[i]] = D("min", p.Prop[i].Value);
            var type = D("category", D("option", "map.waystone")); int n = (p.Rare ? 1 : 0) + (p.Magic ? 1 : 0) + (p.Normal ? 1 : 0);
            if (n == 1) type["rarity"] = D("option", p.Rare ? "rare" : p.Magic ? "magic" : "normal");   // the site takes one rarity or all
            var f = D("type_filters", D("filters", type)); if (map.Count > 0) f["map_filters"] = D("filters", map);
            if (p.Corrupted != p.Clean) f["misc_filters"] = D("filters", D("corrupted", D("option", p.Corrupted ? "true" : "false")));
            if (priceMax > 0) f["trade_filters"] = D("filters", D("price", D("option", cur, "max", priceMax)));
            Func<Dictionary<string, int?>, object[]> list = s => Mods.Where(m => s.ContainsKey(m.Id)).Select(m =>
            {
                var x = D("id", m.Id); int v = s[m.Id] ?? 0; if (m.Num && v > 0) x["value"] = m.Neg ? D("max", -v) : D("min", v); return (object)x;
            }).ToArray();
            var st = new List<object>(); var must = new List<object>(); if (p.Delirious) must.Add(D("id", "enchant.stat_1715784068")); var w = list(p.Want); if (p.All) must.AddRange(w);
            st.Add(D("type", "and", "filters", must.ToArray())); if (!p.All && w.Length > 0) st.Add(D("type", "count", "value", D("min", 1), "filters", w));
            var no = list(p.No); if (no.Length > 0) st.Add(D("type", "not", "filters", no));
            var q = D("query", D("status", D("option", "securable"), "stats", st.ToArray(), "filters", f), "sort", D("price", "asc"));
            return (l == 0 ? "https://th.pathofexile.com" : "https://www.pathofexile.com") + "/trade2/search/poe2/" + Uri.EscapeDataString(league) + "?q=" + Uri.EscapeDataString(new JavaScriptSerializer().Serialize(q));
        }
    }

    partial class Floater
    {
        class WaySet { public string Name, Tip; public WayPick Pick; }
        WayBook wayBook; WayPick way = new WayPick(); int wayLang; bool wayAuto; int wayPrice, wayCur; string wayLast; Action wayShow;
        // the owner's sets (29 Dec: "แก้ไขได้ เปลี่ยนชื่อได้ เพิ่ม/ลด ได้"): they start as data\waystone-presets.json and from then on live in price.json (wayOwn). wayAt = the set used last
        List<WaySet> waySets = new List<WaySet>(); bool wayOwn; string wayAt; int wayMode; WaySet wayGone; int wayGoneAt; string waySay, waySayC = "#FF6FE39A";   // wayMode: 1 = adding, 2 = names and ✕
        string waySort = "v", wayFind = ""; bool wayUp; double wayScroll;
        static readonly string[] WayCurId = { "exalted", "chaos", "divine" }, WayCurName = { "Ex", "Chaos", "Div" };
        static readonly string[] WayCat = { "eff", "rar", "pack", "mrar" }, WayCatName = { "ประสิทธิภาพมอนสเตอร์", "ความหายากไอเทม", "ขนาดกองมอนสเตอร์", "ความหายากมอนสเตอร์" }, WayCatInk = { "#FFFF9A4D", "#FFF2D36B", "#FF7DBBFF", "#FFCFA4FF" }, WayCatBg = { "#FF43301F", "#FF413C25", "#FF2B3846", "#FF3A3246" },
            WayCatTip = { "ทุก 2% = ของดรอปและค่าประสบการณ์เพิ่ม 1% แต่มอนทนขึ้น 2%", "ได้ของแรร์และยูนีคง่ายขึ้น", "มอนเยอะขึ้น", "มอนฟ้าและมอนเหลืองเยอะขึ้น" };
        Func<string, bool> wayClip; Action<string> wayOpen;   // tests: nothing reaches the owner's clipboard or browser
        static List<WaySet> WaySets(object v)
        {
            return ((object[])v).OfType<Dictionary<string, object>>().Where(x => x.ContainsKey("name") && x.ContainsKey("pick")).Select(x => new WaySet { Name = Convert.ToString(x["name"]), Tip = x.ContainsKey("tip") ? x["tip"] as string : null, Pick = WayPick.Load((Dictionary<string, object>)x["pick"]) }).ToList();
        }
        static List<WaySet> WayReady()   // the ready-made ones that come with the program
        {
            try { return WaySets(new JavaScriptSerializer().DeserializeObject(File.ReadAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "waystone-presets.json"), Encoding.UTF8))); }
            catch (Exception ex) { Log.Write("waystone-presets.json: " + ex.Message); return null; }
        }
        void LoadWay(Dictionary<string, object> d)
        {
            object v; if (!d.TryGetValue("way", out v) || !(v is Dictionary<string, object>)) return; var w = (Dictionary<string, object>)v;
            if (w.TryGetValue("pick", out v) && v is Dictionary<string, object>) way = WayPick.Load((Dictionary<string, object>)v);
            if (w.TryGetValue("en", out v) && v is bool) wayLang = (bool)v ? 1 : 0; if (w.TryGetValue("auto", out v) && v is bool) wayAuto = (bool)v;
            if (w.TryGetValue("max", out v)) wayPrice = Math.Max(0, Convert.ToInt32(v)); if (w.TryGetValue("cur", out v)) wayCur = Math.Max(0, Array.IndexOf(WayCurId, Convert.ToString(v)));
            if (w.TryGetValue("sets", out v) && v is object[]) waySets = WaySets(v); wayOwn = w.TryGetValue("own", out v) && v is bool && (bool)v; wayAt = w.TryGetValue("at", out v) ? v as string : null;
        }
        Dictionary<string, object> SaveWay()
        {
            return new Dictionary<string, object> { { "pick", way.Save() }, { "en", wayLang == 1 }, { "auto", wayAuto }, { "max", wayPrice }, { "cur", WayCurId[wayCur] }, { "own", wayOwn }, { "at", wayAt },
                { "sets", waySets.Select(s => (object)new Dictionary<string, object> { { "name", s.Name }, { "tip", s.Tip }, { "pick", s.Pick.Save() } }).ToArray() } };
        }
        string WayName(string want, WaySet not)   // a free name: "x", else "x 2" ...
        {
            string n = want; for (int i = 2; waySets.Any(s => s != not && s.Name == n); i++) n = want + " " + i; return n;
        }
        static WayPick Copy(WayPick p) { return WayPick.Load(Round(p.Save())); }

        // ---------- pieces of the card ----------
        static Border WayBox(string title, UIElement body, string color, Action<TextBlock> title2 = null)
        {
            var sp = new StackPanel(); var t = T(title, 11.5, color, FontWeights.SemiBold); t.Margin = new Thickness(0, 0, 0, 4); sp.Children.Add(t); sp.Children.Add(body); if (title2 != null) title2(t);
            return new Border { Background = B("#FF1C1F26"), CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 5, 9, 7), Child = sp };
        }
        // a tick box with its text; look() paints it again
        Border WayTick(string text, string tip, string color, Func<bool> get, Action<bool> set, List<Action> looks)
        {
            var mark = new System.Windows.Shapes.Path { Data = Geometry.Parse("M2.5,6 L5,8.5 L9.5,3.5"), Stroke = B("#FF14161B"), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            var box = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 7, 0), Child = mark };
            var t = T(text, 11.5, "#C9CDD6"); t.TextWrapping = TextWrapping.Wrap; t.VerticalAlignment = VerticalAlignment.Top;
            var row = new DockPanel(); DockPanel.SetDock(box, Dock.Left); row.Children.Add(box); row.Children.Add(t);
            var b = new Border { Background = B("#01000000"), CornerRadius = new CornerRadius(4), Padding = new Thickness(3, 1, 3, 2), Cursor = Cursors.Hand, Child = row, Tag = text }; if (tip != null) b.ToolTip = tip;
            Action look = () => { bool on = get(); box.Background = B(on ? color : "#FF14161B"); box.BorderBrush = B(on ? color : "#FF4A505C"); mark.Visibility = on ? Visibility.Visible : Visibility.Hidden; t.Foreground = B(on ? "#FFFFFFFF" : "#FFC9CDD6"); };
            looks.Add(look); look();
            b.MouseEnter += delegate { b.Background = B("#FF262C38"); }; b.MouseLeave += delegate { b.Background = B("#01000000"); };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; set(!get()); foreach (var a in looks) a(); wayShow(); };
            return b;
        }
        // a number that may be empty. The wheel turns it only where nothing scrolls (step > 0)
        Border WayNum(Func<int?> get, Action<int?> set, int start, int hi, int step, double w, string hint, string tip, List<Action> looks)
        {
            var tb = new TextBox { Width = w, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(0, 0, 0, 1),
                Background = B("#00000000"), Foreground = B("#FFFFFFFF"), CaretBrush = B("#FFF3E9DC"), BorderThickness = new Thickness(0), FontFamily = Look.Ui, MaxLength = 3 };
            var gh = T(hint, 10.5, "#5F6572"); gh.HorizontalAlignment = HorizontalAlignment.Center; gh.IsHitTestVisible = false; var g = new Grid(); g.Children.Add(gh); g.Children.Add(tb); bool mine = false;
            Action look = () => { int? v = get(); mine = true; tb.Text = v == null ? "" : v.ToString(); mine = false; gh.Visibility = tb.Text == "" ? Visibility.Visible : Visibility.Hidden; }; looks.Add(look); look();
            Action<int?> put = v => { if (v != null) v = v < 1 ? (int?)null : Math.Min(hi, v.Value); if (v != get()) { set(v); wayShow(); } };
            tb.PreviewMouseLeftButtonDown += (o, e) => { if (tb.IsKeyboardFocusWithin) return; e.Handled = true; TakeKeys(); tb.Focus(); tb.SelectAll(); };
            tb.GotKeyboardFocus += delegate { tb.SelectAll(); };
            tb.TextChanged += delegate { gh.Visibility = tb.Text == "" ? Visibility.Visible : Visibility.Hidden; int v; if (mine) return; if (tb.Text.Trim() == "") put(null); else if (int.TryParse(tb.Text, out v)) put(v); };
            tb.LostKeyboardFocus += delegate { foreach (var a in looks) a(); };
            tb.KeyDown += (o, e) => { if (e.Key == Key.Return || e.Key == Key.Escape) { e.Handled = true; GiveKeys(); } };
            var f = new Border { CornerRadius = new CornerRadius(4), Background = B("#FF2A2E38"), Child = g, VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.IBeam, ToolTip = tip };
            f.MouseLeftButtonUp += (o, e) => e.Handled = true;
            if (step > 0) f.PreviewMouseWheel += (o, e) => { e.Handled = true; int? v = get(); put(v == null ? (e.Delta > 0 ? start : (int?)null) : v + (e.Delta > 0 ? step : -step)); look(); };
            return f;
        }
        TextBox WayText(string text, double w, int max)
        {
            var tb = new TextBox { Width = w, FontSize = 11.5, Padding = new Thickness(4, 1, 4, 2), Background = B("#FF2A2E38"), Foreground = B("#FFFFFFFF"), CaretBrush = B("#FFF3E9DC"), BorderThickness = new Thickness(0), FontFamily = Look.Ui, MaxLength = max, Text = text, VerticalAlignment = VerticalAlignment.Center };
            tb.PreviewMouseLeftButtonDown += (o, e) => { if (tb.IsKeyboardFocusWithin) return; e.Handled = true; TakeKeys(); tb.Focus(); tb.CaretIndex = tb.Text.Length; };
            tb.KeyDown += (o, e) => { if (e.Key == Key.Escape) { e.Handled = true; GiveKeys(); } };
            return tb;
        }
        Border WayBtn(string text, string bg, string over, string tip, Action act)
        {
            var b = new Border { Background = B(bg), CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 2, 10, 3), Margin = new Thickness(5, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = tip, Tag = text, Child = T(text, 11.5, "#FFFFFF", FontWeights.SemiBold) };
            b.MouseEnter += delegate { b.Background = B(over); }; b.MouseLeave += delegate { b.Background = B(bg); };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true; b.MouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            return b;
        }
        const string ThinBar = "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
            "<Border Background='#FF14161B' CornerRadius='4'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
            "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='t' Background='#FF434957' CornerRadius='4'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='t' Property='Background' Value='#FF5E6677'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Border></ControlTemplate></Setter.Value></Setter></Style>";
        // the 32 mods: tick · tick · name · what it pays · how much · waystone drop · from how many %
        static readonly double[] WayCols = { 44, 50, 0, 126, 112, 62, 72 };
        static Grid WayRow(params UIElement[] cells)
        {
            var g = new Grid(); foreach (var w in WayCols) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w > 0 ? new GridLength(w) : new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < cells.Length; i++) if (cells[i] != null) { Grid.SetColumn(cells[i], i); g.Children.Add(cells[i]); } return g;
        }
        static string Squash(string s) { return Regex.Replace(s ?? "", @"[\s#%•]+", "").ToLowerInvariant(); }
        UIElement WayTable(double width, List<Action> marks, List<Action> looks, out ScrollViewer list, out Action place)
        {
            var body = new StackPanel { Width = width - 13, HorizontalAlignment = HorizontalAlignment.Left }; var sv = list = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body };
            sv.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), System.Windows.Markup.XamlReader.Parse(ThinBar)); sv.ScrollChanged += delegate { wayScroll = sv.VerticalOffset; };
            var rows = new Dictionary<WayMod, Border>();
            foreach (var x in wayBook.Mods)
            {
                var m = x; int c = Math.Max(0, Array.IndexOf(WayCat, m.Cat)); Func<Dictionary<string, int?>> mine = () => way.No.ContainsKey(m.Id) ? way.No : way.Want.ContainsKey(m.Id) ? way.Want : null; Action look = null;
                Func<bool, Border> tick = no =>
                {
                    var t = T(no ? "✕" : "✓", 10.5, "#14161B", FontWeights.Bold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
                    var box = new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Child = t }; var hit = new Border { Background = B("#01000000"), Cursor = Cursors.Hand, Child = box, Tag = (no ? "no " : "want ") + m.Id, ToolTip = no ? "ไม่เอาม็อดนี้" : "อยากได้ม็อดนี้" };
                    looks.Add(() => { bool on = (no ? way.No : way.Want).ContainsKey(m.Id); t.Visibility = on ? Visibility.Visible : Visibility.Hidden; box.Background = B(on ? (no ? "#FFE0645C" : "#FF6FE39A") : "#FF14161B"); box.BorderBrush = B(on ? (no ? "#FFE0645C" : "#FF6FE39A") : "#FF4A505C"); });
                    hit.MouseLeftButtonDown += (s, e) => e.Handled = true;
                    hit.MouseLeftButtonUp += (s, e) =>
                    {
                        e.Handled = true; var to = no ? way.No : way.Want; var other = no ? way.Want : way.No; int? v = null; if (other.ContainsKey(m.Id)) { v = other[m.Id]; other.Remove(m.Id); }   // one side only; the number moves along
                        if (to.ContainsKey(m.Id)) to.Remove(m.Id); else to[m.Id] = v; foreach (var a in looks) a(); wayShow();
                    };
                    return hit;
                };
                var nm = T(m.Short[wayLang], 11.5, "#C9CDD6"); nm.TextTrimming = TextTrimming.CharacterEllipsis; nm.VerticalAlignment = VerticalAlignment.Center; nm.Margin = new Thickness(5, 0, 5, 0); nm.ToolTip = m.Text[wayLang];
                var pt = T(WayCatName[c], 10.5, WayCatInk[c]); var pill = new Border { Background = B(WayCatBg[c]), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 0, 6, 1), Child = pt, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, ToolTip = WayCatTip[c] };
                var pay = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; pay.Children.Add(new Border { Width = m.Pay * 2.6, Height = 8, CornerRadius = new CornerRadius(2), Background = B(WayCatInk[c]), Margin = new Thickness(5, 1, 6, 0) }); pay.Children.Add(T("+" + m.Pay + "%", 11.5, WayCatInk[c], FontWeights.Bold));
                var dr = T("+" + m.Drop + "%", 11.5, "#C9CDD6"); dr.HorizontalAlignment = HorizontalAlignment.Center; dr.VerticalAlignment = VerticalAlignment.Center;
                var from = new Grid { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; var rg = T(m.Num ? m.Lo + "–" + m.Hi : "ไม่มีเลข", 10.5, "#6E737D"); rg.HorizontalAlignment = HorizontalAlignment.Center; rg.ToolTip = m.Num ? "ม็อดนี้สุ่มออกได้ " + m.Lo + "–" + m.Hi + "% · ติ๊กก่อน แล้วช่องใส่เลขจะขึ้น" : "ม็อดนี้ไม่มีตัวเลขให้ตั้ง"; from.Children.Add(rg); Border num = null;
                if (m.Num) { num = WayNum(() => { var d = mine(); return d == null ? null : d[m.Id]; }, v => { var d = mine(); if (d != null) d[m.Id] = v; }, m.Lo, 999, 0, 46, m.Lo + "–" + m.Hi, "ใส่เลข = นับเฉพาะที่ออก % นี้ขึ้นไป · ว่าง = เท่าไรก็ได้ (ม็อดนี้ออกได้ " + m.Lo + "–" + m.Hi + ")", looks); num.BorderThickness = new Thickness(1); num.BorderBrush = B("#FF5A606E"); num.Tag = "num " + m.Id; from.Children.Add(num); }
                var row = new Border { Height = 21, BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = B("#FF262A33"), Child = WayRow(tick(true), tick(false), nm, pill, pay, dr, from), Tag = "row " + m.Id }; bool over = false;
                look = () =>
                {
                    bool no = way.No.ContainsKey(m.Id), want = way.Want.ContainsKey(m.Id); row.Background = B(no ? "#FF3A1F21" : want ? "#FF1B3527" : over ? "#FF262C38" : "#01000000"); nm.Foreground = B(no || want ? "#FFFFFFFF" : "#FFC9CDD6");
                    if (num != null) { num.Visibility = no || want ? Visibility.Visible : Visibility.Hidden; rg.Visibility = no || want ? Visibility.Hidden : Visibility.Visible; }
                };
                looks.Add(look); row.MouseEnter += delegate { over = true; look(); }; row.MouseLeave += delegate { over = false; look(); }; rows[m] = row;
            }
            foreach (var a in looks) a();

            // the line above the table: find a name · how many · one of them / all of them
            var top = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 5) }; var find = WayText(wayFind, 176, 40); var hint = T("ค้นหาชื่อม็อด หรือหมวด", 11, "#5F6572"); hint.IsHitTestVisible = false; hint.Margin = new Thickness(6, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center;
            find.KeyDown += (s, e) => { if (e.Key == Key.Return) { e.Handled = true; GiveKeys(); } }; find.Tag = "way-find"; find.Padding = new Thickness(4, 1, 20, 2);
            var cx = new Border { Background = B("#01000000"), Padding = new Thickness(6, 0, 6, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Child = T("✕", 10.5, "#C9CDD6"), Tag = "way-find-clear", ToolTip = "ล้างคำค้นหา" };
            cx.MouseLeftButtonDown += (s, e) => e.Handled = true; cx.MouseLeftButtonUp += (s, e) => { e.Handled = true; find.Text = ""; }; var fg = new Grid(); fg.Children.Add(find); fg.Children.Add(hint); fg.Children.Add(cx); top.Children.Add(fg);
            var many = T("", 11, "#8A8F99"); many.Margin = new Thickness(10, 0, 0, 0); many.VerticalAlignment = VerticalAlignment.Center; many.Tag = "way-many"; top.Children.Add(many); int seen = 0;
            Action say = () => many.Text = (seen < rows.Count ? "เจอ " + seen + " จาก " + rows.Count : rows.Count + " ม็อด") + " · ไม่เอา " + way.No.Count + " · อยากได้ " + way.Want.Count; marks.Add(say);
            foreach (var all in new[] { true, false })
            {
                bool k = all; var t = T(all ? "ต้องมีครบ" : "มีอย่างใดอย่างหนึ่ง", 11, "#8A8F99", FontWeights.SemiBold); var b = new Border { Background = B("#01000000"), Padding = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand, Child = t, Tag = all ? "way-all" : "way-any", ToolTip = "ใช้เมื่อติ๊ก อยากได้ ไว้หลายม็อด", VerticalAlignment = VerticalAlignment.Center };
                marks.Add(() => t.Foreground = B(way.All == k ? "#FF6FE39A" : "#FF6E737D")); b.MouseLeftButtonDown += (s, e) => e.Handled = true; b.MouseLeftButtonUp += (s, e) => { e.Handled = true; way.All = k; wayShow(); }; DockPanel.SetDock(b, Dock.Right); top.Children.Add(b);
            }
            var wl = T("อยากได้:", 11, "#8A8F99"); wl.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(wl, Dock.Right); top.Children.Add(wl);

            // headings: a click sorts, a second one turns it round
            var heads = new List<Action>(); Action put = null;
            Func<string, string, string, bool, UIElement> head = (key, text, tip, mid) =>
            {
                var t = T(text, 10.5, "#8A8F99", FontWeights.SemiBold); t.HorizontalAlignment = mid ? HorizontalAlignment.Center : HorizontalAlignment.Left; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(mid ? 0 : 5, 0, 0, 0); var b = new Border { Background = B("#01000000"), Child = t, ToolTip = tip }; if (key == null) return b;
                b.Cursor = Cursors.Hand; b.Tag = "sort " + key; heads.Add(() => { bool on = waySort == key; t.Text = text + (on ? (wayUp ? " ▲" : " ▼") : ""); t.Foreground = B(on ? "#FFFFFFFF" : "#FFA6ABB6"); });
                b.MouseLeftButtonDown += (s, e) => e.Handled = true; b.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (waySort == key) wayUp = !wayUp; else { waySort = key; wayUp = false; } put(); sv.ScrollToTop(); }; return b;
            };
            var hr = new Border { Background = B("#FF23262F"), CornerRadius = new CornerRadius(6, 6, 0, 0), Height = 22, Child = new Border { Width = width - 13, HorizontalAlignment = HorizontalAlignment.Left, Child = WayRow(head("no", "ไม่เอา", "กด = เอาม็อดที่ไม่เอาขึ้นก่อน", true), head("want", "อยากได้", "กด = เอาม็อดที่อยากได้ขึ้นก่อน", true), head("n", "ม็อด", "ชื่อย่อ · ชี้เมาส์ที่ชื่อ = ชื่อเต็มในเกม · กด = เรียงตามชื่อ", false), head("c", "หมวดรางวัล", "กด = เรียงตามหมวด", false), head("v", "รางวัล", "ศิลาที่มีม็อดนี้ได้เพิ่มเท่าไร · หลายม็อดบวกกัน · กด = เรียงตามรางวัล", false), head("d", "ดรอปศิลา", "โอกาสดรอปศิลานำทางที่ได้เพิ่ม · กด = เรียง", true), head(null, "ตั้งแต่กี่ %", "ติ๊กม็อดแล้วใส่เลขได้: นับเฉพาะที่ออก % นี้ขึ้นไป · ว่าง = เท่าไรก็ได้", true)) } };
            var none = T("ไม่พบม็อดที่ค้นหา", 11.5, "#8A8F99"); none.Margin = new Thickness(10, 10, 0, 0);
            place = put = () =>
            {
                foreach (var a in heads) a(); hint.Visibility = find.Text == "" ? Visibility.Visible : Visibility.Hidden; cx.Visibility = find.Text == "" ? Visibility.Hidden : Visibility.Visible;
                var words = find.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Squash).Where(w => w != "").ToArray(); Func<WayMod, string> hay = m => Squash(m.Short[0] + "|" + m.Short[1] + "|" + m.Text[0] + "|" + m.Text[1] + "|" + WayCatName[Math.Max(0, Array.IndexOf(WayCat, m.Cat))]);
                Func<WayMod, int> side = m => way.No.ContainsKey(m.Id) ? 1 : way.Want.ContainsKey(m.Id) ? 2 : 0;
                Func<WayMod, int> rank = m => waySort == "no" ? new[] { 0, 2, 1 }[side(m)] : waySort == "want" ? side(m) : waySort == "c" ? -Array.IndexOf(WayCat, m.Cat) : waySort == "d" ? m.Drop : m.Pay;
                IEnumerable<WayMod> l = wayBook.Mods.Where(m => words.Length == 0 || words.All(hay(m).Contains)); var cmp = StringComparer.Create(new System.Globalization.CultureInfo("th-TH"), true);
                l = waySort == "n" ? (wayUp ? l.OrderByDescending(m => m.Short[wayLang], cmp) : l.OrderBy(m => m.Short[wayLang], cmp)) : (wayUp ? l.OrderBy(rank) : l.OrderByDescending(rank)).ThenByDescending(m => m.Pay).ThenByDescending(m => m.Drop);
                var show = l.ToList(); body.Children.Clear(); foreach (var m in show) body.Children.Add(rows[m]); if (show.Count == 0) body.Children.Add(none); seen = show.Count; say();
            };
            find.TextChanged += delegate { wayFind = find.Text; put(); sv.ScrollToTop(); }; put();
            var sp = new StackPanel(); sp.Children.Add(top); sp.Children.Add(hr); sp.Children.Add(new Border { Background = B("#FF1C1F26"), CornerRadius = new CornerRadius(0, 0, 6, 6), Child = sv }); return sp;
        }

        // the row of sets: a click ticks everything below; the lit one = exactly what is ticked now, "แก้แล้ว" = changed since it was used
        UIElement WaySetRow(List<Action> marks, Action<string, string> tell)
        {
            var wrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; Action again = () => { GiveKeysIfTyping(); SaveSoon(); ShowWay(); };
            Func<UIElement, UIElement> add = u => { ((FrameworkElement)u).Margin = new Thickness(0, 0, 5, 3); ((FrameworkElement)u).VerticalAlignment = VerticalAlignment.Center; wrap.Children.Add(u); return u; };
            Func<string, UIElement> small = s => { var t = T(s, 11.5, "#8A8F99"); add(t); t.Margin = new Thickness(3, 0, 6, 3); return t; };
            small(wayMode == 2 ? "แก้ชื่อ / ลบชุด" : "ชุด");
            foreach (var x in waySets.ToList())
            {
                var one = x;
                if (wayMode == 2)
                {
                    var tb = WayText(one.Name, double.NaN, 30); tb.MinWidth = 60; tb.Tag = "name " + one.Name; var warn = B("#FFFF9C92"); var fine = B("#FFFFFFFF");
                    tb.TextChanged += delegate { var n = tb.Text.Trim(); bool ok = n != "" && !waySets.Any(s => s != one && s.Name == n); tb.Foreground = ok ? fine : warn; tb.ToolTip = ok ? null : n == "" ? "ต้องมีชื่อ" : "มีชุดชื่อนี้แล้ว"; if (!ok) return; if (wayAt == one.Name) wayAt = n; one.Name = n; SaveSoon(); };
                    tb.LostKeyboardFocus += delegate { if (tb.Text.Trim() != one.Name) tb.Text = one.Name; }; tb.KeyDown += (s, e) => { if (e.Key == Key.Return) { e.Handled = true; GiveKeys(); } };
                    var del = new Border { Background = B("#01000000"), Padding = new Thickness(6, 0, 7, 0), Child = T("✕", 11, "#FF9C92"), ToolTip = "ลบชุดนี้", Tag = "del " + one.Name, Cursor = Cursors.Hand };
                    del.MouseLeftButtonDown += (s, e) => e.Handled = true; del.MouseLeftButtonUp += (s, e) => { e.Handled = true; wayGone = one; wayGoneAt = waySets.IndexOf(one); waySets.Remove(one); if (wayAt == one.Name) wayAt = null; again(); };
                    var h = new StackPanel { Orientation = Orientation.Horizontal }; h.Children.Add(tb); h.Children.Add(del); add(new Border { Background = B("#FF2A2E38"), CornerRadius = new CornerRadius(5), Child = h, Padding = new Thickness(2, 0, 0, 0) }); continue;
                }
                var t1 = T(one.Name, 11.5, "#F3E9DC"); var chip = new Border { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(9, 1, 9, 2), Cursor = Cursors.Hand, Child = t1, Tag = "set " + one.Name, ToolTip = (one.Tip == null ? "" : one.Tip + "\n") + wayBook.Make(one.Pick, wayLang) };
                marks.Add(() =>
                {
                    bool on = WayLit() == one, was = !on && WayLit() == null && wayAt == one.Name; t1.Text = (on ? "✓ " : "") + one.Name + (was ? " · แก้แล้ว" : ""); t1.Foreground = B(on || was ? "#FFFFFFFF" : "#FFC9CDD6"); chip.Background = B(on ? "#FF6B3A14" : "#FF262A33"); chip.BorderBrush = B(on || was ? "#FFF08A3C" : "#FF3A404C");
                });
                chip.MouseLeftButtonDown += (s, e) => e.Handled = true; chip.MouseLeftButtonUp += (s, e) => { e.Handled = true; var p = Copy(one.Pick); p.Round = way.Round; way = p; wayAt = one.Name; waySort = "no"; wayUp = false; wayFind = ""; wayScroll = 0; again(); }; add(chip);
            }
            if (wayMode == 2)
            {
                if (waySets.Count == 0) small("ยังไม่มีชุด");
                if (wayGone != null) { var g = wayGone; add(WayBtn("เอา \"" + g.Name + "\" กลับ", "#FF5A4A1C", "#FF715E26", "เอาชุดที่เพิ่งลบกลับมา", () => { g.Name = WayName(g.Name, g); waySets.Insert(Math.Min(wayGoneAt, waySets.Count), g); wayGone = null; again(); })); ((FrameworkElement)wrap.Children[wrap.Children.Count - 1]).Tag = "way-undo"; }
                add(WayBtn("คืนชุดแนะนำ", "#FF2A2E38", "#FF3A404C", "เอาชุดแนะนำของโปรแกรมที่ลบไปกลับมา · ชุดที่ชื่อเดียวกันไม่ถูกทับ", () =>
                {
                    var r = WayReady(); var miss = r == null ? new List<WaySet>() : r.Where(s => !waySets.Any(y => y.Name == s.Name)).ToList(); waySets.AddRange(miss); waySay = r == null ? "ไม่พบไฟล์ชุดแนะนำ" : miss.Count == 0 ? "ชุดแนะนำอยู่ครบแล้ว" : "เอากลับมา " + miss.Count + " ชุด"; waySayC = r == null ? "#FFFF9C92" : "#FF6FE39A"; again();
                }));
                add(WayBtn("เสร็จ", "#FF236B45", "#FF2D8757", "กลับไปหน้าเลือกชุด", () => { wayMode = 0; wayGone = null; again(); })); return wrap;
            }
            if (wayMode == 1)
            {
                var name = WayText("", 150, 30); name.Tag = "way-name"; var hint = T("ชื่อชุดใหม่", 11, "#5F6572"); hint.IsHitTestVisible = false; hint.Margin = new Thickness(6, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center; name.TextChanged += delegate { hint.Visibility = name.Text == "" ? Visibility.Visible : Visibility.Hidden; };
                var ng = new Grid(); ng.Children.Add(name); ng.Children.Add(hint); add(ng);
                Action keep = () =>
                {
                    if (wayBook.Make(way, wayLang) == "") { tell("ยังไม่ได้ติ๊กอะไรเลย ติ๊กก่อนแล้วค่อยเพิ่มชุด", "#FFFFC27A"); return; }
                    var nm = name.Text.Trim(); if (nm == "") { int i = 1; while (waySets.Any(s => s.Name == "ชุดที่ " + i)) i++; nm = "ชุดที่ " + i; } nm = WayName(nm, null);
                    waySets.Add(new WaySet { Name = nm, Pick = Copy(way) }); wayAt = nm; wayMode = 0; waySay = "เพิ่มชุด " + nm + " แล้ว"; waySayC = "#FF6FE39A"; again();
                };
                name.KeyDown += (s, e) => { if (e.Key == Key.Return) { e.Handled = true; keep(); } };
                add(WayBtn("เก็บเป็นชุดใหม่", "#FF236B45", "#FF2D8757", "เก็บที่ติ๊กอยู่ตอนนี้เป็นชุดใหม่ · ไม่ใส่ชื่อ = ตั้งให้เอง", keep)); add(WayBtn("ยกเลิก", "#FF2A2E38", "#FF3A404C", "ไม่เพิ่มแล้ว", () => { wayMode = 0; again(); })); return wrap;
            }
            var save = WayBtn("บันทึกทับ", "#FF236B45", "#FF2D8757", "บันทึกที่ติ๊กตอนนี้ทับชุดที่แก้อยู่", () => { var s = waySets.FirstOrDefault(y => y.Name == wayAt); if (s == null) return; if (wayBook.Make(way, wayLang) == "") { tell("ยังไม่ได้ติ๊กอะไรเลย", "#FFFFC27A"); return; } s.Pick = Copy(way); s.Tip = null; waySay = "บันทึกชุด " + s.Name + " แล้ว"; waySayC = "#FF6FE39A"; again(); });
            add(save); marks.Add(() => save.Visibility = WayLit() == null && waySets.Any(s => s.Name == wayAt) ? Visibility.Visible : Visibility.Collapsed);
            add(WayBtn("+ เพิ่มชุด", "#FF5A4A1C", "#FF715E26", "เก็บที่ติ๊กอยู่ตอนนี้เป็นชุดใหม่", () => { wayMode = 1; again(); })); add(WayBtn("แก้ชื่อ / ลบ", "#FF2A2E38", "#FF3A404C", "เปลี่ยนชื่อหรือลบชุด", () => { wayMode = 2; wayGone = null; again(); })); return wrap;
        }
        WaySet WayLit()   // the set that is exactly what is ticked now (the one used last first)
        {
            Func<WaySet, bool> same = s => { bool r = s.Pick.Round; s.Pick.Round = way.Round; bool y = SameWay(s.Pick, way); s.Pick.Round = r; return y; };   // rounding belongs to the card, not to a set
            return waySets.FirstOrDefault(s => s.Name == wayAt && same(s)) ?? waySets.FirstOrDefault(same);
        }

        void ShowWay()
        {
            try { if (wayBook == null) wayBook = WayBook.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "waystone.json")); }
            catch (Exception ex) { Log.Write("waystone.json: " + ex.Message); MenuPage(T("ไม่พบไฟล์ data\\waystone.json", 12.5, "#FFC27A"), true); return; }
            if (!wayOwn) { var r = WayReady(); if (r != null) { waySets.InsertRange(0, r.Where(x => !waySets.Any(y => y.Name == x.Name))); wayOwn = true; SaveSoon(); } }   // the first time: the ready-made ones become the owner's own
            bool again = calc && open; double left = Left, top = Top; StartCard(); if (!again) { wayFind = ""; wayMode = 0; wayGone = null; wayScroll = 0; } double scroll = wayScroll; const double W = 850, LeftW = 188, Gap = 8;
            var card = SmallCard(); var sp = new StackPanel { Width = W }; var looks = new List<Action>();

            var head = new DockPanel { Background = B("#01000000"), Cursor = Cursors.SizeAll, LastChildFill = false, Margin = new Thickness(0, 0, 0, 5) };
            head.Children.Add(T("Waystone Regex", 12.5, "#F08A3C", FontWeights.SemiBold)); head.Children.Add(FoldBtn());
            foreach (int l in new[] { 1, 0 })
            {
                int k = l; var t = T(l == 0 ? "เกมภาษาไทย" : "English", 11.5, wayLang == l ? "#F08A3C" : "#8A8F99", FontWeights.SemiBold);
                var b = new Border { Background = B("#01000000"), Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(0, 0, l == 1 ? 10 : 0, 0), Cursor = Cursors.Hand, Child = t, ToolTip = l == 0 ? "คำค้นสำหรับเกมที่ตั้งเป็นภาษาไทย" : "คำค้นสำหรับเกมที่ตั้งเป็นภาษาอังกฤษ", Tag = l == 0 ? "lang-th" : "lang-en" };
                b.MouseLeftButtonDown += (s, e) => e.Handled = true; b.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (wayLang == k) return; wayLang = k; SaveSoon(); ShowWay(); }; DockPanel.SetDock(b, Dock.Right); head.Children.Add(b);
            }
            Draggable(head, null); sp.Children.Add(head);

            // the line itself
            var line = T("", 12.5, "#FFFFFF"); line.TextWrapping = TextWrapping.Wrap; line.MinHeight = 51; line.VerticalAlignment = VerticalAlignment.Top;   // room for 250 letters: the buttons below stay where they are
            var count = T("", 11, "#8A8F99"); var say = T("", 11.5, "#FFC27A"); say.Margin = new Thickness(10, 0, 0, 0);
            Border copy = null; DispatcherTimer back = null; Action<string, string> tell = (s, c) => { say.Text = s; say.Foreground = B(c); if (back != null) back.Stop(); back = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; back.Tick += delegate { ((DispatcherTimer)back).Stop(); say.Text = ""; }; back.Start(); };
            Action<bool> clip = hand =>
            {
                var s = wayBook.Make(way, wayLang); if (s == "") { if (hand) tell("ยังไม่ได้เลือกอะไรเลย", "#FFFFC27A"); return; }
                if ((wayClip ?? Native.ClipSet)(s)) tell("คัดลอกแล้ว วางในช่องค้นหาของคลังด้วย Ctrl+V", "#FF6FE39A"); else tell("คัดลอกไม่ได้ ลองกดอีกครั้ง", "#FFFF9C92");
            };
            var bar = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 6, 0, 0) }; bar.Children.Add(count); bar.Children.Add(say);
            Action<UIElement> right = u => { DockPanel.SetDock(u, Dock.Right); bar.Children.Add(u); };
            right(WayBtn("ล้าง", "#FF7A2A2A", "#FF963434", "ล้างที่เลือกไว้ทั้งหมด (ชุดที่บันทึกไว้ไม่หาย)", () => { way = new WayPick { Round = way.Round }; wayAt = null; if (waySort == "no" || waySort == "want") { waySort = "v"; wayUp = false; } SaveSoon(); ShowWay(); }));
            var trade = WayBtn("ค้นในตลาด", "#FF1F4E6B", "#FF286486", "เปิดเว็บตลาดทางการในเบราว์เซอร์ (จะเด้งขึ้นมาทับเกม)", () =>
            {
                var url = wayBook.TradeUrl(way, wayLang, px.League, wayPrice, WayCurId[wayCur]); if (wayOpen != null) { wayOpen(url); return; }
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception ex) { Log.Write("way trade: " + ex.Message); tell("เปิดเบราว์เซอร์ไม่ได้", "#FFFF9C92"); }
            }); right(trade);
            right(copy = WayBtn("คัดลอก", "#FF236B45", "#FF2D8757", "คัดลอกไปวางในช่องค้นหาของคลัง", () => clip(true)));
            var lineBox = new StackPanel(); lineBox.Children.Add(line); lineBox.Children.Add(bar);
            sp.Children.Add(new Border { Background = B("#FF0F1115"), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 7, 8, 7), Child = lineBox, MinHeight = 60 });

            var marks = new List<Action>(); sp.Children.Add(WaySetRow(marks, tell));

            // own text · copy by itself · the highest price for the trade search
            var opt = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 3, 0, 6) };
            opt.Children.Add(WayTick("ใส่ข้อความเอง", "ต่อท้ายคำค้นตามที่พิมพ์", "#FFF08A3C", () => way.UseText, v => way.UseText = v, looks));
            var own = WayText(way.Text, 170, 200); own.TextChanged += delegate { way.Text = own.Text; if (own.Text != "" && !way.UseText) { way.UseText = true; foreach (var a in looks) a(); } wayShow(); }; opt.Children.Add(own);
            var au = WayTick("คัดลอกให้เองทุกครั้งที่เลือก", null, "#FFF08A3C", () => wayAuto, v => wayAuto = v, looks); au.Margin = new Thickness(12, 0, 0, 0); opt.Children.Add(au);
            var cur = T(WayCurName[wayCur], 11.5, "#F3E9DC", FontWeights.SemiBold); var cb = new Border { Background = B("#FF2A2E38"), CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 0, 7, 1), Margin = new Thickness(4, 0, 0, 0), Cursor = Cursors.Hand, Child = cur, VerticalAlignment = VerticalAlignment.Center, ToolTip = "คลิก = เปลี่ยนหน่วย Ex / Chaos / Div" };
            cb.MouseLeftButtonDown += (s, e) => e.Handled = true; cb.MouseLeftButtonUp += (s, e) => { e.Handled = true; wayCur = (wayCur + 1) % 3; cur.Text = WayCurName[wayCur]; SaveSoon(); }; DockPanel.SetDock(cb, Dock.Right); opt.Children.Add(cb);
            var pr = WayNum(() => wayPrice > 0 ? wayPrice : (int?)null, v => wayPrice = v ?? 0, 1, 999, 1, 40, "—", "ใช้ตอนกด ค้นในตลาด เท่านั้น ไม่อยู่ในคำค้นของคลัง", looks); pr.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(pr, Dock.Right); opt.Children.Add(pr);
            var pl = T("ราคาในตลาดไม่เกิน", 11.5, "#8A8F99"); pl.Margin = new Thickness(0, 0, 6, 0); DockPanel.SetDock(pl, Dock.Right); opt.Children.Add(pl); sp.Children.Add(opt);

            // the settings, one under another, left of the table
            Func<string, UIElement, Func<bool>, UIElement> pair = (t, u, set) => { var d = new DockPanel { LastChildFill = false, Margin = new Thickness(3, 2, 0, 2) }; var lb = T(t, 11.5, "#C9CDD6"); marks.Add(() => lb.Foreground = B(set() ? "#FFF08A3C" : "#FFC9CDD6")); d.Children.Add(lb); DockPanel.SetDock(u, Dock.Right); d.Children.Add(u); return d; };
            var a1 = new StackPanel(); var pn = new[] { "ความหายากไอเทม", "ขนาดกองมอน", "ความหายากมอน", "ประสิทธิภาพมอน", "โอกาสดรอปศิลา" };
            for (int i = 0; i < 5; i++) { int k = i; a1.Children.Add(pair(pn[i], WayNum(() => way.Prop[k], v => way.Prop[k] = v, 10, 999, 5, 42, "%", "ตั้งแต่กี่ % ขึ้นไป · ว่าง = ไม่สนใจ · ลูกกลิ้งเมาส์ = ทีละ 5", looks), () => way.Prop[k] > 0)); }
            var a2 = new StackPanel(); Action after = () => wayShow();
            a2.Children.Add(pair("ระดับต่ำสุด", NumBox(() => way.Tier1, v => { way.Tier1 = v; after(); }, 1, 16, 42, 11.5, "1–16 · ลูกกลิ้งเมาส์ = ทีละ 1"), () => way.Tier1 != 1)); a2.Children.Add(pair("ระดับสูงสุด", NumBox(() => way.Tier2, v => { way.Tier2 = v; after(); }, 1, 16, 42, 11.5, "1–16 · ลูกกลิ้งเมาส์ = ทีละ 1"), () => way.Tier2 != 16));
            a2.Children.Add(pair("คืนชีพต่ำสุด", NumBox(() => way.Rev1, v => { way.Rev1 = v; after(); }, 0, 6, 42, 11.5, "0–6 · ลูกกลิ้งเมาส์ = ทีละ 1"), () => way.Rev1 != 0)); a2.Children.Add(pair("คืนชีพสูงสุด", NumBox(() => way.Rev2, v => { way.Rev2 = v; after(); }, 0, 6, 42, 11.5, "0–6 · ลูกกลิ้งเมาส์ = ทีละ 1"), () => way.Rev2 != 6));
            var nt = T("คืนชีพ 0 ทั้งคู่ = ศิลาที่มี 6 ม็อดขึ้นไป", 10.5, "#8A8F99"); nt.TextWrapping = TextWrapping.Wrap; nt.Margin = new Thickness(3, 2, 0, 0); a2.Children.Add(nt);
            var a3 = new Grid(); a3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.62, GridUnitType.Star) }); a3.ColumnDefinitions.Add(new ColumnDefinition());
            var r1 = new StackPanel(); r1.Children.Add(WayTick("แรร์", null, "#FFEFCF6A", () => way.Rare, v => way.Rare = v, looks)); r1.Children.Add(WayTick("เมจิก", null, "#FF7C9CF7", () => way.Magic, v => way.Magic = v, looks)); r1.Children.Add(WayTick("ปกติ", null, "#FFC9CDD6", () => way.Normal, v => way.Normal = v, looks));
            var r2 = new StackPanel(); r2.Children.Add(WayTick("มีมลทิน", null, "#FFE0645C", () => way.Corrupted, v => way.Corrupted = v, looks)); r2.Children.Add(WayTick("ไม่มีมลทิน", null, "#FF6FE39A", () => way.Clean, v => way.Clean = v, looks)); r2.Children.Add(WayTick("มีเดลิเรียม", "ผู้เล่น ในด่าน จะอยู่ใน เดลิเรียม #%", "#FFC9CDD6", () => way.Delirious, v => way.Delirious = v, looks));
            Grid.SetColumn(r2, 1); a3.Children.Add(r1); a3.Children.Add(r2); var a3s = new StackPanel(); a3s.Children.Add(a3);
            var rd = WayTick("ปัดเลขลงหลักสิบ", "คำค้นสั้นลง เช่น 37 เป็น 30 ใช้ตอนคำค้นยาวเกิน 250 ตัว", "#FFF08A3C", () => way.Round, v => way.Round = v, looks); rd.Margin = new Thickness(0, 3, 0, 0); a3s.Children.Add(rd);
            var side = new StackPanel { Width = LeftW }; foreach (var x in new[] { WayBox("ผลตอบแทน (อย่างน้อย)", a1, "#F08A3C"), WayBox("ระดับ และสิทธิ์คืนชีพ", a2, "#F08A3C"), WayBox("ความหายาก และสถานะ", a3s, "#F08A3C") }) { x.Margin = new Thickness(0, side.Children.Count == 0 ? 0 : 6, 0, 0); side.Children.Add(x); }
            ScrollViewer list; Action place; var table = WayTable(W - LeftW - Gap, marks, looks, out list, out place); var both = new DockPanel(); DockPanel.SetDock(side, Dock.Left); both.Children.Add(side); ((FrameworkElement)table).Margin = new Thickness(Gap, 0, 0, 0); both.Children.Add(table); sp.Children.Add(both);
            side.Measure(new Size(LeftW, 2000)); list.Height = 100; table.Measure(new Size(W - LeftW, 2000)); list.Height = Math.Max(200, 100 + side.DesiredSize.Height - table.DesiredSize.Height);   // the table ends where the settings end

            bool first = true;
            wayShow = () =>
            {
                foreach (var a in marks) a();
                var s = wayBook.Make(way, wayLang); bool over = s.Length > WayBook.Max; line.Text = s == "" ? "เลือกด้านล่าง แล้วคำค้นจะขึ้นตรงนี้" : s; line.Foreground = B(s == "" ? "#FF6E737D" : over ? "#FFFF9C92" : "#FFFFFFFF");
                count.Text = s.Length + " / " + WayBook.Max + (over ? " · ยาวเกิน เกมรับไม่หมด" : ""); count.Foreground = B(over ? "#FFFF9C92" : "#FF8A8F99");
                if (!first) { SaveSoon(); if (wayAuto && s != wayLast) clip(false); } wayLast = s; if (!first && over) { UpdateLayout(); Clamp(); } first = false;
            };
            string before = wayLast; wayShow(); if (again && wayAuto && wayLast != before && wayLast != "") clip(false);
            card.Child = sp; root.Children.Add(card); UpdateLayout(); list.ScrollToVerticalOffset(scroll); wayScroll = scroll; if (waySay != null) { tell(waySay, waySayC); waySay = null; }
            if (again) { Left = left; Top = top; } else { Left = ox; Top = up ? oy + Orb - ActualHeight : oy; } Clamp();
        }
        // --test-way <out>: the card with its real buttons, far off the screen
        static T1 Tagged<T1>(DependencyObject o, string tag) where T1 : FrameworkElement
        {
            var f = o as T1; if (f != null && tag.Equals(f.Tag)) return f; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var g = Tagged<T1>(VisualTreeHelper.GetChild(o, i), tag); if (g != null) return g; } return null;
        }
        public string SnapWay(string outBase)
        {
            var log = new StringBuilder(); Action<string, bool> check = (what, ok) => log.AppendLine((ok ? "ok   " : "FAIL ") + what); LoadState(); way = new WayPick(); waySets.Clear(); wayOwn = false; wayAt = null; wayLang = 0; wayAuto = false; wayPrice = 0;
            string clip = null, url = null; int clips = 0; wayClip = s => { clip = s; clips++; return true; }; wayOpen = s => url = s; TestOff = true; ox = oy = -20000; Show(); ShowOrb(); Pump(() => false, 200);
            if (Left > -19000) { Hide(); return "STOPPED: the test window is on the screen"; }
            OpenMenu(); { var c = (FrameworkElement)orbPop.Content; SnapEl(c, outBase + "-menu.png"); } ShowWay(); check("opens from the menu", open && calc && !MenuOpen); Pump(() => false, 200); Save(outBase + "-empty.png"); log.AppendLine("size " + ActualWidth + " x " + ActualHeight);
            Press("คัดลอก"); check("nothing chosen: nothing copied", clip == null);
            Func<string> now = () => wayBook.Make(way, wayLang); Func<int, string> id = i => wayBook.Mods[i].Id;
            Func<List<WayMod>> rows = () => { var l = new List<WayMod>(); foreach (var t in Texts(root)) { var m = wayBook.Mods.FirstOrDefault(x => x.Short[wayLang] == t); if (m != null) l.Add(m); } return l; };
            check("the table: 32 mods, best reward first", rows().Count == 32 && rows().Zip(rows().Skip(1), (a, c) => a.Pay >= c.Pay).All(x => x)); check("every mod has a group, a reward and its own short name", wayBook.Mods.All(m => WayCat.Contains(m.Cat) && m.Pay > 0 && m.Drop > 0) && wayBook.Mods.Select(m => m.Short[0]).Distinct().Count() == 32 && wayBook.Mods.Select(m => m.Short[1]).Distinct().Count() == 32);
            { var tx = Texts(root); check("the headings", new[] { "ไม่เอา", "อยากได้", "ม็อด", "หมวดรางวัล", "รางวัล ▼", "ดรอปศิลา", "ตั้งแต่กี่ %" }.All(tx.Contains)); }
            Press("แรร์"); check("tick: rare " + now(), way.Rare && now() == "\"หายาก: แ\""); Press("ไม่มีมลทิน"); Press("no " + id(0)); check("tick: not wanted " + now(), way.No.Count == 1 && way.Want.Count == 0); way.No[id(0)] = 7; Press("want " + id(0)); check("the other side: one side only, the number moves along", way.No.Count == 0 && way.Want[id(0)] == 7); Press("want " + id(0)); check("tick again: off", way.No.Count + way.Want.Count == 0);
            { var n = Tagged<Border>(root, "num " + id(0)); check("number box: hidden", n.Visibility == Visibility.Hidden); Press("no " + id(0)); check("number box: there after a tick", n.Visibility == Visibility.Visible); var box = (TextBox)((Grid)n.Child).Children[1]; box.Text = "6"; check("number typed " + now(), way.No[id(0)] == 6); box.Text = ""; check("number emptied", way.No.ContainsKey(id(0)) && way.No[id(0)] == null); Press("no " + id(0)); }
            // sorting
            foreach (var k in new[] { "d", "c", "n", "v", "no", "want" })
            {
                if (k == "no") { Press("no " + id(5)); Press("no " + id(9)); Press("want " + id(20)); } Press("sort " + k); var a = rows(); if (waySort == k && wayUp) { Press("sort " + k); a = rows(); } Press("sort " + k); var z = rows(); bool ok = a.Count == 32 && z.Count == 32;
                if (k == "d") ok &= a[0].Drop == wayBook.Mods.Max(m => m.Drop) && z[0].Drop == wayBook.Mods.Min(m => m.Drop); if (k == "c") ok &= string.Join("", a.Select(m => Array.IndexOf(WayCat, m.Cat))).SequenceEqual(string.Join("", a.Select(m => Array.IndexOf(WayCat, m.Cat)).OrderBy(x => x))) && z[0].Cat == "mrar"; if (k == "v") ok &= a[0].Pay == 25 && z[0].Pay == 6;
                if (k == "n") ok &= a[0].Id == z[31].Id; if (k == "no") ok &= a.Take(2).All(m => way.No.ContainsKey(m.Id)) && way.Want.ContainsKey(a[2].Id); if (k == "want") ok &= way.Want.ContainsKey(a[0].Id); check("sort " + k + ": " + a[0].Short[0] + " … " + a[31].Short[0], ok);
            }
            Press("ล้าง"); check("clear: the order goes back to the reward", waySort == "v" && !wayUp);
            // finding
            { Func<string, int> f = q => { Tagged<TextBox>(root, "way-find").Text = q; UpdateLayout(); return rows().Count; }; int a = f("สาป"); check("find สาป: " + a, a == 4 && rows().All(m => (m.Short[0] + m.Text[0]).Contains("สาป"))); Pump(() => false, 100); Save(outBase + "-find.png"); check("find the full name " + f("ค่าต้านทาน ทุกชนิด สูงสุด"), rows().Count == 1); check("find in English", f("flask") == 1); check("find a group", f("ความหายากมอนสเตอร์") == 5); check("two words", f("เสริม ไฟ") == 1);
                check("nothing found: says so", f("กกกก") == 0 && Texts(root).Contains("ไม่พบม็อดที่ค้นหา")); f("ไฟ"); int nn = rows().Count; Press("no " + rows()[0].Id); check("a tick while finding: the list stays, " + nn, rows().Count == nn && way.No.Count == 1); Press("เมจิก"); Press("way-find-clear"); check("find cleared: all 32", rows().Count == 32 && Tagged<TextBox>(root, "way-find").Text == ""); Press("ล้าง"); }
            way.Tier1 = 15; way.Prop[3] = 30; way.No[id(0)] = null; way.No[id(8)] = 12; way.No[id(26)] = null; way.Want[id(3)] = 20; way.Want[id(15)] = null; ShowWay(); Pump(() => false, 200); Save(outBase + "-th.png");
            clips = 0; Press("คัดลอก"); check("copy: " + clip, clip == now() && clips == 1); Pump(() => false, 100); Save(outBase + "-copied.png"); Press("way-all"); check("all of them " + now(), way.All && now().Contains("\" \"")); Press("way-any");
            Press("คัดลอกให้เองทุกครั้งที่เลือก"); clips = 0; Press("เมจิก"); check("copies by itself after a choice", clips == 1 && clip == now()); Press("คัดลอกให้เองทุกครั้งที่เลือก"); clips = 0; Press("เมจิก"); check("switched off: no copy", clips == 0);
            Press("ค้นในตลาด"); check("trade: " + (url ?? "").Split('?')[0], url != null && url.StartsWith("https://th.pathofexile.com/trade2/search/poe2/")); File.WriteAllText(outBase + "-url.txt", url ?? "");
            // the sets: the ready ones first, then everything the owner does with them
            Func<string> names = () => string.Join("|", waySets.Select(s => s.Name)); Func<string> lit = () => string.Join("|", waySets.Select(s => s.Name).Where(n => Texts(root).Contains("✓ " + n))); Func<string, bool> shown = tag => { var e = Tagged<Border>(root, tag); return e != null && e.Visibility == Visibility.Visible; };
            Press("ล้าง"); var ready = waySets.Select(s => s.Name).ToList(); check("sets: the " + ready.Count + " ready ones are there, none lit", ready.Count == WayReady().Count && wayOwn && lit() == ""); int nr = 0;
            foreach (var nm in ready)
            {
                Press("set " + nm); Pump(() => false, 100); Save(outBase + "-pre" + ++nr + ".png"); int n = way.No.Count; var top0 = rows().Take(n).ToList();
                check("set " + nm + ": lit, " + n + " ticked and on top, " + now().Length + " letters " + now(), lit() == nm && top0.All(m => way.No.ContainsKey(m.Id)) && Texts(root).Any(t => t.Contains("ไม่เอา " + n + " ·")) && now().Length <= WayBook.Max && !shown("บันทึกทับ"));
            }
            Press("set " + ready[0]); var was = now(); Press("เมจิก"); check("changed by hand: not lit, says so, can be saved", lit() == "" && Texts(root).Contains(ready[0] + " · แก้แล้ว") && shown("บันทึกทับ")); Pump(() => false, 100); Save(outBase + "-changed.png"); Press("เมจิก"); check("changed back: lit again", lit() == ready[0] && now() == was && !shown("บันทึกทับ"));
            Press("ปัดเลขลงหลักสิบ"); check("rounding on: still lit", lit() == ready[0]); Press("ปัดเลขลงหลักสิบ");
            Press("เมจิก"); var mine = now(); check("the set itself does not change by ticking", wayBook.Make(waySets[0].Pick, 0) == was); Press("บันทึกทับ"); check("saved over: lit", lit() == ready[0] && wayBook.Make(waySets[0].Pick, 0) == mine && waySets.Count == ready.Count); Press("set " + ready[1]); Press("set " + ready[0]); check("the changed set comes back", now() == mine);
            Press("+ เพิ่มชุด"); check("add: asks for a name", wayMode == 1 && Tagged<TextBox>(root, "way-name") != null); Press("ยกเลิก"); check("add: cancelled", wayMode == 0 && waySets.Count == ready.Count); Press("ปกติ"); Press("+ เพิ่มชุด"); Tagged<TextBox>(root, "way-name").Text = "ของฉัน"; Pump(() => false, 100); Save(outBase + "-add.png"); Press("เก็บเป็นชุดใหม่"); check("added: " + names(), names().EndsWith("|ของฉัน") && lit() == "ของฉัน" && wayMode == 0);
            Press("เมจิก"); Press("+ เพิ่มชุด"); Tagged<TextBox>(root, "way-name").Text = "ของฉัน"; Press("เก็บเป็นชุดใหม่"); check("the same name: nothing is written over, " + names(), names().EndsWith("|ของฉัน|ของฉัน 2")); Press("แรร์"); Press("+ เพิ่มชุด"); Press("เก็บเป็นชุดใหม่"); check("no name: named by itself", names().EndsWith("|ชุดที่ 1"));
            Press("ล้าง"); Press("+ เพิ่มชุด"); int c0 = waySets.Count; Press("เก็บเป็นชุดใหม่"); check("nothing ticked: no empty set", waySets.Count == c0 && wayMode == 1); Press("ยกเลิก");
            Press("set ของฉัน"); Press("แก้ชื่อ / ลบ"); Pump(() => false, 100); Save(outBase + "-edit.png"); { var tb = Tagged<TextBox>(root, "name ของฉัน"); tb.Text = ready[1]; check("a name that is taken: not used", waySets.Count(s => s.Name == ready[1]) == 1); tb.Text = ""; check("no name: the old one stays", names().Contains("|ของฉัน|")); tb.Text = "กันตายสุด"; check("renamed: " + names(), names().Contains("|กันตายสุด|") && wayAt == "กันตายสุด"); }
            { var keep = names(); var gone = wayBook.Make(waySets[1].Pick, 0); Press("del " + ready[1]); check("removed: " + names(), waySets.All(s => s.Name != ready[1])); Press("way-undo"); check("brought back to its place", names() == keep && wayBook.Make(waySets[1].Pick, 0) == gone); Press("del " + ready[1]); Press("del ของฉัน 2"); Press("เสร็จ"); check("done", wayMode == 0 && lit() == "กันตายสุด" && !Texts(root).Any(t => t.EndsWith(ready[1]))); }
            { var keep = names(); var pick = now(); SaveState(); way = new WayPick(); waySets.Clear(); wayAt = null; wayOwn = false; wayLang = 1; LoadState(); ox = oy = -20000; ShowWay(); check("remembered in the file; a removed ready set stays away: " + names(), names() == keep && now() == pick && wayAt == "กันตายสุด" && wayLang == 0 && lit() == "กันตายสุด"); }
            Press("แก้ชื่อ / ลบ"); Press("คืนชุดแนะนำ"); check("the ready one is back, the changed one is left alone", names().EndsWith("|" + ready[1]) && wayBook.Make(waySets[0].Pick, 0) == mine); foreach (var s in waySets.ToList()) Press("del " + s.Name); check("all removed", waySets.Count == 0 && Texts(root).Contains("ยังไม่มีชุด")); Press("เสร็จ"); ShowWay(); check("none come back by themselves", waySets.Count == 0); Press("แก้ชื่อ / ลบ"); Press("คืนชุดแนะนำ"); Press("เสร็จ"); check("all ready ones back as they were", names() == string.Join("|", ready) && wayBook.Make(waySets[0].Pick, 0) == was);
            Press("set " + ready[0]); Press("lang-en"); check("English: " + now(), wayLang == 1 && now().Contains("Rarity: r") && rows().Count == 32); Pump(() => false, 100); Save(outBase + "-en.png"); Press("lang-th");
            for (int i = 0; i < 9; i++) waySets.Add(new WaySet { Name = "ชุดทดสอบชื่อยาวหน่อย " + i, Pick = Copy(way) }); ShowWay(); Pump(() => false, 100); Save(outBase + "-many.png"); log.AppendLine("12 sets: " + ActualWidth + " x " + ActualHeight); waySets.RemoveRange(ready.Count, 9);
            foreach (var m in wayBook.Mods) way.No[m.Id] = m.Num ? m.Lo + 3 : (int?)null; ShowWay(); Pump(() => false, 100); Save(outBase + "-long.png"); check("too long: " + now().Length, now().Length > WayBook.Max);
            { var sv = Scroller(root); sv.ScrollToVerticalOffset(120); UpdateLayout(); Pump(() => false, 50); double o0 = sv.VerticalOffset; ShowWay(); Pump(() => false, 50); check("the list stays where it was scrolled: " + o0 + " / " + Scroller(root).VerticalOffset, o0 > 0 && Math.Abs(Scroller(root).VerticalOffset - o0) < 1); }
            { way = new WayPick(); ShowWay(); double h0 = ActualHeight; for (int i = 0; now().Length < 235 && i < 32; i++) { var m = wayBook.Mods[i]; way.No[m.Id] = m.Num ? m.Lo + 3 : (int?)null; } wayShow(); UpdateLayout(); check("same height at " + now().Length + " letters", now().Length > 200 && ActualHeight == h0); Save(outBase + "-full.png"); }
            Refresh(); Pump(() => !px.Busy, 15000); check("fresh prices do no harm", calc); Expand(); check("the strip after it", open && !calc); Collapse(); check("the orb after it", !open); ShowWay(); double cw = ActualWidth, ch = ActualHeight; Press("ย่อเป็นไอคอน"); check("fold back", !open);
            foreach (var q in new[] { new Point(0, 992), new Point(1870, 990), new Point(900, 20) }) { bool upw = q.Y + Orb / 2 > 520; double x = Math.Max(0, Math.Min(q.X, 1920 - cw)), y = Math.Max(0, Math.Min(upw ? q.Y + Orb - ch : q.Y, 1080 - ch)); log.AppendLine("orb at " + q + " -> card at " + x + "," + y); }
            Hide(); return (log.ToString().Contains("FAIL") ? "FAIL\r\n" : "ok\r\n") + log;
        }
        static ScrollViewer Scroller(DependencyObject o) { var f = o as ScrollViewer; if (f != null && f.Content is StackPanel) return f; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var g = Scroller(VisualTreeHelper.GetChild(o, i)); if (g != null) return g; } return null; }
        static List<string> Texts(DependencyObject o)   // tests: every text of the card, top to bottom
        {
            var l = new List<string>(); if (o is TextBlock) l.Add(((TextBlock)o).Text); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) l.AddRange(Texts(VisualTreeHelper.GetChild(o, i))); return l;
        }
        static bool SameWay(WayPick a, WayPick b)   // the order of ticking does not matter
        {
            Func<Dictionary<string, int?>, string> m = d => string.Join(",", d.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + (x.Value ?? 0)));
            return a.Prop.Select(x => x ?? 0).SequenceEqual(b.Prop.Select(x => x ?? 0)) && a.Tier1 == b.Tier1 && a.Tier2 == b.Tier2 && a.Rev1 == b.Rev1 && a.Rev2 == b.Rev2 && a.Rare == b.Rare && a.Magic == b.Magic && a.Normal == b.Normal
                && a.Corrupted == b.Corrupted && a.Clean == b.Clean && a.Delirious == b.Delirious && a.Round == b.Round && (a.All == b.All || a.Want.Count == 0) && (a.UseText ? a.Text : "") == (b.UseText ? b.Text : "") && m(a.No) == m(b.No) && m(a.Want) == m(b.Want);
        }
        // through text and back: a kept set never shares its lists with the one being changed
        static Dictionary<string, object> Round(Dictionary<string, object> d) { var j = new JavaScriptSerializer(); return (Dictionary<string, object>)j.DeserializeObject(j.Serialize(d)); }
    }
}

namespace Poe2Triage
{
    // --test-waystone <test\waystones.json> <out.txt>: every choice against 40 real waystones, Thai and English, searched the way the game does
    static class WayTest
    {
        static bool Hit(string search, string[] lines)
        {
            foreach (Match m in Regex.Matches(search, "\"([^\"]*)\"|\\S+"))
            {
                var t = m.Groups[1].Success ? m.Groups[1].Value : m.Value; bool not = t.StartsWith("!"); if (not) t = t.Substring(1);
                if (lines.Any(l => Regex.IsMatch(l, t, RegexOptions.IgnoreCase)) == not) return false;
            }
            return true;
        }
        class Stone { public int Tier; public string Rarity; public bool Bad; public Dictionary<string, object> Props, Mods; public string[][] L; }
        static int P(Stone s, string k) { object v; return s.Props.TryGetValue(k, out v) ? Convert.ToInt32(v) : -1; }
        public static int Run(string dir, string file, string outFile)
        {
            var b = WayBook.Load(System.IO.Path.Combine(dir, "data", "waystone.json")); var log = new StringBuilder(); int n = 0, bad = 0, hits = 0, longest = 0;
            Func<object, string[]> str = o => ((object[])o).Select(x => (string)x).ToArray();
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var st = ((object[])js.DeserializeObject(File.ReadAllText(file, Encoding.UTF8))).Cast<Dictionary<string, object>>().Select(d => new Stone { Tier = Convert.ToInt32(d["tier"]), Rarity = (string)d["rarity"], Bad = (bool)d["corrupted"], Props = (Dictionary<string, object>)d["props"], Mods = (Dictionary<string, object>)d["mods"], L = new[] { str(d["th"]), str(d["en"]) } }).ToList();
            var pk = new[] { "3", "4", "103", "102", "66" };   // the game's property numbers, in the card's order
            Func<WayPick, Stone, bool> want = (p, s) =>
            {
                if (s.Tier < p.Tier1 || s.Tier > p.Tier2) return false; int rv = P(s, "98"); if ((p.Rev1 > 0 || p.Rev2 < 6) && (rv < p.Rev1 || rv > p.Rev2)) return false;
                for (int i = 0; i < 5; i++) if (p.Prop[i] > 0 && P(s, pk[i]) < (p.Round ? p.Prop[i] / 10 * 10 : p.Prop[i])) return false;
                if ((p.Rare || p.Magic || p.Normal) && !(s.Rarity == "Rare" ? p.Rare : s.Rarity == "Magic" ? p.Magic : p.Normal)) return false;
                if (p.Corrupted != p.Clean && s.Bad != p.Corrupted) return false; if (p.Delirious) return false;
                Func<KeyValuePair<string, int?>, bool> has = x => s.Mods.ContainsKey(x.Key) && Convert.ToInt32(s.Mods[x.Key]) >= (p.Round ? (x.Value ?? 0) / 10 * 10 : x.Value ?? 0);
                if (p.No.Any(has)) return false; return p.Want.Count == 0 || (p.All ? p.Want.All(has) : p.Want.Any(has));
            };
            Action<string, WayPick> one = (what, p) =>
            {
                for (int l = 0; l < 2; l++)
                {
                    var s = b.Make(p, l); longest = Math.Max(longest, s.Length);
                    foreach (var x in st) { n++; bool w = want(p, x), g = Hit(s, x.L[l]); if (g) hits++; if (w != g) { bad++; if (bad < 40) log.AppendLine("FAIL " + what + " " + (l == 0 ? "th " : "en ") + s + " -> " + g + " on " + string.Join(" / ", x.L[l])); } }
                }
            };
            // numbers first: every threshold against every number
            for (int x = 1; x <= 320; x++)
            {
                var dot = new Regex("\\+.*" + WayBook.AtLeast(x, 3, ".") + "%"); var raw = WayBook.AtLeast(x, 3, "\\d") + "[(%]";
                for (int v = 0; v <= 330; v++) { n += 3; if (dot.IsMatch("+" + v + "% (augmented)") != v >= x) { bad++; log.AppendLine("FAIL >= " + x + " on +" + v + " " + dot); }
                    foreach (var lx in new[] { "x " + v + "(" + v + "-" + (v + 9) + ")% y", "x " + v + "% y" }) if (Regex.IsMatch(lx, raw) != v >= x) { bad++; if (bad < 40) log.AppendLine("FAIL >= " + x + " on " + lx + " " + raw); } }
            }
            for (int a = 0; a <= 16; a++) for (int c = a; c <= 16; c++) for (int v = 0; v <= 16; v++) { n++; if (Regex.IsMatch("(ระดับ " + v + ")", "ดับ " + WayBook.Between(a, c) + "\\)") != (v >= a && v <= c)) { bad++; log.AppendLine("FAIL tier " + a + "-" + c + " on " + v); } }
            log.AppendLine("numbers done: " + bad + " wrong");
            for (int i = 0; i < 5; i++) foreach (int x in new[] { 1, 5, 7, 10, 15, 23, 29, 30, 42, 55, 90, 95, 100, 115 }) foreach (var r in new[] { false, true }) { var p = new WayPick { Round = r }; p.Prop[i] = x; if (r && x < 10) continue; one("prop " + i + " >= " + x, p); }
            for (int a = 1; a <= 16; a++) for (int c = a; c <= 16; c++) one("tier", new WayPick { Tier1 = a, Tier2 = c });
            for (int a = 0; a <= 6; a++) for (int c = a; c <= 6; c++) one("revives", new WayPick { Rev1 = a, Rev2 = c });
            for (int i = 0; i < 32; i++) one("state " + i, new WayPick { Rare = (i & 1) > 0, Magic = (i & 2) > 0, Normal = (i & 4) > 0, Corrupted = (i & 8) > 0, Clean = (i & 16) > 0 }); one("delirious", new WayPick { Delirious = true });
            foreach (var m in b.Mods)
            {
                var tries = new List<int?> { null }; if (m.Num) for (int x = 1; x <= m.Hi + 5; x += m.Hi > 100 ? 7 : 1) tries.Add(x);
                foreach (var x in tries) { var p = new WayPick(); p.No[m.Id] = x; one("no " + m.Text[1] + " " + x, p); p = new WayPick(); p.Want[m.Id] = x; one("want " + m.Text[1] + " " + x, p); }
                int real = st.Count(s => s.Mods.ContainsKey(m.Id)); if (real == 0) log.AppendLine("no real waystone with: " + m.Text[1]);
                // a line of its own for every mod, against every other mod's word
                for (int l = 0; l < 2; l++) foreach (var o in b.Mods) { n++; var line = o.Text[l].Split('•')[0].Trim().Replace("#", o.Lo + "(" + o.Lo + "-" + o.Hi + ")"); var p = new WayPick(); p.Want[m.Id] = null; if (Hit(b.Make(p, l), new[] { line }) != (o == m)) { bad++; log.AppendLine("FAIL word " + b.Make(p, l) + " on " + line); }
                    if (m.Num) { p.Want[m.Id] = m.Lo; if (Hit(b.Make(p, l), new[] { line }) != (o == m)) { bad++; log.AppendLine("FAIL number " + b.Make(p, l) + " on " + line); } p.Want[m.Id] = m.Lo + 1; if (Hit(b.Make(p, l), new[] { line })) { bad++; log.AppendLine("FAIL one more " + b.Make(p, l) + " on " + line); } } }
            }
            // the reward column: the mods of a real waystone add up to what it says
            var pays = new[] { "rar", "pack", "mrar", "eff" }; int sums = 0;
            foreach (var s in st) for (int i = 0; i < 5; i++) { n++; sums++; var on = b.Mods.Where(m => s.Mods.ContainsKey(m.Id)); int add = i < 4 ? on.Where(m => m.Cat == pays[i]).Sum(m => m.Pay) : on.Sum(m => m.Drop), real = Math.Max(0, P(s, pk[i])); if (add != real) { bad++; log.AppendLine("FAIL reward " + WayBook.PropKeys[i] + ": the table says " + add + ", the waystone " + real + " / " + string.Join(" / ", s.L[1])); } }
            log.AppendLine("rewards: " + sums + " sums on real waystones");
            // many at once
            var rnd = new Random(7);
            for (int i = 0; i < 1500; i++)
            {
                var p = new WayPick { Round = rnd.Next(4) == 0, All = rnd.Next(2) == 0 }; Func<int, bool> yes = k => rnd.Next(k) == 0; if (yes(3)) { p.Tier1 = rnd.Next(1, 16); p.Tier2 = rnd.Next(p.Tier1, 17); } if (yes(4)) p.Rev2 = rnd.Next(0, 6);
                for (int k = 0; k < 5; k++) if (yes(5)) p.Prop[k] = rnd.Next(10, 60); if (yes(3)) p.Rare = true; if (yes(5)) p.Magic = true; if (yes(5)) p.Clean = true;
                foreach (var m in b.Mods) { if (yes(9)) p.No[m.Id] = m.Num && yes(2) ? rnd.Next(Math.Max(m.Lo, 10), Math.Max(m.Hi, 10) + 1) : (int?)null; if (yes(16)) p.Want[m.Id] = null; }
                one("mix " + i, p); var again = b.Make(WayPick.Load((Dictionary<string, object>)js.DeserializeObject(js.Serialize(p.Save()))), 0); n++; if (again != b.Make(p, 0)) { bad++; log.AppendLine("FAIL saved and loaded: " + b.Make(p, 0) + " -> " + again); }
            }
            var allNo = new WayPick(); foreach (var m in b.Mods) allNo.No[m.Id] = null; log.AppendLine("all 32 unwanted: th " + b.Make(allNo, 0).Length + ", en " + b.Make(allNo, 1).Length + " letters");
            log.AppendLine(b.Make(allNo, 0)); foreach (var m in b.Mods) if (m.Num) allNo.No[m.Id] = (m.Lo + m.Hi) / 2; log.AppendLine("  with numbers: th " + b.Make(allNo, 0).Length); log.AppendLine(b.Make(allNo, 0));
            var t = new WayPick { Rare = true, Clean = true, Tier1 = 15, Tier2 = 15 }; t.Prop[3] = 30; t.No[b.Mods[0].Id] = 5; t.Want[b.Mods[3].Id] = 20; log.AppendLine(b.Make(t, 0)); log.AppendLine(b.Make(t, 1)); log.AppendLine(Uri.UnescapeDataString(b.TradeUrl(t, 0, "Conquerors of Wraeclast", 5, "chaos"))); log.AppendLine(b.TradeUrl(t, 0, "Conquerors of Wraeclast", 5, "chaos"));
            log.Insert(0, (bad == 0 ? "ok" : "FAIL " + bad) + ": " + n + " checks, " + hits + " found, " + st.Count + " waystones, longest line " + longest + "\r\n"); File.WriteAllText(outFile, log.ToString(), new UTF8Encoding(true)); return bad == 0 ? 0 : 1;
        }
    }
}
