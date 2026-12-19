// Picture windows (owner 18 Dec, option 4 of the picture-window design + a small arrow, bottom-left of the picture,
// that shows/hides the bar): the picture button under the Vaal Orb → capture part of the screen (drag a box) or the
// picture copied to the clipboard → a floating picture: drag = move, mouse wheel = zoom (round the mouse), double click = 100%.
// Bar under it: opacity slider, "คลิกทะลุ" (the mouse goes through the picture to the game), close.
// The picture and its bar are two windows: the bar's window stays clickable while the picture lets the mouse through.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using System.Windows.Threading;
using WF = System.Windows.Forms;
using SD = System.Drawing;

namespace Poe2Triage
{
    static class Pics
    {
        public static readonly List<PicWin> Open = new List<PicWin>();
        public static bool Hidden;
        // shown only while the game (or our own window) is in front, like the Vaal Orb
        public static void SetVisible(bool on) { Hidden = !on; foreach (var w in Open.ToList()) w.ShowAll(on); }
        public static double Scale(Visual v)
        {
            var src = v != null ? PresentationSource.FromVisual(v) : null;
            return src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1;
        }
        public static BitmapSource ToSource(SD.Image b)
        {
            using (var ms = new MemoryStream())
            {
                b.Save(ms, SD.Imaging.ImageFormat.Png); ms.Position = 0;
                var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = ms; bi.EndInit(); bi.Freeze();
                return bi;
            }
        }
        // the screen under the mouse, the orb faded out first so it isn't in the picture
        public static void Snip(Window orb)
        {
            double scale = Scale(orb); orb.Opacity = 0;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
            t.Tick += delegate
            {
                t.Stop();
                BitmapSource full = null; SD.Rectangle bounds = SD.Rectangle.Empty;
                try
                {
                    bounds = WF.Screen.FromPoint(WF.Cursor.Position).Bounds;
                    using (var bmp = new SD.Bitmap(bounds.Width, bounds.Height, SD.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (var g = SD.Graphics.FromImage(bmp)) g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);
                        full = ToSource(bmp);
                    }
                }
                catch (Exception ex) { Log.Write("snip: " + ex.Message); }
                orb.Opacity = 1;
                if (full != null) new SnipWin(full, bounds, scale).Show();
            };
            t.Start();
        }
        // a picture copied anywhere (Win+Shift+S, a browser, Paint...) or a picture file copied in Explorer
        public static bool Paste(Window orb)
        {
            BitmapSource src = null;
            try
            {
                if (WF.Clipboard.ContainsImage()) using (var img = WF.Clipboard.GetImage()) if (img != null) src = ToSource(img);
                if (src == null && WF.Clipboard.ContainsFileDropList())
                {
                    var f = WF.Clipboard.GetFileDropList().Cast<string>().FirstOrDefault(x => new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" }.Contains(System.IO.Path.GetExtension(x).ToLowerInvariant()));
                    if (f != null) { var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(f); bi.EndInit(); bi.Freeze(); src = bi; }
                }
            }
            catch (Exception ex) { Log.Write("paste picture: " + ex.Message); }
            if (src == null) return false;
            double scale = Scale(orb);
            var wa = WF.Screen.FromPoint(WF.Cursor.Position).WorkingArea;
            double w = src.PixelWidth / scale, h = src.PixelHeight / scale, aw = wa.Width / scale * 0.8, ah = wa.Height / scale * 0.8;
            double z = Math.Min(1, Math.Min(aw / w, ah / h));   // too big for the screen: fit in 80% of it
            new PicWin(src, scale, wa.Left / scale + (wa.Width / scale - w * z) / 2, wa.Top / scale + (wa.Height / scale - h * z) / 2, z).Show();
            return true;
        }
    }

    static class PicTest
    {
        public static void Run(string img, string outBase)
        {
            var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(System.IO.Path.GetFullPath(img)); bi.EndInit(); bi.Freeze();
            var crop = new CroppedBitmap(bi, new Int32Rect(1135, 0, 530, 370)); crop.Freeze();
            var w = new PicWin(crop, 1, -20000, -20000, 1); w.Show();
            Pump(500); Save(w, outBase + "-pic.png");
            w.SetOp(0.6); w.SetThrough(true); w.Bar.Toggle(); Pump(300); Save(w, outBase + "-pic-hidden.png");
            w.Close();
        }
        static void Pump(int ms)
        {
            var end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end) { var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => f.Continue = false)); Dispatcher.PushFrame(f); System.Threading.Thread.Sleep(10); }
        }
        static BitmapSource Shot(FrameworkElement e) { var r = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth), (int)Math.Ceiling(e.ActualHeight), 96, 96, PixelFormats.Pbgra32); r.Render(e); return r; }
        static void Save(PicWin w, string f)
        {
            var a = (FrameworkElement)w.Content; var b = (FrameworkElement)w.Bar.Content;
            double W = Math.Max(a.ActualWidth, b.ActualWidth), H = a.ActualHeight - 28 + b.ActualHeight;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Look.B("#FF2B2620"), null, new Rect(0, 0, W + 40, H + 40));
                dc.DrawImage(Shot(a), new Rect(20, 20, a.ActualWidth, a.ActualHeight));
                dc.DrawImage(Shot(b), new Rect(20, 20 + a.ActualHeight - 28, b.ActualWidth, b.ActualHeight));
            }
            var rtb = new RenderTargetBitmap((int)(W + 40), (int)(H + 40), 96, 96, PixelFormats.Pbgra32); rtb.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb)); using (var st = File.Create(f)) enc.Save(st);
        }
    }

    // full screen: the picture of the screen, darkened outside the box being dragged
    class SnipWin : Window
    {
        readonly BitmapSource full; readonly double scale;
        Point a; bool down; Rect sel;
        readonly RectangleGeometry hole = new RectangleGeometry(); readonly Rectangle box; readonly TextBlock size; readonly Path shade;

        public SnipWin(BitmapSource full, SD.Rectangle bounds, double scale)
        {
            this.full = full; this.scale = scale;
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false; Background = Brushes.Black;
            Left = bounds.Left / scale; Top = bounds.Top / scale; Width = bounds.Width / scale; Height = bounds.Height / scale;
            Cursor = Cursors.Cross; UseLayoutRounding = true;
            var g = new Grid();
            var img = new Image { Source = full, Stretch = Stretch.Fill }; g.Children.Add(img);
            var all = new RectangleGeometry(new Rect(0, 0, Width, Height));
            shade = new Path { Fill = Look.B("#8C000000"), Data = new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { all, hole } }, IsHitTestVisible = false };
            g.Children.Add(shade);
            var cv = new Canvas { IsHitTestVisible = false }; g.Children.Add(cv);
            box = new Rectangle { Stroke = Look.B("#FFD6CFC2"), StrokeThickness = 1.5, Visibility = Visibility.Collapsed }; cv.Children.Add(box);
            size = new TextBlock { FontFamily = Look.Ui, FontSize = 12, Foreground = Look.B("#FFF3E9DC"), Background = Look.B("#CC161A22"), Padding = new Thickness(6, 2, 6, 3), Visibility = Visibility.Collapsed }; cv.Children.Add(size);
            var hint = new Border { Background = Look.B("#E6161A22"), BorderBrush = Look.B("#FF3A3F4A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 6, 14, 7),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 24, 0, 0), IsHitTestVisible = false };
            hint.Child = new TextBlock { Text = "ลากเลือกส่วนที่ต้องการ · Esc หรือคลิกขวา = ยกเลิก", FontFamily = Look.Ui, FontSize = 13.5, Foreground = Look.B("#FFF3E9DC") };
            g.Children.Add(hint);
            Content = g;
            Loaded += delegate
            {
                Activate(); Focus();
                shade.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
            };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            MouseRightButtonUp += (s, e) => Close();
            MouseLeftButtonDown += (s, e) => { a = e.GetPosition(this); down = true; CaptureMouse(); Update(a); };
            MouseMove += (s, e) => { if (down) Update(e.GetPosition(this)); };
            MouseLeftButtonUp += (s, e) =>
            {
                if (!down) return;
                down = false; ReleaseMouseCapture();
                if (sel.Width < 6 || sel.Height < 6) { box.Visibility = size.Visibility = Visibility.Collapsed; hole.Rect = Rect.Empty; return; }   // a click: wait for a drag
                double k = full.PixelWidth / ActualWidth;
                var r = new Int32Rect((int)Math.Round(sel.X * k), (int)Math.Round(sel.Y * k), (int)Math.Round(sel.Width * k), (int)Math.Round(sel.Height * k));
                r.Width = Math.Min(r.Width, full.PixelWidth - r.X); r.Height = Math.Min(r.Height, full.PixelHeight - r.Y);
                var crop = new CroppedBitmap(full, r); crop.Freeze();
                double x = Left + sel.X, y = Top + sel.Y;
                Close();
                new PicWin(crop, scale, x, y, 1).Show();
            };
        }
        void Update(Point b)
        {
            sel = new Rect(a, b);
            hole.Rect = sel;
            box.Visibility = size.Visibility = sel.Width > 1 ? Visibility.Visible : Visibility.Collapsed;
            Canvas.SetLeft(box, sel.X); Canvas.SetTop(box, sel.Y); box.Width = sel.Width; box.Height = sel.Height;
            size.Text = (int)Math.Round(sel.Width * scale) + " × " + (int)Math.Round(sel.Height * scale);
            Canvas.SetLeft(size, sel.X); Canvas.SetTop(size, sel.Y > 26 ? sel.Y - 24 : sel.Bottom + 4);
        }
    }

    // the floating picture
    class PicWin : Window
    {
        readonly double w0, h0;   // the picture at 100%, DIPs
        double zoom; public double Op = 1; public bool Through, BarOn = true;
        readonly Border frame; PicBar bar; IntPtr hwnd;
        public PicBar Bar { get { return bar; } }

        public PicWin(BitmapSource src, double scale, double x, double y, double z)
        {
            w0 = src.PixelWidth / scale; h0 = src.PixelHeight / scale; zoom = z;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
            ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true; Left = x; Top = y; Title = "ภาพ POE2Triage";
            var brush = new ImageBrush(src) { Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
            frame = new Border { Background = brush, BorderBrush = Look.B("#FF3A3F4A"), BorderThickness = new Thickness(1), Cursor = Cursors.SizeAll };
            Resize(); Corners();
            Content = frame;
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Style(false);
            };
            Loaded += delegate
            {
                bar = new PicBar(this); bar.Owner = this; bar.Show(); Follow();
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
                if (Pics.Hidden) ShowAll(false);
            };
            Pics.Open.Add(this);
            LocationChanged += delegate { Follow(); };
            SizeChanged += delegate { Follow(); };
            Closed += delegate { Pics.Open.Remove(this); try { if (bar != null) bar.Close(); } catch { } };
            frame.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2) { ZoomTo(1, e.GetPosition(frame)); return; }
                try { DragMove(); } catch { }
            };
            MouseWheel += (s, e) => ZoomTo(zoom * (e.Delta > 0 ? 1.1 : 1 / 1.1), e.GetPosition(frame));
        }
        void Resize() { frame.Width = Math.Max(16, w0 * zoom); frame.Height = Math.Max(16, h0 * zoom); }
        void Corners() { frame.CornerRadius = BarOn ? new CornerRadius(8, 8, 0, 0) : new CornerRadius(8); }
        // the point under the mouse stays where it is
        void ZoomTo(double nz, Point p)
        {
            nz = Math.Max(0.1, Math.Min(5, nz)); if (Math.Abs(nz - zoom) < 1e-6) return;
            double f = nz / zoom; Left += p.X - p.X * f; Top += p.Y - p.Y * f;
            zoom = nz; Resize();
            if (bar != null) bar.Show_Zoom(zoom);
        }
        public double Zoom { get { return zoom; } }
        public void Follow() { if (bar != null && IsLoaded) bar.Place(Left, Top, ActualWidth, ActualHeight); }
        public void SetOp(double v) { Op = v; frame.Opacity = v; }
        public void SetThrough(bool on) { Through = on; Style(on); frame.Cursor = on ? null : Cursors.SizeAll; }
        public void SetBar(bool on) { BarOn = on; Corners(); }
        void Style(bool through)
        {
            if (hwnd == IntPtr.Zero) return;
            int ex = Native.GetWindowLong(hwnd, -20) | 0x80 | 0x08000000;   // tool window, never takes the focus from the game
            Native.SetWindowLong(hwnd, -20, through ? ex | 0x20 : ex & ~0x20);   // 0x20: the mouse goes through
        }
        public void ShowAll(bool on)
        {
            if (on) { Show(); if (bar != null) bar.Show(); Follow(); }
            else { if (bar != null) bar.Hide(); Hide(); }
        }
    }

    // the arrow (bottom-left over the picture) + the bar under it; see-through everywhere else
    class PicBar : Window
    {
        const double ArrowH = 28;
        readonly PicWin pic; readonly Border arrowBtn, barBox; readonly Path arrow; readonly TextBlock opText; readonly Border fill, knob, thru; readonly Grid track;
        readonly StackPanel col;

        static TextBlock T(string s, double size, string c) { return new TextBlock { Text = s, FontSize = size, Foreground = Look.B(c), FontFamily = Look.Ui, VerticalAlignment = VerticalAlignment.Center }; }

        public PicBar(PicWin pic)
        {
            this.pic = pic;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
            ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.Height; UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            col = new StackPanel();
            // the arrow: ∨ = hide the bar, ∧ = show it
            var ar = new Grid { Height = ArrowH };
            arrowBtn = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Look.B("#D9161A22"), BorderBrush = Look.B("#FF4A4F5A"), BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 6), Cursor = Cursors.Hand };
            arrow = new Path { Stroke = Look.B("#FFD6CFC2"), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            arrowBtn.Child = arrow;
            arrowBtn.MouseEnter += delegate { arrowBtn.Background = Look.B("#FF2A2F3A"); }; arrowBtn.MouseLeave += delegate { arrowBtn.Background = Look.B("#D9161A22"); };
            arrowBtn.MouseLeftButtonUp += delegate { SetBar(!pic.BarOn); };
            ar.Children.Add(arrowBtn); col.Children.Add(ar);
            // the bar
            barBox = new Border { Background = Look.B("#FF161A22"), BorderBrush = Look.B("#FF3A3F4A"), BorderThickness = new Thickness(1, 0, 1, 1), CornerRadius = new CornerRadius(0, 0, 8, 8), Padding = new Thickness(10, 6, 6, 7) };
            var dp = new DockPanel();
            var close = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(5), Background = Look.B("#FFB33A3A"), Cursor = Cursors.Hand, ToolTip = "ปิดภาพนี้", Margin = new Thickness(8, 0, 0, 0) };
            close.Child = new Path { Data = Geometry.Parse("M0,0 L7,7 M7,0 L0,7"), Stroke = Brushes.White, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            close.MouseLeftButtonUp += delegate { pic.Close(); };
            DockPanel.SetDock(close, Dock.Right); dp.Children.Add(close);
            thru = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(7, 1, 7, 2), Cursor = Cursors.Hand, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "คลิกทะลุ: เมาส์ผ่านภาพไปที่เกม (ลาก/ซูมภาพไม่ได้จนกว่าจะปิด)" };
            thru.Child = T("คลิกทะลุ", 12, "#FF8A8F9A");
            thru.MouseLeftButtonUp += delegate { pic.SetThrough(!pic.Through); Look_(); };
            DockPanel.SetDock(thru, Dock.Right); dp.Children.Add(thru);
            opText = T("100%", 12, "#FFF3E9DC"); opText.Width = 34; opText.TextAlignment = TextAlignment.Right;
            DockPanel.SetDock(opText, Dock.Right); dp.Children.Add(opText);
            var lab = T("ทึบ", 12, "#FFA9AEB8"); lab.Margin = new Thickness(0, 0, 8, 0); DockPanel.SetDock(lab, Dock.Left); dp.Children.Add(lab);
            // the opacity slider: gold fill + a pearl knob
            track = new Grid { Height = 16, MinWidth = 60, Background = Look.B("#01000000"), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 4, 0) };
            track.Children.Add(new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = Look.B("#FF2A2F3A"), VerticalAlignment = VerticalAlignment.Center });
            fill = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = Look.B("#FFC9A75A"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Look.B("#FFF3E9DC"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            track.Children.Add(fill); track.Children.Add(knob);
            MouseButtonEventHandler dn = (s, e) => { track.CaptureMouse(); Slide(e.GetPosition(track).X); e.Handled = true; };
            track.MouseLeftButtonDown += dn;
            track.MouseMove += (s, e) => { if (track.IsMouseCaptured) Slide(e.GetPosition(track).X); };
            track.MouseLeftButtonUp += (s, e) => track.ReleaseMouseCapture();
            track.SizeChanged += delegate { Look_(); };
            track.MouseWheel += (s, e) => { SetOp(pic.Op + (e.Delta > 0 ? 0.05 : -0.05)); e.Handled = true; };
            dp.Children.Add(track);
            barBox.Child = dp;
            // the bar's empty space moves the picture too
            barBox.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == barBox || e.OriginalSource == dp) { try { pic.DragMove(); } catch { } } };
            col.Children.Add(barBox);
            Content = col;
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x80 | 0x08000000);
            };
            Look_();
        }
        void Slide(double x) { double w = Math.Max(1, track.ActualWidth - 14); SetOp(0.1 + 0.9 * Math.Max(0, Math.Min(1, (x - 7) / w))); }
        void SetOp(double v) { pic.SetOp(Math.Max(0.1, Math.Min(1, Math.Round(v * 100) / 100))); Look_(); }
        public void Show_Zoom(double z) { }
        public void Toggle() { SetBar(!pic.BarOn); }
        void SetBar(bool on)
        {
            pic.SetBar(on);
            if (on) { barBox.Visibility = Visibility.Visible; barBox.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))); }
            else barBox.Visibility = Visibility.Collapsed;
            Look_();
        }
        void Look_()
        {
            arrow.Data = Geometry.Parse(pic.BarOn ? "M0,0 L4,4 L8,0" : "M0,4 L4,0 L8,4");
            arrowBtn.ToolTip = pic.BarOn ? "ซ่อนแถบ" : "แสดงแถบ";
            double w = Math.Max(0, track.ActualWidth - 14), p = (pic.Op - 0.1) / 0.9;
            fill.Width = 7 + w * p; knob.Margin = new Thickness(w * p, 0, 0, 0);
            opText.Text = Math.Round(pic.Op * 100) + "%";
            thru.Background = Look.B(pic.Through ? "#FF14302A" : "#00000000"); thru.BorderBrush = Look.B(pic.Through ? "#FF2E8A6E" : "#FF3A3F4A");
            ((TextBlock)thru.Child).Foreground = Look.B(pic.Through ? "#FF7BD8B8" : "#FF8A8F9A");
        }
        // the arrow sits over the picture's bottom-left; the bar right under the picture, at least 300 wide
        public void Place(double l, double t, double w, double h)
        {
            Width = Math.Max(w, 300); Left = l; Top = t + h - ArrowH;
        }
    }
}
