// The floating orb (Price.cs has the strip): the thin red glowing line round it (green fire first; owner: "ยังใหญ่ไป ขอบางๆ สีแดงเรืองแสง"), its menu and the Elemental Calculator, the Timer.
// 24 Dec, picked by the owner from https://claude.ai/artifact/Td5ok7SF9fjje52HQjR6z2: a thin line in layers, "not over the top" ·
// menu = plain rows, small icon + English name · calculator = rows with a bar, no total line, then "ขอแบบ Minimal เล็กๆ": icon, number, what is missing, a hair-thin bar.
// One click = the menu, two = the currency strip, drag = move, right click = the menu too.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Poe2Triage
{
    partial class Floater
    {
        const double RingPad = 9;   // room round the orb for the fire
        Border orbBox; FireRing ring; PopWin orbPop; Grid menuHost; DispatcherTimer clickT, leaveT; DateTime lastClick; int away; bool asking, calc;

        void ShowOrb()
        {
            KillPops(); StopRing(); open = false; calc = false; root.Children.Clear();
            var g = new Grid { Width = Orb + 2 * RingPad, Height = Orb + 2 * RingPad };
            ring = new FireRing(Orb / 2, Orb + 2 * RingPad); g.Children.Add(ring);
            orbBox = new Border { Width = Orb, Height = Orb, CornerRadius = new CornerRadius(Orb / 2), Background = B("#FF101114"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand, ToolTip = "คลิก = เมนู · ดับเบิลคลิก = Currency · ลาก = ย้าย" };
            var im = new Image { Source = LogoImage(), Width = Orb * 0.93, Height = Orb * 0.93 };
            RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
            orbBox.Child = im; g.Children.Add(orbBox);
            orbBox.MouseEnter += delegate { OrbLook(); }; orbBox.MouseLeave += delegate { OrbLook(); };
            orbBox.MouseRightButtonUp += (s, e) => { e.Handled = true; if (MenuOpen) CloseMenu(); else OpenMenu(); };
            Draggable(orbBox, OrbClick);
            root.Children.Add(g); OrbLook();
            Left = ox + 3 - RingPad; Top = oy - RingPad;
        }
        void StopRing() { if (timeT != null) timeT.Stop(); if (ring != null) { ring.Stop(); ring = null; } if (clickT != null) clickT.Stop(); }
        static bool TestOff;   // --test-orb: every window stays off the screen
        bool MenuOpen { get { return orbPop != null && orbPop.IsVisible; } }
        void OrbLook()
        {
            if (orbBox == null || ring == null) return;
            bool on = orbBox.IsMouseOver || MenuOpen; orbBox.Opacity = on ? 1 : 0.55; ring.Opacity = on ? 1 : 0.8;
        }

        // the menu waits a moment for a second click; a slower second click (Windows' own double-click time) still opens the strip
        void OrbClick()
        {
            HideTip();
            if (clickT == null) { clickT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(230) }; clickT.Tick += delegate { clickT.Stop(); if (!open) OpenMenu(); }; }
            bool twice = (DateTime.Now - lastClick).TotalMilliseconds <= System.Windows.Forms.SystemInformation.DoubleClickTime;
            clickT.Stop();
            if (twice) { lastClick = DateTime.MinValue; Expand(); return; }
            lastClick = DateTime.Now;
            if (MenuOpen) CloseMenu(); else clickT.Start();
        }

        // ---------- the menu ----------
        void OpenMenu() { MenuPage(MenuRows(), false); }
        void MenuPage(UIElement body, bool ask)
        {
            if (open || orbBox == null) return;
            HideTip(); asking = ask; away = 0;
            if (orbPop == null) { menuHost = new Grid { Margin = new Thickness(-7, -3, -5, -5) }; orbPop = Pop(orbBox, menuHost); }
            menuHost.Children.Clear(); menuHost.Children.Add(body);
            orbPop.Right = ox + Orb / 2 < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth / 2;   // to the side with room
            orbPop.Open(); OrbLook();
            // gone a second after the mouse has left both (a question waits for its answer)
            if (leaveT == null)
            {
                leaveT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
                leaveT.Tick += delegate
                {
                    if (!MenuOpen) { leaveT.Stop(); return; }
                    if (asking || orbPop.IsMouseOver || orbBox.IsMouseOver) away = 0; else if (++away >= 6) CloseMenu();
                };
            }
            leaveT.Start();
        }
        void CloseMenu() { if (leaveT != null) leaveT.Stop(); if (orbPop != null) orbPop.Hide(); OrbLook(); }

        // one row: icon, text — the look of the capture choices (owner's picture 24 Dec)
        Border MenuRow(UIElement icon, string text, Action act)
        {
            var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 4, 14, 5), Cursor = Cursors.Hand, Background = B("#01000000") };
            var r = new StackPanel { Orientation = Orientation.Horizontal };
            r.Children.Add(new Grid { Width = 17, Height = 17, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center, Children = { icon } });
            r.Children.Add(T(text, 12.5, "#F3E9DC")); b.Child = r;
            b.MouseEnter += delegate { b.Background = B("#FF262C38"); }; b.MouseLeave += delegate { b.Background = B("#01000000"); };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            return b;
        }
        static UIElement Glyph(string c, double size)
        {
            var t = T(c, size, "#D6CFC2"); t.FontFamily = new FontFamily("Segoe MDL2 Assets"); t.HorizontalAlignment = HorizontalAlignment.Center; return t;
        }
        static readonly Dictionary<string, BitmapSource> menuPics = new Dictionary<string, BitmapSource>();
        static UIElement MenuPic(string name, double size)
        {
            BitmapSource b;
            if (!menuPics.TryGetValue(name, out b))
            {
                try { var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.UriSource = new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "menu", name + ".png")); i.EndInit(); i.Freeze(); b = i; }
                catch (Exception ex) { Log.Write("menu picture " + name + ": " + ex.Message); }
                menuPics[name] = b;
            }
            var im = new Image { Source = b, Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); return im;
        }
        // four corner brackets round a picture (owner's icon, 18 Dec)
        static UIElement CaptureIcon(double size)
        {
            var ink = B("#FFD6CFC2"); var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M4,9 V7 A3,3 0 0 1 7,4 H9 M15,4 H17 A3,3 0 0 1 20,7 V9 M20,15 V17 A3,3 0 0 1 17,20 H15 M9,20 H7 A3,3 0 0 1 4,17 V15"), Stroke = ink, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("F0 M9.8,8 H14.2 A1.8,1.8 0 0 1 16,9.8 V14.2 A1.8,1.8 0 0 1 14.2,16 H9.8 A1.8,1.8 0 0 1 8,14.2 V9.8 A1.8,1.8 0 0 1 9.8,8 Z M9.3,14.6 L11.3,12.3 L12.4,13.4 L13.8,11.6 L14.8,12.9 V14.6 Z"), Fill = ink });
            return new Viewbox { Width = size, Height = size, Child = c };
        }
        static UIElement WatchIcon(double size)
        {
            var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(Stroke("M4.5,13.5 A7.5,7.5 0 1 1 19.5,13.5 A7.5,7.5 0 1 1 4.5,13.5 M12,13.5 V9.5 M9.5,3 H14.5 M18,6.5 L19.5,8", B("#FFD6CFC2"), 1.9));
            return new Viewbox { Width = size, Height = size, Child = c };
        }
        static System.Windows.Shapes.Path Stroke(string d, Brush ink, double w)
        {
            return new System.Windows.Shapes.Path { Data = Geometry.Parse(d), Stroke = ink, StrokeThickness = w, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
        }
        static UIElement ExitIcon()
        {
            return new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = B("#FFB33A3A"), Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L5,5 M5,0 L0,5"), Stroke = Brushes.White, StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        }
        UIElement MenuRows()
        {
            var sp = new StackPanel();
            sp.Children.Add(MenuRow(MenuPic("divine", 17), "Currency", Expand));
            sp.Children.Add(MenuRow(CaptureIcon(17), "Capture", () => MenuPage(CaptureRows(), false)));
            sp.Children.Add(MenuRow(MenuPic("element", 16), "Elemental Calculator", ShowCalc));
            sp.Children.Add(MenuRow(WatchIcon(17), "Timer", ShowTimer));
            sp.Children.Add(MenuRow(Glyph("\uE713", 14), "Item Rating Setup", () => { CloseMenu(); if (OpenSettings != null) OpenSettings(); }));
            sp.Children.Add(MenuRow(ExitIcon(), "Exit", () => MenuPage(ExitAsk(), true)));
            return sp;
        }
        UIElement CaptureRows()
        {
            var sp = new StackPanel();
            sp.Children.Add(MenuRow(Glyph("\uE7A8", 13), "แคปหน้าจอ (ลากเลือก)", () => { CloseMenu(); Pics.Snip(this); }));
            sp.Children.Add(MenuRow(Glyph("\uE77F", 13), "วางภาพที่ก๊อปไว้", () =>
            {
                if (Pics.Paste(this)) { CloseMenu(); return; }
                var t = T("ไม่มีภาพในคลิปบอร์ด", 12.5, "#FFC27A"); t.Margin = new Thickness(8, 4, 8, 5); MenuPage(t, true);
                var k = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) }; k.Tick += delegate { k.Stop(); if (menuHost != null && menuHost.Children.Contains(t)) CloseMenu(); }; k.Start();
            }));
            return sp;
        }
        UIElement ExitAsk()
        {
            var cs = new StackPanel { Margin = new Thickness(7, 3, 5, 5) };
            cs.Children.Add(T("ปิดโปรแกรม POE2Triage?", 12.5, "#FFFFFF"));
            var bs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            bs.Children.Add(Btn("ปิดเลย", "#FFB33A3A", "#FFFFFF", () => quit()));
            var no = Btn("ไม่ปิด", "#FF262A33", "#DDDDDD", CloseMenu); no.Margin = new Thickness(6, 0, 0, 0); bs.Children.Add(no);
            cs.Children.Add(bs); return cs;
        }
        static Border Btn(string s, string bg, string fg, Action a)
        {
            var b = new Border { Background = B(bg), CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 3, 10, 4), Cursor = Cursors.Hand };
            b.Child = T(s, 12, fg, FontWeights.SemiBold);
            b.MouseLeftButtonUp += (o, e) => { e.Handled = true; a(); };
            return b;
        }

        // ---------- Elemental Calculator: the resistances now -> how much is missing to the goal ----------
        // the number to type is the game's one in brackets (before the cap); 75% is the usual cap
        static readonly string[] ResName = { "ไฟ", "น้ำแข็ง", "สายฟ้า", "เคออส" }, ResColor = { "#FFF58A4B", "#FF7CC0F7", "#FFF2D35C", "#FFCF8CE8" };
        static readonly string[] ResIcon = {
            "M12,2.5 C12.6,6.2 17.6,8.2 17.6,13.7 A5.7,5.7 0 0 1 12,21.5 A5.7,5.7 0 0 1 6.4,15.4 C6.4,12.7 7.9,11.4 8.6,9.2 C9.7,9.9 10.1,10.9 10.2,12.1 C11.9,9.6 12.5,6 12,2.5 Z",
            "M12,2.5 V21.5 M3.8,7.2 L20.2,16.8 M20.2,7.2 L3.8,16.8 M9.5,4.5 L12,7 L14.5,4.5 M9.5,19.5 L12,17 L14.5,19.5 M4,11 L7.4,9.5 L6.9,6 M20,13 L16.6,14.5 L17.1,18 M20,11 L16.6,9.5 L17.1,6 M4,13 L7.4,14.5 L6.9,18",
            "M14.5,2 L5.5,13.5 H10.5 L8.8,22 L18.5,9.5 H13.2 Z",
            "M12.3,12.2 C13.2,11.4 14.7,12.2 14.5,13.7 C14.2,15.7 11.5,16.4 9.8,14.9 C7.6,12.9 8.5,9.3 11.3,8.4 C15,7.2 18.3,10 18.1,13.7 C17.9,18 13.8,20.7 9.7,19.7 C5.1,18.6 3,13.7 4.8,9.5 C6.7,5 11.7,3.2 16,5" };
        int[] resNow = { 0, 0, 0, 0 }; int resGoal = 75;
        void LoadCalc(Dictionary<string, object> d)
        {
            object v;
            if (d.TryGetValue("res", out v) && v is object[] && ((object[])v).Length == 4) resNow = ((object[])v).Select(x => Math.Max(-300, Math.Min(300, Convert.ToInt32(x)))).ToArray();
            if (d.TryGetValue("resGoal", out v) && v != null) resGoal = Math.Max(0, Math.Min(90, Convert.ToInt32(v)));
        }
        public static string Missing(int now, int goal) { return now < goal ? "ขาด " + (goal - now) + "%" : now > goal ? "เกิน " + (now - goal) + "%" : "พอดี"; }

        // the small cards (calculator, timer) take the orb's place in this window; calc = one of them is showing, not the strip
        void StartCard()
        {
            KillPops(); HideTip(); StopRing(); open = true; calc = true; root.Children.Clear();
            var wa = SystemParameters.WorkArea; up = oy + Orb / 2 > wa.Top + wa.Height / 2;
        }
        static Border SmallCard()
        {
            return new Border { Background = B("#F716171B"), BorderBrush = B("#FF2C2E35"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 10), Margin = new Thickness(0, 0, 6, 6),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 4, Opacity = 0.7 } };
        }
        Border FoldBtn()
        {
            var min = SqBtn("ย่อเป็นไอคอน"); min.VerticalAlignment = VerticalAlignment.Center; min.Width = min.Height = 16; min.CornerRadius = new CornerRadius(4);
            min.Child = new System.Windows.Shapes.Rectangle { Width = 7, Height = 1.5, Fill = B("#FFE2E6EE"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            min.MouseLeftButtonUp += (s, e) => { e.Handled = true; GiveKeysIfTyping(); SaveSoon(); ShowOrb(); };
            DockPanel.SetDock(min, Dock.Right); return min;
        }

        void ShowCalc()
        {
            StartCard();
            const double W = 196;
            var card = SmallCard();
            var sp = new StackPanel { Width = W };
            var redo = new List<Action>();   // after the goal changes every row is worked out again

            var head = new DockPanel { Background = B("#01000000"), Cursor = Cursors.SizeAll, LastChildFill = false, Margin = new Thickness(0, 0, 0, 1) };
            head.Children.Add(T("Elemental Calculator", 11.5, "#F08A3C", FontWeights.SemiBold));
            head.Children.Add(FoldBtn());
            var pc = T("%", 10.5, "#8A8F99"); pc.Margin = new Thickness(0, 0, 7, 0); DockPanel.SetDock(pc, Dock.Right); head.Children.Add(pc);
            var goal = NumBox(() => resGoal, v => { resGoal = v; foreach (var a in redo) a(); }, 0, 90, 20, 11, "เป้าหมาย: ค่าที่อยากให้ถึง (ปกติ 75) · ลูกกลิ้งเมาส์ = ทีละ 1"); DockPanel.SetDock(goal, Dock.Right); head.Children.Add(goal);
            var gl = T("เป้า", 10.5, "#8A8F99"); gl.Margin = new Thickness(0, 0, 2, 0); DockPanel.SetDock(gl, Dock.Right); head.Children.Add(gl);
            Draggable(head, null); sp.Children.Add(head);

            for (int i = 0; i < 4; i++)
            {
                int n = i;
                var row = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 5, 0, 2), Background = B("#01000000"), ToolTip = ResName[n] };
                var cv = new Canvas { Width = 24, Height = 24 }; bool line = n == 1 || n == 3;
                cv.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(ResIcon[n]), Fill = line ? null : B(ResColor[n]), Stroke = line ? B(ResColor[n]) : null, StrokeThickness = n == 3 ? 2 : 1.7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
                row.Children.Add(new Viewbox { Width = 15, Height = 15, Child = cv, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                var miss = T("", 12, "#FFFFFF", FontWeights.SemiBold); DockPanel.SetDock(miss, Dock.Right); row.Children.Add(miss);
                var fill = new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = B(ResColor[n]), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
                Action show = () =>
                {
                    miss.Text = Missing(resNow[n], resGoal); miss.Foreground = B(resNow[n] < resGoal ? "#FFFF9C92" : "#FF6FE39A");
                    // the bar starts at -60% (the story's whole penalty) and is full at the goal
                    double to = W * Math.Max(0, Math.Min(1, (resNow[n] + 60) / (resGoal + 60.0)));
                    fill.BeginAnimation(WidthProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(180)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                };
                redo.Add(show);
                row.Children.Add(NumBox(() => resNow[n], v => { resNow[n] = v; show(); }, -300, 300, 38, 13, ResName[n] + ": ใส่เลขในวงเล็บของเกม · ลูกกลิ้งเมาส์ = ทีละ 1"));
                sp.Children.Add(row);
                var track = new Grid(); track.Children.Add(new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = B("#FF2E2527") }); track.Children.Add(fill); sp.Children.Add(track);
                show();
            }
            card.Child = sp; root.Children.Add(card); UpdateLayout();
            Left = ox; Top = up ? oy + Orb - ActualHeight : oy; Clamp();
        }
        void GiveKeysIfTyping() { if (Keyboard.FocusedElement is TextBox) GiveKeys(); }

        // a number: type it or turn the mouse wheel. Enter / Esc hands the keyboard back to the game, Tab goes to the next one
        Border NumBox(Func<int> get, Action<int> set, int lo, int hi, double w, double fs, string tip)
        {
            var tb = new TextBox { Width = w, FontSize = fs, FontWeight = FontWeights.SemiBold, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(0, 0, 0, 1),
                Background = B("#00000000"), Foreground = B("#FFFFFFFF"), CaretBrush = B("#FFF3E9DC"), BorderThickness = new Thickness(0), FontFamily = Look.Ui, Text = get().ToString(), MaxLength = 5 };
            bool mine = false;
            Action<int> put = v => { v = Math.Max(lo, Math.Min(hi, v)); mine = true; tb.Text = v.ToString(); tb.CaretIndex = tb.Text.Length; mine = false; if (v != get()) { set(v); SaveSoon(); } };
            tb.PreviewMouseLeftButtonDown += (o, e) => { if (tb.IsKeyboardFocusWithin) return; e.Handled = true; TakeKeys(); tb.Focus(); tb.SelectAll(); };
            tb.GotKeyboardFocus += delegate { tb.SelectAll(); };
            tb.TextChanged += delegate { int v; if (!mine && ReadNum(tb.Text, out v)) { v = Math.Max(lo, Math.Min(hi, v)); if (v != get()) { set(v); SaveSoon(); } } };
            tb.LostKeyboardFocus += delegate { put(get()); };   // "-" or an empty box goes back to the number
            tb.KeyDown += (o, e) => { if (e.Key == Key.Return || e.Key == Key.Escape) { e.Handled = true; put(get()); GiveKeys(); } };
            var f = new Border { CornerRadius = new CornerRadius(4), Background = B("#FF23262E"), Child = tb, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.IBeam, ToolTip = tip };
            f.MouseEnter += delegate { f.Background = B("#FF2E323C"); }; f.MouseLeave += delegate { f.Background = B("#FF23262E"); };
            f.PreviewMouseWheel += (o, e) => { e.Handled = true; put(get() + (e.Delta > 0 ? 1 : -1)); };
            return f;
        }
        // "-17", "−17%", "(-17%)", "+5"
        public static bool ReadNum(string s, out int v)
        {
            v = 0; var m = Regex.Match((s ?? "").Replace('−', '-').Replace('–', '-'), @"^\W*?([-+]?)(\d{1,3})\W*$"); if (!m.Success) return false;
            v = int.Parse(m.Groups[2].Value) * (m.Groups[1].Value == "-" ? -1 : 1); return true;
        }

        // ---------- Timer: a stopwatch and a countdown on one small card (24 Dec, design 4 of https://claude.ai/artifact/KuskvLMpz7CNnqvkjFMu5k) ----------
        // both run on their own, also while the card is folded away; time up = the number turns red, no sound. Nothing runs on after the program closes.
        class Count
        {
            readonly System.Diagnostics.Stopwatch w = new System.Diagnostics.Stopwatch(); public int Goal; public double Skip;   // Goal: seconds, 0 = counts up · Skip: --test-orb only
            double Gone { get { return w.Elapsed.TotalSeconds + Skip; } }
            public double Left { get { return Math.Max(0, Goal - Gone); } }
            public bool Over { get { return Goal > 0 && Left <= 0; } }
            public bool Running { get { return w.IsRunning && !Over; } }
            public string Text { get { return Clock(Goal > 0 ? (int)Math.Ceiling(Left) : (int)Gone); } }
            public void Flip() { if (Over) { Zero(); w.Start(); } else if (w.IsRunning) w.Stop(); else w.Start(); }
            public void Zero() { w.Reset(); Skip = 0; }
            public void From(int goal) { Goal = goal; Zero(); w.Start(); }
        }
        public static string Clock(int s) { return (s >= 3600 ? s / 3600 + ":" : "") + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00"); }
        readonly Count countUp = new Count(), countDown = new Count { Goal = 15 * 60 }; bool timeDown; DispatcherTimer timeT; Action timeShow;
        void LoadTimer(Dictionary<string, object> d)
        {
            object v;
            if (d.TryGetValue("timerDown", out v) && v is bool) timeDown = (bool)v;
            if (d.TryGetValue("timerMin", out v) && v != null && !countDown.Running) countDown.Goal = Math.Max(1, Math.Min(600, Convert.ToInt32(v))) * 60;
        }

        void ShowTimer()
        {
            StartCard();
            const double W = 174;
            var card = SmallCard(); var sp = new StackPanel { Width = W }; var c = timeDown ? countDown : countUp;
            var head = new DockPanel { Background = B("#01000000"), Cursor = Cursors.SizeAll, LastChildFill = false, Margin = new Thickness(0, 0, 0, 3) };
            head.Children.Add(TimerTab("จับเวลา", false)); head.Children.Add(TimerTab("นับถอยหลัง", true)); head.Children.Add(FoldBtn());
            Draggable(head, null); sp.Children.Add(head);

            var row = new DockPanel { LastChildFill = false, Background = B("#01000000") };
            var num = T("", 24, "#FFFFFF", FontWeights.SemiBold); num.Margin = new Thickness(0, -3, 0, -1); row.Children.Add(num);
            var icon = new System.Windows.Shapes.Path { Fill = B("#FFFFB3A8") }; var icv = new Canvas { Width = 24, Height = 24 }; icv.Children.Add(icon);
            var zcv = new Canvas { Width = 24, Height = 24 }; zcv.Children.Add(Stroke("M5,12 A7,7 0 1 0 7.3,6.8 M4.5,4.5 V8.5 H8.5", B("#FFE2E6EE"), 2.2));
            var zero = TimerBtn(zcv, 14, "#FF23262E", "#FF343946", () => c.Zero()); zero.ToolTip = "เริ่มใหม่จากศูนย์"; if (timeDown) zero.ToolTip = "กลับไปเวลาเต็ม";
            var go = TimerBtn(icv, 15, "#FF4A2320", "#FF6A332E", () => c.Flip()); go.Margin = new Thickness(0, 0, 6, 0);
            DockPanel.SetDock(zero, Dock.Right); row.Children.Add(zero); DockPanel.SetDock(go, Dock.Right); row.Children.Add(go); sp.Children.Add(row);

            Border fill = null; var chips = new List<Border>();
            if (timeDown)
            {
                fill = new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = B("#FFE5483A"), HorizontalAlignment = HorizontalAlignment.Left };
                var track = new Grid { Margin = new Thickness(0, 6, 0, 7) }; track.Children.Add(new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = B("#FF2E2527") }); track.Children.Add(fill); sp.Children.Add(track);
                var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 0, -5, 0) };
                foreach (int m in new[] { 5, 10, 15, 30 })
                {
                    int min = m; var t = T(m.ToString(), 11, "#C9C3B7", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center;
                    var b = new Border { Height = 20, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 5, 0), Cursor = Cursors.Hand, Child = t, Tag = m * 60, ToolTip = "เริ่มนับถอยหลัง " + m + " นาที" };
                    b.MouseLeftButtonDown += (s, e) => e.Handled = true;
                    b.MouseLeftButtonUp += (s, e) => { e.Handled = true; c.From(min * 60); SaveSoon(); timeShow(); };
                    b.MouseEnter += delegate { b.Opacity = 0.8; }; b.MouseLeave += delegate { b.Opacity = 1; };
                    chips.Add(b); g.Children.Add(b);
                }
                sp.Children.Add(g);
            }
            timeShow = () =>
            {
                num.Text = c.Text; num.Foreground = B(c.Over ? "#FFFF6A5A" : c.Running ? "#FFFFFFFF" : "#FFA9A294");
                icon.Data = Geometry.Parse(c.Running ? "M7,5 H10.5 V19 H7 Z M13.5,5 H17 V19 H13.5 Z" : "M8,5 V19 L19,12 Z"); go.ToolTip = c.Running ? "หยุดชั่วคราว" : "เริ่ม";
                if (fill != null) fill.Width = W * c.Left / c.Goal;
                foreach (var b in chips) { bool on = (int)b.Tag == c.Goal; b.Background = B(on ? "#FF4A2320" : "#FF23262E"); ((TextBlock)b.Child).Foreground = B(on ? "#FFFFB3A8" : "#FFC9C3B7"); }
            };
            timeShow();
            if (timeT == null) { timeT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; timeT.Tick += delegate { if (IsVisible) timeShow(); }; }
            timeT.Start();
            card.Child = sp; root.Children.Add(card); UpdateLayout();
            Left = ox; Top = up ? oy + Orb - ActualHeight : oy; Clamp();
        }
        UIElement TimerTab(string text, bool down)
        {
            var t = T(text, 11.5, timeDown == down ? "#F08A3C" : "#A9A294", FontWeights.SemiBold);
            var b = new Border { Background = B("#01000000"), Padding = new Thickness(0, 0, 11, 0), Cursor = Cursors.Hand, Child = t, Tag = text };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (timeDown == down) return; timeDown = down; SaveSoon(); ShowTimer(); };
            return b;
        }
        Border TimerBtn(UIElement pic, double size, string bg, string over, Action act)
        {
            var b = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(5), Background = B(bg), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                Child = new Viewbox { Width = size, Height = size, Child = pic, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            b.MouseEnter += delegate { b.Background = B(over); }; b.MouseLeave += delegate { b.Background = B(bg); };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; act(); timeShow(); };
            return b;
        }
        // --test-orb: presses a real button of the open card, found by its tip or name
        bool Press(string name)
        {
            Func<DependencyObject, Border> find = null;
            find = o =>
            {
                var b = o as Border; if (b != null && (name.Equals(b.ToolTip) || name.Equals(b.Tag))) return b;
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var f = find(VisualTreeHelper.GetChild(o, i)); if (f != null) return f; }
                return null;
            };
            UpdateLayout(); var hit = find(root); if (hit == null) return false;
            hit.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = MouseLeftButtonUpEvent }); return true;
        }
        void TestTimer(Action<string, bool> check, string outBase)
        {
            timeDown = false; OpenMenu(); ShowTimer(); check("timer: opens from the menu, at 0, not running", open && calc && !MenuOpen && countUp.Text == "00:00" && !countUp.Running);
            check("timer: start", Press("เริ่ม") && countUp.Running); Pump(() => false, 1300); check("timer: counts (" + countUp.Text + ")", countUp.Text == "00:01");
            check("timer: fold back", Press("ย่อเป็นไอคอน") && !open && !timeT.IsEnabled); Pump(() => false, 1000); check("timer: goes on while folded (" + countUp.Text + ")", countUp.Text == "00:02");
            Expand(); check("timer: strip opens, screen timer off", open && !calc && !timeT.IsEnabled); Collapse(); ShowTimer(); check("timer: still running when opened again", countUp.Running);
            Press("หยุดชั่วคราว"); var was = countUp.Text; Pump(() => false, 1100); check("timer: pause", !countUp.Running && countUp.Text == was); Press("เริ่ม"); countUp.Skip += 4321; timeShow(); check("timer: over an hour (" + countUp.Text + ")", countUp.Text.StartsWith("1:12:0")); Save(outBase + "-timer-hour.png");
            countUp.Skip -= 4051; timeShow(); Save(outBase + "-timer-up.png");
            check("timer: other mode", Press("นับถอยหลัง") && timeDown && countUp.Running); check("timer: 5 minutes", Press("เริ่มนับถอยหลัง 5 นาที") && countDown.Running && countDown.Text == "05:00" && countDown.Goal == 300);
            Refresh(); Pump(() => !px.Busy, 8000); check("timer: fresh prices do no harm", calc && countDown.Running);
            countDown.Skip = 298.5 - (300 - countDown.Left); check("timer: last seconds (" + countDown.Text + ")", countDown.Text == "00:02"); countDown.Skip += 60; timeShow(); check("timer: time up stays 00:00", countDown.Over && countDown.Text == "00:00" && !countDown.Running); Save(outBase + "-timer-over.png");
            check("timer: start after time up", Press("เริ่ม") && countDown.Text == "05:00" && countDown.Running); Press("กลับไปเวลาเต็ม"); check("timer: back to full, stopped", countDown.Text == "05:00" && !countDown.Running);
            Press("เริ่มนับถอยหลัง 15 นาที"); countDown.Skip = 318; timeShow(); Save(outBase + "-timer-down.png");
            SaveState(); countDown.Zero(); countDown.Goal = 60; timeDown = false; LoadState(); ox = oy = -20000; check("timer: mode and minutes remembered", timeDown && countDown.Goal == 900);
            Press("จับเวลา"); Press("เริ่มใหม่จากศูนย์"); check("timer: zero", !timeDown && countUp.Text == "00:00" && !countUp.Running); countDown.Zero(); ShowOrb();
        }

        // --test-orb <out>: pictures of the orb with its fire (8 moments, 4x), the menu's pages and the calculator; nothing on the screen
        public string SnapOrb(string outBase)
        {
            var log = new System.Text.StringBuilder(); LoadState(); ShowOrb(); ring.Stop();
            var sheet = new DrawingVisual(); double z = 4, s = Orb + 2 * RingPad; var clock = System.Diagnostics.Stopwatch.StartNew(); double paint = 0;
            using (var dc = sheet.RenderOpen())
            {
                dc.DrawRectangle(B("#FF20242A"), null, new Rect(0, 0, s * z * 4, s * z * 2 + 80));
                for (int i = 0; i < 8; i++)
                {
                    clock.Restart(); ring.Paint(new[] { 0, 0.12, 0.28, 0.42, 0.7, 1.2, 1.9, 2.55 }[i]); paint += clock.Elapsed.TotalMilliseconds;
                    orbBox.Opacity = ring.Opacity = 1; var v = (FrameworkElement)root; v.Measure(new Size(s, s)); v.Arrange(new Rect(0, 0, s, s)); v.UpdateLayout();
                    var one = new RenderTargetBitmap((int)s, (int)s, 96, 96, PixelFormats.Pbgra32); one.Render(v); var big = new RenderTargetBitmap((int)(s * z), (int)(s * z), 96 * z, 96 * z, PixelFormats.Pbgra32); big.Render(v);
                    dc.DrawImage(big, new Rect(i % 4 * s * z, i / 4 * s * z, s * z, s * z)); dc.DrawImage(one, new Rect(10 + i * 70, s * z * 2 + 9, s, s));
                }
            }
            var r = new RenderTargetBitmap((int)(s * z * 4), (int)(s * z * 2 + 80), 96, 96, PixelFormats.Pbgra32); r.Render(sheet); SavePng(r, outBase + "-ring.png");
            log.AppendLine("one frame of the fire: " + (paint / 8).ToString("0.00") + " ms");
            int k = 0;
            foreach (var body in new[] { MenuRows(), CaptureRows(), ExitAsk() })
            {
                var h = new Grid { Margin = new Thickness(-7, -3, -5, -5) }; h.Children.Add(body);
                var c = (FrameworkElement)new PopWin(this, orbBox, h).Content; var holder = new Border { Background = B("#FF3A4A3A"), Padding = new Thickness(12) };
                ((Window)LogicalTreeHelper.GetParent(c)).Content = null; holder.Child = c; SnapEl(holder, outBase + "-menu" + ++k + ".png");
            }
            // the clicks, with the real windows far off the screen
            TestOff = true; ox = -20000; oy = -20000; Show(); ShowOrb(); Pump(() => false, 300);
            Action<string, bool> check = (what, ok) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            var me = System.Diagnostics.Process.GetCurrentProcess(); var c0 = me.TotalProcessorTime; clock.Restart(); Pump(() => false, 4000); me.Refresh();
            log.AppendLine("orb with the fire on: " + ((me.TotalProcessorTime - c0).TotalMilliseconds / clock.Elapsed.TotalMilliseconds * 100).ToString("0.0") + "% of one core");
            if (Left > -19000) { Hide(); return log + "STOPPED: the test window is on the screen"; }
            Func<string, bool> alive = what =>
            {
                double last = -1, lo = 9, hi = 0; int steps = 0; clock.Restart();
                EventHandler look = delegate { double v = ring.Now; if (v != last) { steps++; last = v; } lo = Math.Min(lo, v); hi = Math.Max(hi, v); };   // at every picture WPF draws
                CompositionTarget.Rendering += look; var fr = new DispatcherFrame(); var stop = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; stop.Tick += delegate { stop.Stop(); fr.Continue = false; };
                var u0 = me.TotalProcessorTime; stop.Start(); Dispatcher.PushFrame(fr); CompositionTarget.Rendering -= look; me.Refresh(); double cpu = (me.TotalProcessorTime - u0).TotalMilliseconds / clock.Elapsed.TotalMilliseconds * 100;   // Pump sleeps between looks: too slow to count pictures
                log.AppendLine(what + ": " + (steps / clock.Elapsed.TotalSeconds).ToString("0") + " steps a second, " + cpu.ToString("0.0") + "% of one core, light " + lo.ToString("0.00") + "-" + hi.ToString("0.00")); return steps > 135 && hi - lo > 0.4;
            };
            check("the ring breathes by itself", alive("ring"));
            OrbClick(); check("one click: nothing for a moment", !MenuOpen); Pump(() => MenuOpen, 600); check("one click: the menu", MenuOpen && !open);
            OrbClick(); check("a slower second click: the strip", open && !calc && !MenuOpen); Collapse(); check("folded back to the orb, position kept", !open && ring != null && ox == -20000 && Left == ox + 3 - RingPad); check("  and the ring breathes again", alive("ring after folding back"));
            lastClick = DateTime.MinValue; OrbClick(); Pump(() => false, 90); OrbClick(); check("two quick clicks: the strip, no menu", open && !MenuOpen); Pump(() => false, 400); check("  and no menu later", open && !MenuOpen); Collapse();
            lastClick = DateTime.MinValue; OrbClick(); Pump(() => MenuOpen, 600); Pump(() => false, 700); OrbClick(); check("a click on the open menu's orb closes it", !MenuOpen && !open); Pump(() => false, 400); check("  and it stays closed", !MenuOpen);
            OpenMenu(); Pump(() => !MenuOpen, 3000); check("the mouse is elsewhere: the menu goes by itself", !MenuOpen);
            MenuPage(ExitAsk(), true); Pump(() => !MenuOpen, 2000); check("the exit question waits", MenuOpen); CloseMenu();
            OpenMenu(); ShowCalc(); check("calculator from the menu", open && calc && !MenuOpen); Refresh(); Pump(() => !px.Busy, 15000); Pump(() => false, 300); check("fresh prices while it is open: no harm", calc);
            resNow = new[] { -17, -58, -28, 23 }; resGoal = 75; SaveState(); resNow = new int[4]; resGoal = 10; LoadState(); check("numbers remembered", string.Join(",", resNow) == "-17,-58,-28,23" && resGoal == 75); ox = oy = -20000;
            Expand(); check("strip after the calculator", open && !calc); Collapse(); TestTimer(check, outBase); Hide();
            var scr = new Rect(0, 0, 1920, 1040); bool fits = true;
            foreach (var q in new[] { new Point(0, 0), new Point(1876, 0), new Point(0, 996), new Point(1876, 996), new Point(900, 500), new Point(1000, 500) })
            {
                var t = new Rect(q, new Size(Orb, Orb)); var a = PopWin.Place(t, 190, 160, scr, q.X + Orb / 2 < 960, false); var m = new Rect(a, new Size(182, 152));
                fits &= scr.Contains(m) && !m.IntersectsWith(t); log.AppendLine("orb " + q + " -> menu " + a);
            }
            check("menu on the screen and beside the orb at every corner", fits);
            var keep = resNow; int kg = resGoal; resNow = new[] { -17, -58, -28, 23 }; resGoal = 75;
            ShowCalc(); Pump(() => false, 400); Save(outBase + "-calc.png");
            resNow = new[] { 75, 81, -120, 0 }; ShowCalc(); Pump(() => false, 400); Save(outBase + "-calc2.png"); resNow = keep; resGoal = kg;
            foreach (var t in new[] { "-17", "−17%", "(-17%)", " 23 ", "+5", "-", "", "abc", "12a", "-58%" }) { int v; bool ok = ReadNum(t, out v); log.AppendLine("read \"" + t + "\" = " + (ok ? v.ToString() : "no")); }
            log.AppendLine("missing: " + string.Join(" | ", new[] { -17, -58, -28, 23, 75, 80 }.Select(v => v + " " + Missing(v, 75))));
            return log.ToString();
        }
        static void SnapEl(FrameworkElement e, string f)
        {
            e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); e.Arrange(new Rect(e.DesiredSize)); e.UpdateLayout();
            var r = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth * 2), (int)Math.Ceiling(e.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32); r.Render(e); SavePng(r, f);
        }
        static void SavePng(BitmapSource b, string f) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var fs = File.Create(f)) e.Save(fs); }
    }

    // A hair-thin red line round the orb with a soft red glow (24 Dec: the light running along it looked jerky, the owner wanted this):
    // it pops out and flashes twice, then breathes slowly, and again. Three still pictures, painted once; WPF itself animates
    // their opacity and size 60 times a second, so nothing is repainted here.
    class FireRing : Grid
    {
        // the round, in seconds: { time, value }, eased with a sine between
        const double Round = 6.6;
        static readonly double[,] KLine = { { 0, 0.42 }, { 0.12, 1 }, { 0.28, 0.35 }, { 0.42, 1 }, { 1.2, 0.42 }, { 2.55, 0.95 }, { 3.9, 0.42 }, { 5.25, 0.95 }, { Round, 0.42 } };
        static readonly double[,] KGlow = { { 0, 0.22 }, { 0.12, 1 }, { 0.28, 0.2 }, { 0.42, 1 }, { 1.2, 0.22 }, { 2.55, 0.8 }, { 3.9, 0.22 }, { 5.25, 0.8 }, { Round, 0.22 } };
        static readonly double[,] KHot = { { 0, 0 }, { 0.12, 1 }, { 0.28, 0 }, { 0.42, 0.75 }, { 0.95, 0 }, { Round, 0 } };
        static readonly double[,] KSize = { { 0, 1 }, { 0.12, 1.1 }, { 0.28, 1 }, { 0.42, 1.07 }, { 0.68, 0.99 }, { 0.9, 1 }, { 1.2, 1 }, { 2.55, 1.03 }, { 3.9, 1 }, { 5.25, 1.03 }, { Round, 1 } };
        readonly double rad, size; int n; readonly Image line, glow, hot; readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        public FireRing(double rad, double size)
        {
            this.rad = rad; this.size = size; Width = Height = size; IsHitTestVisible = false; RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = zoom;
            glow = Pic(); line = Pic(); hot = Pic();
            IsVisibleChanged += delegate { if (IsVisible) Start(); else Stop(); };
        }
        Image Pic() { var m = new Image { Width = size, Height = size, Stretch = Stretch.Fill, Opacity = 0 }; RenderOptions.SetBitmapScalingMode(m, BitmapScalingMode.Linear); Children.Add(m); return m; }
        void Start()
        {
            Setup();
            line.BeginAnimation(OpacityProperty, Anim(KLine)); glow.BeginAnimation(OpacityProperty, Anim(KGlow)); hot.BeginAnimation(OpacityProperty, Anim(KHot));
            var z = Anim(KSize); zoom.BeginAnimation(ScaleTransform.ScaleXProperty, z); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, z);
        }
        public void Stop()
        {
            line.BeginAnimation(OpacityProperty, null); glow.BeginAnimation(OpacityProperty, null); hot.BeginAnimation(OpacityProperty, null);
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, null); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        }
        static System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames Anim(double[,] k)
        {
            var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(Round), RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
            var ease = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut };
            for (int i = 0; i < k.GetLength(0); i++) a.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(k[i, 1], System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(k[i, 0])), ease));
            System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(a, 60); a.Freeze(); return a;
        }
        public double Now { get { return line.Opacity; } }
        static double At(double[,] k, double t)
        {
            for (int i = 1; i < k.GetLength(0); i++) if (t <= k[i, 0]) return k[i - 1, 1] + (k[i, 1] - k[i - 1, 1]) * (1 - Math.Cos(Math.PI * (t - k[i - 1, 0]) / (k[i, 0] - k[i - 1, 0]))) / 2;
            return k[k.GetLength(0) - 1, 1];
        }
        // one still moment, for --test-orb
        public void Paint(double t)
        {
            Setup(); Stop(); t %= Round; line.Opacity = At(KLine, t); glow.Opacity = At(KGlow, t); hot.Opacity = At(KHot, t); zoom.ScaleX = zoom.ScaleY = At(KSize, t);
        }
        // the pictures, at the screen's own pixels
        void Setup()
        {
            var src = PresentationSource.FromVisual(this); double d = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1;
            int m = (int)Math.Round(size * d); if (m == n) return; n = m;
            glow.Source = Draw((q, up) => Math.Exp(-up / 0.095) * 0.62 * Math.Max(0, 1 - up / 0.4), 255, 28, 20);
            line.Source = Draw((q, up) => Line(q, 0.022, 0.024), 240, 42, 30);                 // about 1 px
            hot.Source = Draw((q, up) => 0.9 * Line(q, 0.022, 0.03) + 0.3 * Math.Exp(-up / 0.06) * Math.Max(0, 1 - up / 0.4), 255, 176, 140);
        }
        BitmapSource Draw(Func<double, double, double> how, double r, double g, double b)
        {
            var px = new byte[n * n * 4];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                double x = ((i + 0.5) / n - 0.5) * size / rad, y = ((j + 0.5) / n - 0.5) * size / rad, q = Math.Sqrt(x * x + y * y) - 1; if (q < -0.12 || q > 0.4) continue;
                double al = Math.Min(1, how(q, Math.Max(0, q)) * (q < 0 ? Math.Max(0, 1 + q / 0.1) : 1)); int k = (j * n + i) * 4;
                px[k] = (byte)(b * al); px[k + 1] = (byte)(g * al); px[k + 2] = (byte)(r * al); px[k + 3] = (byte)(al * 255);
            }
            var s = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, px, n * 4); s.Freeze(); return s;
        }
        static double Line(double d, double at, double w) { double q = (d - at) / w; return q * q > 9 ? 0 : Math.Exp(-q * q); }
    }
}
