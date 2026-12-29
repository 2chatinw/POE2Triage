// The MOD score settings (owner 17 Dec, the 1+2 mix of the 6 options): item types down the left, each MOD with 0-3 buttons,
// "ต้องมี" (must have) and "คราฟ" (worth crafting); on top TH/EN, a search box (Thai and English), the sort button.
// The defaults stay in data\slots.json; changes go to slots-custom.json next to the program (whole item types),
// "คืนค่าตั้งต้น" takes them out again. The engine is reloaded after every change.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Poe2Triage
{
    class SlotRule { public Dictionary<string, int> W = new Dictionary<string, int>(); public List<string> Req = new List<string>(); public Dictionary<string, int> Craft = new Dictionary<string, int>(); }

    static class Rules
    {
        public static string CustomFile(string root) { return Path.Combine(root, "slots-custom.json"); }
        // the owner's own scores, whole item types: id -> rule ("$ui" = the page's own language/sort)
        // "$cut" = the score lines for VALUABLE and CHECK (18 Dec; default 7 and 4)
        public const double CutV = 7, CutC = 4;
        public static Dictionary<string, SlotRule> LoadCustom(string root, out Dictionary<string, object> ui) { double[] cut; return LoadCustom(root, out ui, out cut); }
        public static Dictionary<string, SlotRule> LoadCustom(string root, out Dictionary<string, object> ui, out double[] cut)
        {
            var o = new Dictionary<string, SlotRule>(); ui = new Dictionary<string, object>(); cut = new[] { CutV, CutC };
            try
            {
                var f = CustomFile(root); if (!File.Exists(f)) return o;
                foreach (var kv in (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(f, Encoding.UTF8)))
                {
                    if (kv.Key == "$ui") { ui = (Dictionary<string, object>)kv.Value; continue; }
                    if (kv.Key == "$cut") { var c = (Dictionary<string, object>)kv.Value; object v; if (c.TryGetValue("v", out v)) cut[0] = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); if (c.TryGetValue("c", out v)) cut[1] = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); continue; }
                    if (kv.Key.StartsWith("$")) continue;
                    o[kv.Key] = Parse((Dictionary<string, object>)kv.Value);
                }
            }
            catch (Exception ex) { Log.Write("slots-custom: " + ex.Message); }
            return o;
        }
        public static SlotRule Parse(Dictionary<string, object> d)
        {
            var s = new SlotRule(); object v;
            if (d.TryGetValue("w", out v)) foreach (var w in (Dictionary<string, object>)v) s.W[w.Key] = Convert.ToInt32(w.Value);
            if (d.TryGetValue("req", out v)) foreach (var r in (object[])v) s.Req.Add(Convert.ToString(r));
            if (d.TryGetValue("craft", out v)) foreach (var w in (Dictionary<string, object>)v) s.Craft[w.Key] = Convert.ToInt32(w.Value);
            return s;
        }
        public static void SaveCustom(string root, Dictionary<string, SlotRule> custom, Dictionary<string, object> ui, double[] cut)
        {
            var f = CustomFile(root);
            bool cutOwn = cut[0] != CutV || cut[1] != CutC;
            if (custom.Count == 0 && ui.Count == 0 && !cutOwn) { if (File.Exists(f)) File.Delete(f); return; }
            var o = new Dictionary<string, object>();
            if (ui.Count > 0) o["$ui"] = ui;
            if (cutOwn) o["$cut"] = new Dictionary<string, object> { { "v", cut[0] }, { "c", cut[1] } };
            foreach (var kv in custom)
                o[kv.Key] = new Dictionary<string, object> { { "w", kv.Value.W.Where(x => x.Value > 0).ToDictionary(x => x.Key, x => (object)x.Value) }, { "req", kv.Value.Req.ToArray() }, { "craft", kv.Value.Craft.ToDictionary(x => x.Key, x => (object)x.Value) } };
            File.WriteAllText(f, new JavaScriptSerializer().Serialize(o), new UTF8Encoding(false));
        }
    }

    class ModSettings : Window
    {
        // the MOD groups in Thai (English comes from data\categories.json)
        static readonly Dictionary<string, string> ThMod = new Dictionary<string, string> {
            { "ms", "ความเร็ววิ่ง" }, { "life", "เลือดสูงสุด (+)" }, { "pctpool", "% เลือด / โล่ / มานาสูงสุด" }, { "es", "โล่พลังงาน (+)" },
            { "defp", "% เกราะ / หลบหลีก / โล่" }, { "deff", "เกราะ / หลบหลีก (+)" }, { "res", "ค่าต้านไฟ / น้ำแข็ง / สายฟ้า" }, { "resall", "ค่าต้านธาตุทั้งหมด" },
            { "chaos", "ค่าต้านเคออส" }, { "attr", "Str / Dex / Int" }, { "attrall", "ค่าสถานะทั้งหมด" }, { "spirit", "Spirit" }, { "mana", "มานาสูงสุด (+)" },
            { "manareg", "ฟื้นมานา" }, { "lifereg", "ฟื้นเลือด" }, { "rarity", "Rarity ไอเทม" }, { "as", "ความเร็วโจมตี" }, { "cs", "ความเร็วร่าย" },
            { "physp", "% ดาเมจกายภาพ" }, { "physf", "เพิ่มดาเมจกายภาพ" }, { "elef", "เพิ่มดาเมจธาตุ / เคออส" }, { "atkf", "เพิ่มดาเมจการโจมตี" },
            { "lvlall", "+ เลเวลทุกสกิล" }, { "lvlatk", "+ เลเวลสกิลประชิด / ยิง" }, { "lvlspell", "+ เลเวลสกิลเวท" }, { "lvlmin", "+ เลเวลสกิลลูกน้อง" },
            { "spell", "ดาเมจเวท" }, { "eled", "% ดาเมจธาตุ" }, { "eleatk", "ดาเมจธาตุของการโจมตี" }, { "crit", "โอกาสคริติคอล" }, { "critd", "ดาเมจคริติคอล" },
            { "extra", "ดาเมจเพิ่มเป็นธาตุอื่น" }, { "leech", "ดูดเลือด / มานา" }, { "acc", "ความแม่นยำ" }, { "minion", "ค่าลูกน้อง" }, { "block", "บล็อก" },
            { "proj", "กระสุน (ความเร็ว / ดาเมจ)" }, { "flask", "ขวดยา / Charm" }, { "onhit", "เลือด / มานา เมื่อตีหรือฆ่า" }, { "ally", "พันธมิตรในรัศมี" }, { "presence", "รัศมี Presence" },
            { "armele", "เกราะกันดาเมจธาตุด้วย" }, { "defl", "ปัดป้อง (Deflection)" }, { "lvltrap", "+ เลเวลสกิลกับดัก" }, { "arrow", "ยิงลูกธนูเพิ่ม" }, { "esrate", "ความเร็วรีชาร์จโล่" } };
        static readonly string[] SortNames = { "เรียงตามชื่อ", "คะแนน มาก → น้อย", "คะแนน น้อย → มาก" };

        class Mod { public string Id, Th, En; }
        class SlotDef { public string Id, Th, En; public SlotRule Def; }

        readonly string root; readonly Action changed;
        readonly List<Mod> mods = new List<Mod>(); readonly List<SlotDef> slotDefs = new List<SlotDef>();
        Dictionary<string, SlotRule> custom; Dictionary<string, object> ui; double[] cut; TextBlock cutVT, cutCT; FrameworkElement cutPanel;
        string cur = "boots", lang = "th", query = ""; int sort = 1;
        StackPanel side, rows; TextBox search; TextBlock ph, sortText; Border langKnob, confirm; TextBlock thText, enText; TranslateTransform langT; Popup sortPop; TextBlock resetWhich;
        readonly DispatcherTimer saveT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };

        static SolidColorBrush B(string h) { return Look.B(h); }
        static TextBlock T(string s, double size, string color, FontWeight? w = null)
        {
            var t = new TextBlock { Text = s, FontSize = size, Foreground = B(color), FontFamily = Look.Ui, VerticalAlignment = VerticalAlignment.Center };
            if (w.HasValue) t.FontWeight = w.Value; return t;
        }

        public ModSettings(string root, Action changed)
        {
            this.root = root; this.changed = changed; new TipHost(this);   // our tooltips: WPF's fell behind (23 Dec)
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
            ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true;
            Title = "ตั้งค่าคะแนน MOD";
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            var data = Path.Combine(root, "data"); var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            foreach (object[] c in (object[])js.DeserializeObject(File.ReadAllText(Path.Combine(data, "categories.json"), Encoding.UTF8)))
            {
                string id = (string)c[0], th; mods.Add(new Mod { Id = id, En = (string)c[1], Th = ThMod.TryGetValue(id, out th) ? th : (string)c[1] });
            }
            foreach (var kv in (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(Path.Combine(data, "slots.json"), Encoding.UTF8)))
            {
                var d = (Dictionary<string, object>)kv.Value;
                slotDefs.Add(new SlotDef { Id = kv.Key, Th = Convert.ToString(d["n"]), En = Convert.ToString(d["ne"]), Def = Rules.Parse(d) });
            }
            custom = Rules.LoadCustom(root, out ui, out cut);
            object v;
            if (ui.TryGetValue("lang", out v) && Convert.ToString(v) == "en") lang = "en";
            if (ui.TryGetValue("sort", out v)) sort = Math.Max(0, Math.Min(2, Convert.ToInt32(v)));
            saveT.Tick += delegate { saveT.Stop(); Save(); };
            Content = Build();
            Fill();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { if (sortPop.IsOpen) sortPop.IsOpen = false; else Close(); e.Handled = true; } };
            Closed += delegate { if (saveT.IsEnabled) { saveT.Stop(); Save(); } };
        }

        SlotRule Rule(string id) { SlotRule r; return custom.TryGetValue(id, out r) ? r : slotDefs.First(s => s.Id == id).Def; }
        // a change makes the type the owner's own (a copy of the default first)
        SlotRule Own(string id)
        {
            SlotRule r; if (custom.TryGetValue(id, out r)) return r;
            var d = slotDefs.First(s => s.Id == id).Def;
            r = new SlotRule { W = new Dictionary<string, int>(d.W), Req = new List<string>(d.Req), Craft = new Dictionary<string, int>(d.Craft) };
            custom[id] = r; return r;
        }
        bool Same(SlotRule a, SlotRule b)
        {
            Func<Dictionary<string, int>, string> k = d => string.Join(",", d.Where(x => x.Value > 0).OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value));
            return k(a.W) == k(b.W) && k(a.Craft) == k(b.Craft) && string.Join(",", a.Req.OrderBy(x => x)) == string.Join(",", b.Req.OrderBy(x => x));
        }
        void Changed(string id)
        {
            SlotRule r; if (custom.TryGetValue(id, out r) && Same(r, slotDefs.First(s => s.Id == id).Def)) custom.Remove(id);   // back to the default by hand
            saveT.Stop(); saveT.Start(); Fill();
        }
        void Save()
        {
            try { Rules.SaveCustom(root, custom, ui, cut); } catch (Exception ex) { Log.Write("slots-custom save: " + ex.Message); }
            if (changed != null) changed();
        }

        // ---------- the page ----------
        FrameworkElement Build()
        {
            var card = new Border { Background = B("#F2161A22"), BorderBrush = B("#FF2A303C"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(12) };
            card.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = 0.6 };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(560) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(470) }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // top-left: TH / EN

            // top-right: search (fills) + sort (last)
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = true }; Grid.SetColumn(top, 1);
            var sortB = new Border { Background = B("#FF1C2029"), BorderBrush = B("#FF3A3F4A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Height = 32, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = "จัดเรียง" };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,1 H12 M0,5.5 H8.5 M0,10 H5"), Stroke = B("#FFD6CFC2"), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            sortText = T("", 13, "#FFE2E6EE"); sp.Children.Add(sortText);
            sp.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L4,4 L8,0"), Stroke = B("#FF8A8F9A"), StrokeThickness = 1.4, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 2, 0, 0) });
            sortB.Child = sp; DockPanel.SetDock(sortB, Dock.Right);
            var lang2 = LangSwitch(); DockPanel.SetDock(lang2, Dock.Right); top.Children.Add(lang2);
            sortB.MouseEnter += (s, e) => sortB.Background = B("#FF262C38"); sortB.MouseLeave += (s, e) => sortB.Background = B("#FF1C2029");
            sortPop = new Popup { PlacementTarget = sortB, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 4 };
            var menu = new Border { Background = B("#FF1C2029"), BorderBrush = B("#FF3A3F4A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(4) };
            var ms = new StackPanel();
            for (int i = 0; i < 3; i++)
            {
                int k = i; var it = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 14, 6), Cursor = Cursors.Hand, Background = B("#01000000") };
                it.Child = T(SortNames[i], 13, "#FFE2E6EE"); it.Tag = k;
                it.MouseEnter += (s, e) => it.Background = B("#FF262C38"); it.MouseLeave += (s, e) => it.Background = k == sort ? B("#FF232733") : B("#01000000");
                it.MouseLeftButtonUp += (s, e) => { sort = k; ui["sort"] = k; sortPop.IsOpen = false; saveT.Stop(); saveT.Start(); Fill(); };
                ms.Children.Add(it);
            }
            menu.Child = ms; sortPop.Child = menu;
            sortB.MouseLeftButtonUp += (s, e) =>
            {
                foreach (Border it in ms.Children) { bool on = (int)it.Tag == sort; it.Background = on ? B("#FF232733") : B("#01000000"); ((TextBlock)it.Child).Foreground = B(on ? "#FFEFCF6A" : "#FFE2E6EE"); }
                sortPop.IsOpen = !sortPop.IsOpen;
            };
            top.Children.Add(sortB);
            var sb = new Border { Background = B("#FF1C2029"), BorderBrush = B("#FF3A3F4A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Height = 32, Padding = new Thickness(10, 0, 8, 0) };
            var sg = new Grid();
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var glass = new System.Windows.Shapes.Path { Data = Geometry.Parse("M5.5,0.8 A4.7,4.7 0 1 1 5.49,0.8 M9,9 L12.5,12.5"), Stroke = B("#FF8A8F9A"), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            sg.Children.Add(glass);
            search = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = B("#FFF3E9DC"), CaretBrush = B("#FFF3E9DC"), FontFamily = Look.Ui, FontSize = 13.5, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(0) };
            ph = T("ค้นหา..", 13.5, "#FF6F7480"); ph.IsHitTestVisible = false; ph.Margin = new Thickness(2, 0, 0, 0);
            Grid.SetColumn(search, 1); Grid.SetColumn(ph, 1); sg.Children.Add(ph); sg.Children.Add(search);
            search.TextChanged += delegate { query = search.Text.Trim(); ph.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Fill(); };
            sb.Child = sg; sb.MouseLeftButtonDown += (s, e) => { search.Focus(); };
            top.Children.Add(sb);
            g.Children.Add(top);

            // left: the item types
            side = new StackPanel { Margin = new Thickness(0, 0, 8, 0) }; Grid.SetRowSpan(side, 2);
            g.Children.Add(side);
            // right: the MODs
            rows = new StackPanel();
            var sv = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 4, 0) }; Grid.SetRow(sv, 1); Grid.SetColumn(sv, 1);
            g.Children.Add(sv);

            // bottom: note + reset + close
            var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) }; Grid.SetRow(foot, 2); Grid.SetColumnSpan(foot, 2);
            var close = Btn("ปิด", "#FF262A33", "#FFE2E6EE", "#FF4A4F5A", Close); DockPanel.SetDock(close, Dock.Right); close.Margin = new Thickness(8, 0, 0, 0);
            var reset = Btn("↺ คืนค่าตั้งต้น", "#FF262A33", "#FFEFCF6A", "#FF6A5A3A", () => { confirm.Visibility = confirm.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; });
            DockPanel.SetDock(reset, Dock.Right);
            foot.Children.Add(close); foot.Children.Add(reset);
            // the question: this type or every type
            confirm = new Border { Background = B("#FF201A12"), BorderBrush = B("#FF6A5A3A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5, 6, 5), Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };
            var cs = new StackPanel { Orientation = Orientation.Horizontal };
            cs.Children.Add(T("คืนค่า:", 13, "#FFE2E6EE"));
            var one = Btn("", "#FF3A3016", "#FFEFCF6A", "#FF6A5A3A", () => { custom.Remove(cur); confirm.Visibility = Visibility.Collapsed; saveT.Stop(); saveT.Start(); Fill(); });
            resetWhich = (TextBlock)one.Child; one.Margin = new Thickness(8, 0, 0, 0); cs.Children.Add(one);
            var all = Btn("ทุกประเภท + เกณฑ์ผล", "#FF3A3016", "#FFEFCF6A", "#FF6A5A3A", () => { custom.Clear(); cut[0] = Rules.CutV; cut[1] = Rules.CutC; confirm.Visibility = Visibility.Collapsed; saveT.Stop(); saveT.Start(); Fill(); });
            all.Margin = new Thickness(6, 0, 0, 0); cs.Children.Add(all);
            var no = Btn("ยกเลิก", "#FF262A33", "#FFC9CDD6", "#FF3A3F4A", () => confirm.Visibility = Visibility.Collapsed); no.Margin = new Thickness(6, 0, 0, 0); cs.Children.Add(no);
            confirm.Child = cs; DockPanel.SetDock(confirm, Dock.Right); foot.Children.Add(confirm);
            // the score lines for the results (18 Dec): VALUABLE >= [- 7 +]  CHECK >= [- 4 +], hidden while the reset question shows
            var cp = new StackPanel { Orientation = Orientation.Horizontal, ToolTip = "คะแนนรวมของไอเทม = น้ำหนัก × Tier ของทุก MOD · ถึงเกณฑ์ไหนขึ้นผลนั้น · แก้แล้วบันทึกเองทันที" };
            cutVT = Stepper(cp, Verdict.Valuable, 0); var gap = new Border { Width = 14 }; cp.Children.Add(gap); cutCT = Stepper(cp, Verdict.Check, 1);
            cutPanel = cp; foot.Children.Add(cp);
            confirm.IsVisibleChanged += delegate { cutPanel.Visibility = confirm.IsVisible ? Visibility.Collapsed : Visibility.Visible; };
            g.Children.Add(foot);

            card.Child = g;
            // drag from the card's empty space
            card.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == card || e.OriginalSource == g || e.OriginalSource == side || e.OriginalSource == foot) { try { DragMove(); } catch { } } };
            return card;
        }
        // TH | EN switch: click anywhere swaps, the gold half slides to the language in use
        FrameworkElement LangSwitch()
        {
            var b = new Border { Background = B("#FF1C2029"), BorderBrush = B("#FF3A3F4A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Height = 32, Width = 84, Padding = new Thickness(2), Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand,
                ToolTip = "สลับภาษา TH / EN (ชื่อ MOD และประเภทไอเทมในหน้านี้)" };
            var gr = new Grid();
            gr.ColumnDefinitions.Add(new ColumnDefinition()); gr.ColumnDefinitions.Add(new ColumnDefinition());
            langT = new TranslateTransform();
            langKnob = new Border { Background = B("#FFE8963A"), CornerRadius = new CornerRadius(6), RenderTransform = langT }; gr.Children.Add(langKnob);
            thText = T("TH", 13, "#FF1E1702", FontWeights.SemiBold); thText.HorizontalAlignment = HorizontalAlignment.Center; gr.Children.Add(thText);
            enText = T("EN", 13, "#FFA9AEB8", FontWeights.SemiBold); enText.HorizontalAlignment = HorizontalAlignment.Center; Grid.SetColumn(enText, 1); gr.Children.Add(enText);
            b.Child = gr;
            b.MouseLeftButtonUp += (o, e) => { lang = lang == "th" ? "en" : "th"; ui["lang"] = lang; saveT.Stop(); saveT.Start(); Fill(true); };
            return b;
        }
        static Border Btn(string s, string bg, string fg, string line, Action a)
        {
            var b = new Border { Background = B(bg), BorderBrush = B(line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 4, 12, 5), Cursor = Cursors.Hand };
            b.Child = T(s, 13, fg, FontWeights.SemiBold);
            var hb = B(bg); b.MouseEnter += (o, e) => b.Opacity = 0.85; b.MouseLeave += (o, e) => b.Opacity = 1;
            b.MouseLeftButtonDown += (o, e) => e.Handled = true;
            b.MouseLeftButtonUp += (o, e) => { e.Handled = true; a(); };
            return b;
        }
        TextBlock Stepper(StackPanel p, Verdict v, int i)
        {
            var name = new Border { Background = new SolidColorBrush(Look.Bg(v)), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 2), VerticalAlignment = VerticalAlignment.Center };
            name.Child = T(Look.Name(v), 11.5, "#FF" + Look.Fg(v).ToString().Substring(3), FontWeights.Bold); p.Children.Add(name);
            var ge = T("≥", 13, "#FFA9AEB8"); ge.Margin = new Thickness(6, 0, 4, 0); p.Children.Add(ge);
            var val = T("", 13.5, "#FFF3E9DC", FontWeights.SemiBold); val.Width = 30; val.TextAlignment = TextAlignment.Center;
            Func<string, int, Border> pm = (s, d) =>
            {
                var b = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Background = B("#FF262A33"), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
                var t = T(s, 13, "#FFD6DBE4", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, -2, 0, 0); b.Child = t;
                b.MouseEnter += (o, e) => b.Background = B("#FF343946"); b.MouseLeave += (o, e) => b.Background = B("#FF262A33");
                b.MouseLeftButtonUp += (o, e) =>
                {
                    double n = Math.Round(cut[i] + d * 0.5, 1);
                    if (i == 0) n = Math.Max(cut[1] + 0.5, Math.Min(20, n)); else n = Math.Max(0.5, Math.Min(cut[0] - 0.5, n));   // CHECK stays under VALUABLE
                    cut[i] = n; saveT.Stop(); saveT.Start(); Fill();
                };
                return b;
            };
            p.Children.Add(pm("−", -1)); p.Children.Add(val); p.Children.Add(pm("+", 1));
            return val;
        }
        static string Short(string s) { int i = s.IndexOf(" ("); return i > 0 ? s.Substring(0, i) : s; }
        string ModName(Mod m) { return lang == "en" ? m.En : m.Th; }

        // ---------- fill the lists from the current state ----------
        void Fill(bool slide = false)
        {
            bool th = lang == "th";
            thText.Foreground = B(th ? "#FF1E1702" : "#FFA9AEB8"); enText.Foreground = B(!th ? "#FF1E1702" : "#FFA9AEB8");
            double x = th ? 0 : 39;   // half of the 78 px inside the switch
            if (slide) langT.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(160)) { EasingFunction = new QuadraticEase() });
            else { langT.BeginAnimation(TranslateTransform.XProperty, null); langT.X = x; }
            sortText.Text = SortNames[sort];
            cutVT.Text = cut[0].ToString("0.#", CultureInfo.InvariantCulture); cutCT.Text = cut[1].ToString("0.#", CultureInfo.InvariantCulture);
            var sd = slotDefs.First(s => s.Id == cur);
            resetWhich.Text = "เฉพาะ" + Short(th ? sd.Th : sd.En);

            side.Children.Clear();
            foreach (var s in slotDefs)
            {
                var sl = s; bool on = s.Id == cur, own = custom.ContainsKey(s.Id);
                var b = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 5, 8, 6), Margin = new Thickness(0, 0, 0, 1), Cursor = Cursors.Hand, Background = B(on ? "#FF262C38" : "#01000000"), ToolTip = (th ? s.Th : s.En) + (own ? "\nตั้งค่าเองแล้ว (ไม่ใช่ค่าตั้งต้น)" : "") };
                var dp = new DockPanel();
                if (own) { var dot = new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = B("#FFEFCF6A"), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(dot, Dock.Right); dp.Children.Add(dot); }
                dp.Children.Add(T(Short(th ? s.Th : s.En), 14, on ? "#FFF3E9DC" : "#FFA9AEB8", on ? FontWeights.SemiBold : FontWeights.Normal));
                b.Child = dp;
                if (!on) { b.MouseEnter += (o, e) => b.Background = B("#FF1C2029"); b.MouseLeave += (o, e) => b.Background = B("#01000000"); }
                b.MouseLeftButtonUp += (o, e) => { cur = sl.Id; confirm.Visibility = Visibility.Collapsed; Fill(); };
                side.Children.Add(b);
            }

            rows.Children.Clear();
            var r = Rule(cur);
            Func<Mod, int> wOf = m => { int v; return r.W.TryGetValue(m.Id, out v) ? v : 0; };
            var q = query.ToLowerInvariant();
            var list = mods.Where(m => q.Length == 0 || m.Th.ToLowerInvariant().Contains(q) || m.En.ToLowerInvariant().Contains(q) || m.Id.Contains(q)).ToList();
            var cmp = StringComparer.Create(new CultureInfo(th ? "th-TH" : "en-US"), true);
            if (sort == 0) list = list.OrderBy(m => ModName(m), cmp).ToList();
            else if (sort == 1) list = list.OrderByDescending(wOf).ThenBy(m => ModName(m), cmp).ToList();
            else list = list.OrderBy(wOf).ThenBy(m => ModName(m), cmp).ToList();
            if (list.Count == 0) { var t = T("ไม่เจอ MOD ที่ชื่อมี \"" + query + "\"", 13.5, "#FF8A8F9A"); t.Margin = new Thickness(10, 12, 0, 0); rows.Children.Add(t); }
            foreach (var m in list) rows.Children.Add(Row(m, wOf(m), r));
        }

        FrameworkElement Row(Mod m, int w, SlotRule r)
        {
            var b = new Border { Background = B("#FF1C2029"), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 5, 8, 5), Margin = new Thickness(0, 0, 0, 3), ToolTip = lang == "en" ? m.Th : m.En };
            var dp = new DockPanel();
            bool req = r.Req.Contains(m.Id), craft = r.Craft.ContainsKey(m.Id);
            var craftT = Toggle("คราฟ", craft, "#FF14302A", "#FF7BD8B8", "#FF2E8A6E", "เก็บไว้คราฟ: มี MOD นี้ Tier " + (craft ? r.Craft[m.Id] : 1) + " ขึ้นไป ถึงคะแนนรวมต่ำก็ขึ้น CRAFT", () =>
            {
                var o = Own(cur); if (o.Craft.ContainsKey(m.Id)) o.Craft.Remove(m.Id); else o.Craft[m.Id] = 1; Changed(cur);
            });
            DockPanel.SetDock(craftT, Dock.Right); dp.Children.Add(craftT);
            var reqT = Toggle("ต้องมี", req, "#FF3A2A14", "#FFFFC27A", "#FFE8963A", "ต้องมี: ไอเทมประเภทนี้ไม่มี MOD นี้ (หรือมีแต่ Tier ต่ำ) ผลจะลดลง 1 ขั้น", () =>
            {
                var o = Own(cur); if (o.Req.Contains(m.Id)) o.Req.Remove(m.Id); else o.Req.Add(m.Id); Changed(cur);
            });
            reqT.Margin = new Thickness(8, 0, 6, 0); DockPanel.SetDock(reqT, Dock.Right); dp.Children.Add(reqT);
            var seg = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(seg, Dock.Right);
            for (int v = 0; v <= 3; v++)
            {
                int k = v; bool on = v == w;
                var c = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(6), Margin = new Thickness(3, 0, 0, 0), Cursor = Cursors.Hand, Background = B(on ? "#FFEFCF6A" : "#FF262A33"),
                    ToolTip = v == 0 ? "ไม่นับ" : v == 1 ? "มีก็ดี" : v == 2 ? "สำคัญ" : "สำคัญมาก" };
                var t = T(v.ToString(), 13, on ? "#FF1E1702" : "#FF8A8F9A", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; c.Child = t;
                if (!on) { c.MouseEnter += (o, e) => c.Background = B("#FF343946"); c.MouseLeave += (o, e) => c.Background = B("#FF262A33"); }
                c.MouseLeftButtonUp += (o, e) => { var own = Own(cur); if (k == 0) own.W.Remove(m.Id); else own.W[m.Id] = k; Changed(cur); };
                seg.Children.Add(c);
            }
            dp.Children.Add(seg);
            var name = T(ModName(m), 14, w > 0 ? "#FFF3E9DC" : "#FF9AA0AA"); name.TextTrimming = TextTrimming.CharacterEllipsis;
            dp.Children.Add(name);
            b.Child = dp;
            return b;
        }
        static Border Toggle(string s, bool on, string bg, string fg, string line, string tip, Action a)
        {
            var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2, 7, 3), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, ToolTip = tip,
                Background = B(on ? bg : "#00000000"), BorderBrush = B(on ? line : "#FF2E333E") };
            b.Child = T(s, 12, on ? fg : "#FF5A5F6A");
            b.MouseLeftButtonUp += (o, e) => a();
            return b;
        }

        // test picture: the page with a search typed in, then sorted by name in English
        public void Snap(string outBase)
        {
            Left = -20000; Top = -20000; ShowActivated = false; Show();
            Pump(400); SaveP(outBase + "-settings.png");
            search.Text = "ค่าต้าน"; Pump(200); SaveP(outBase + "-settings-search.png");
            search.Text = "res"; lang = "en"; sort = 0; Fill(); Pump(200); SaveP(outBase + "-settings-en.png");
            search.Text = ""; lang = "th"; sort = 1; Fill(); confirm.Visibility = Visibility.Visible; Pump(200); SaveP(outBase + "-settings-reset.png");
            saveT.Stop(); Hide();
        }
        void Pump(int ms)
        {
            var end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end) { var f = new DispatcherFrame(); Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => f.Continue = false)); Dispatcher.PushFrame(f); System.Threading.Thread.Sleep(10); }
        }
        void SaveP(string f)
        {
            var c = (FrameworkElement)Content; c.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32); rtb.Render(c);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (var s = File.Create(f)) enc.Save(s);
        }
    }
}
