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
        // the pen (owner 19 Dec, design 5): one colour and size for every picture; size 1–100 % = 1–40 points on the picture at 100 %
        public static readonly string[] PenColors = { "#FFFF4D4D", "#FFFFB020", "#FFFFE14D", "#FF4DD97A", "#FF4DB8FF", "#FFB07CFF", "#FFFFFFFF", "#FF111111" };
        public static int PenColor = 0, PenSize = 15;
        public static double PenWidth(int pct) { return 1 + 39.0 * (Math.Max(1, Math.Min(100, pct)) - 1) / 99; }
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
        // the copy button (owner 27 Dec): PNG for the apps that take it (keeps see-through parts) + a plain picture on white for the rest
        public static WF.DataObject Pack(BitmapSource pic)
        {
            var png = new MemoryStream(); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(pic)); enc.Save(png);
            var flat = new SD.Bitmap(pic.PixelWidth, pic.PixelHeight, SD.Imaging.PixelFormat.Format24bppRgb);
            png.Position = 0;
            using (var b = new SD.Bitmap(png)) using (var g = SD.Graphics.FromImage(flat))
            {
                g.Clear(SD.Color.White); g.InterpolationMode = SD.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = SD.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(b, new SD.Rectangle(0, 0, flat.Width, flat.Height), 0, 0, b.Width, b.Height, SD.GraphicsUnit.Pixel);
            }
            png = new MemoryStream(png.ToArray());   // a stream at its start
            var d = new WF.DataObject(); d.SetData("PNG", false, png); d.SetData(WF.DataFormats.Bitmap, true, flat);
            return d;
        }
    }

    static class PicTest
    {
        public static void Run(string img, string outBase, bool clip = false)
        {
            var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(System.IO.Path.GetFullPath(img)); bi.EndInit(); bi.Freeze();
            var crop = new CroppedBitmap(bi, new Int32Rect(1135, 0, 530, 370)); crop.Freeze();
            var w = new PicWin(crop, 1, -20000, -20000, 1); w.Show();
            Pump(500); Save(w, outBase + "-pic.png");
            w.BeginCrop(); w.SetCrop(new Rect(0.2, 0.15, 0.5, 0.6)); Pump(300); Save(w, outBase + "-pic-crop.png");
            w.EndCrop(true); Pump(300); Save(w, outBase + "-pic-cropped.png");
            w.BeginCrop(); Pump(200); w.EndCrop(true); Pump(200); Save(w, outBase + "-pic-cropped2.png");   // again: nothing moves
            // the pen (19 Dec): two strokes, undo the crop, undo a stroke, redo it
            w.BeginPen(); Pics.PenColor = 0; Pics.PenSize = 15;
            w.AddStroke(new[] { new Point(140, 90), new Point(200, 70), new Point(280, 95), new Point(300, 140), new Point(220, 170), new Point(150, 150), new Point(135, 100) });
            Pics.PenColor = 4; Pics.PenSize = 40; w.Bar.Mode();
            w.AddStroke(new[] { new Point(160, 230), new Point(240, 200), new Point(330, 240) });
            Pump(300); Save(w, outBase + "-pic-pen.png");
            w.Undo(); w.Undo(); Pump(300); Save(w, outBase + "-pic-undo2.png");   // the blue stroke, then the red one
            w.Undo(); Pump(300); Save(w, outBase + "-pic-undo3.png");             // the crop: the whole picture, in place
            w.Redo(); w.Redo(); Pump(300); Save(w, outBase + "-pic-redo.png");    // the crop and the red stroke again
            w.EndPen(); Pump(200); Save(w, outBase + "-pic-bar.png");
            // the copy (27 Dec): the part shown + the strokes, at the picture's own pixels; while cropping: what is inside the frame
            SavePng(w.Picture(), outBase + "-copy.png");
            w.BeginCrop(); w.SetCrop(new Rect(0.5, 0.5, 0.25, 0.25)); Pump(200); SavePng(w.Picture(), outBase + "-copy-cropping.png");
            if (clip)   // really through the clipboard: only on a window station of its own, never on the owner's
            {
                w.Bar.DoCopy(); Pump(200); Save(w, outBase + "-pic-copied.png");
                using (var im = WF.Clipboard.GetImage()) im.Save(outBase + "-clip.png", SD.Imaging.ImageFormat.Png);
                using (var ms = (MemoryStream)WF.Clipboard.GetData("PNG")) File.WriteAllBytes(outBase + "-clip-png.png", ms.ToArray());
                Pump(1500); Save(w, outBase + "-pic-copied-after.png");
            }
            w.EndCrop(false); Pump(200);
            w.SetOp(0.6); w.SetThrough(true); w.Bar.Toggle(); Pump(300); Save(w, outBase + "-pic-hidden.png");
            w.Close();
        }
        static void Pump(int ms)
        {
            var end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end) { var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => f.Continue = false)); Dispatcher.PushFrame(f); System.Threading.Thread.Sleep(10); }
        }
        static void SavePng(BitmapSource b, string f) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using (var st = File.Create(f)) enc.Save(st); }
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
        readonly BitmapSource src;
        double zoom; public double Op = 1; public bool Through, BarOn = true;
        readonly Border frame; PicBar bar; IntPtr hwnd;
        // cropping (owner 19 Dec, option 1 of the crop design): the part shown, as fractions of the picture; Cropping = the crop
        // frame is up (the whole picture, the rest darkened, 8 handles)
        readonly ImageBrush brush; Rect crop = new Rect(0, 0, 1, 1), sel; public bool Cropping; Canvas over;
        // the pen (owner 19 Dec, design 5): strokes on a canvas the size of the whole picture at 100 %, scaled and moved with the zoom and crop;
        // undo / redo: the strokes and the crops (owner 2ก)
        readonly Grid layer; readonly Canvas ink; public bool Drawing; Polyline cur;
        class Step { public Polyline Line; public Rect From, To; }
        readonly List<Step> undo = new List<Step>(), redo = new List<Step>();
        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }
        public bool IsCropped { get { return crop.Width < 0.999 || crop.Height < 0.999; } }
        public PicBar Bar { get { return bar; } }

        public PicWin(BitmapSource src, double scale, double x, double y, double z)
        {
            this.src = src; w0 = src.PixelWidth / scale; h0 = src.PixelHeight / scale; zoom = z;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
            ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true; Left = x; Top = y; Title = "ภาพ POE2Triage";
            brush = new ImageBrush(src) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox }; RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
            frame = new Border { Background = brush, BorderBrush = Look.B("#FF3A3F4A"), BorderThickness = new Thickness(1), Cursor = Cursors.SizeAll };
            ink = new Canvas { Width = w0, Height = h0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
            layer = new Grid { ClipToBounds = true }; layer.Children.Add(ink); frame.Child = layer;
            layer.MouseLeftButtonDown += (s, e) =>
            {
                if (!Drawing) return;
                e.Handled = true;
                cur = new Polyline { Stroke = Look.B(Pics.PenColors[Pics.PenColor]), StrokeThickness = Pics.PenWidth(Pics.PenSize), StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                var p = e.GetPosition(ink); cur.Points.Add(p); cur.Points.Add(p);   // a click alone = a dot
                ink.Children.Add(cur); layer.CaptureMouse();
            };
            layer.MouseMove += (s, e) => { if (cur != null && layer.IsMouseCaptured) cur.Points.Add(e.GetPosition(ink)); };
            layer.MouseLeftButtonUp += (s, e) =>
            {
                if (cur == null) return;
                layer.ReleaseMouseCapture(); Did(new Step { Line = cur }); cur = null;
            };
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
                if (Cropping || Drawing) return;
                if (e.ClickCount == 2) { ZoomTo(1, e.GetPosition(frame)); return; }
                try { DragMove(); } catch { }
            };
            MouseWheel += (s, e) => ZoomTo(zoom * (e.Delta > 0 ? 1.1 : 1 / 1.1), e.GetPosition(frame));
        }
        void Resize()
        {
            var v = Cropping ? new Rect(0, 0, 1, 1) : crop;
            frame.Width = Math.Max(16, w0 * v.Width * zoom); frame.Height = Math.Max(16, h0 * v.Height * zoom); brush.Viewbox = v;
            // the strokes follow the part shown (inside the 1 px border)
            double kx = (frame.Width - 2) / (w0 * v.Width), ky = (frame.Height - 2) / (h0 * v.Height);
            ink.RenderTransform = new MatrixTransform(kx, 0, 0, ky, -v.X * w0 * kx, -v.Y * h0 * ky);
            if (Cropping) LayoutOver();
        }
        // ---- cropping
        public void BeginCrop()
        {
            if (Cropping) return;
            if (Through) SetThrough(false);   // the handles need the mouse
            if (Drawing) EndPen();
            if (over == null) MakeOver();
            Cropping = true; sel = crop;
            Left -= crop.X * w0 * zoom; Top -= crop.Y * h0 * zoom;   // the part shown stays where it is
            Resize(); layer.Children.Add(over); frame.Cursor = null;
            if (bar != null) bar.Mode();
        }
        public void EndCrop(bool apply)
        {
            if (!Cropping) return;
            var was = crop;
            if (apply) crop = sel;
            Cropping = false; layer.Children.Remove(over); frame.Cursor = Through ? null : Cursors.SizeAll;
            Left += crop.X * w0 * zoom; Top += crop.Y * h0 * zoom;
            Resize();
            if (crop != was) Did(new Step { From = was, To = crop });
            if (bar != null) bar.Mode();
        }
        // ---- the pen
        public void BeginPen()
        {
            if (Drawing) return;
            if (Cropping) EndCrop(true);
            if (Through) SetThrough(false);
            Drawing = true; layer.Background = Look.B("#01000000"); frame.Cursor = Cursors.Pen;
            if (bar != null) bar.Mode();
        }
        public void EndPen()
        {
            if (!Drawing) return;
            if (cur != null) { layer.ReleaseMouseCapture(); Did(new Step { Line = cur }); cur = null; }
            Drawing = false; layer.Background = null; frame.Cursor = Through ? null : Cursors.SizeAll;
            if (bar != null) bar.Mode();
        }
        public void AddStroke(Point[] pts)   // --test-pic
        {
            var l = new Polyline { Stroke = Look.B(Pics.PenColors[Pics.PenColor]), StrokeThickness = Pics.PenWidth(Pics.PenSize), StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            foreach (var p in pts) l.Points.Add(p);
            ink.Children.Add(l); Did(new Step { Line = l });
        }
        void Did(Step st) { undo.Add(st); redo.Clear(); if (bar != null) bar.Mode(); }
        public void Undo() { if (undo.Count == 0) return; var st = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1); Apply(st, false); redo.Add(st); if (bar != null) bar.Mode(); }
        public void Redo() { if (redo.Count == 0) return; var st = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1); Apply(st, true); undo.Add(st); if (bar != null) bar.Mode(); }
        void Apply(Step st, bool forward)
        {
            if (st.Line != null) { if (forward) ink.Children.Add(st.Line); else ink.Children.Remove(st.Line); return; }
            if (Cropping) EndCrop(false);
            Rect a = forward ? st.From : st.To, b = forward ? st.To : st.From;
            crop = b; Left += (b.X - a.X) * w0 * zoom; Top += (b.Y - a.Y) * h0 * zoom;   // the whole picture stays where it is
            Resize();
        }
        // what the copy button copies: the part shown (while cropping: inside the frame) with the strokes, at the picture's own
        // pixels whatever the zoom and the opacity
        public BitmapSource Picture()
        {
            var v = Cropping ? sel : crop; int W = src.PixelWidth, H = src.PixelHeight;
            int x = Math.Max(0, Math.Min(W - 1, (int)Math.Round(v.X * W))), y = Math.Max(0, Math.Min(H - 1, (int)Math.Round(v.Y * H)));
            int w = Math.Max(1, Math.Min(W - x, (int)Math.Round(v.Right * W) - x)), h = Math.Max(1, Math.Min(H - y, (int)Math.Round(v.Bottom * H) - y));
            var part = new CroppedBitmap(src, new Int32Rect(x, y, w, h));
            var dv = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.NearestNeighbor);
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(part, new Rect(0, 0, w, h));
                dc.PushTransform(new MatrixTransform(W / w0, 0, 0, H / h0, -x, -y));
                foreach (Polyline l in ink.Children)
                {
                    var g = new StreamGeometry();
                    using (var c = g.Open()) { c.BeginFigure(l.Points[0], false, false); c.PolyLineTo(l.Points.Skip(1).ToList(), true, true); }
                    dc.DrawGeometry(null, new Pen(l.Stroke, l.StrokeThickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                }
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze();
            return rtb;
        }
        public bool Copy()
        {
            try { WF.Clipboard.SetDataObject(Pics.Pack(Picture()), true, 8, 25); return true; }   // the game may hold the clipboard a moment
            catch (Exception ex) { Log.Write("copy picture: " + ex.Message); return false; }
        }
        public void FullPicture() { sel = new Rect(0, 0, 1, 1); if (Cropping) LayoutOver(); }
        public void SetCrop(Rect r) { sel = r; if (Cropping) LayoutOver(); }   // --test-pic
        readonly Rectangle[] shade = new Rectangle[4]; Rectangle dash; readonly Border[] hand = new Border[8];
        // handle k: x side (0 left, 1 middle, 2 right), y side; the middle ones only move one edge
        static readonly int[] HX = { 0, 1, 2, 2, 2, 1, 0, 0 }, HY = { 0, 0, 0, 1, 2, 2, 2, 1 };
        int dragK = -2; Point dragP; Rect dragR;
        void MakeOver()
        {
            over = new Canvas { Background = Look.B("#01000000"), ClipToBounds = true };
            for (int i = 0; i < 4; i++) { shade[i] = new Rectangle { Fill = Look.B("#A6000000"), IsHitTestVisible = false }; over.Children.Add(shade[i]); }
            dash = new Rectangle { Stroke = Look.B("#FFF2D48A"), StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 3, 2 }, IsHitTestVisible = false }; over.Children.Add(dash);
            for (int k = 0; k < 8; k++)
            {
                hand[k] = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(2), Background = Look.B("#FFF3E9DC"), BorderBrush = Look.B("#FF161A22"), BorderThickness = new Thickness(1), IsHitTestVisible = false };
                over.Children.Add(hand[k]);
            }
            over.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                var p = e.GetPosition(over); int k = HitHandle(p);
                if (e.ClickCount == 2 && k == -1) { EndCrop(true); return; }   // double click inside = done
                if (k == -3) { try { DragMove(); } catch { } return; }        // outside the crop frame: move the window
                dragK = k; dragP = p; dragR = sel; over.CaptureMouse();
            };
            over.MouseMove += (s, e) =>
            {
                var p = e.GetPosition(over);
                if (!over.IsMouseCaptured) { over.Cursor = CursorFor(HitHandle(p)); return; }
                double iw = Math.Max(1, over.ActualWidth), ih = Math.Max(1, over.ActualHeight), dx = (p.X - dragP.X) / iw, dy = (p.Y - dragP.Y) / ih;
                double minW = Math.Min(1, 24 / iw), minH = Math.Min(1, 24 / ih);
                double l = dragR.Left, t = dragR.Top, r = dragR.Right, b = dragR.Bottom;
                if (dragK == -1)   // move the frame
                {
                    double nx = Math.Max(0, Math.Min(1 - dragR.Width, l + dx)), ny = Math.Max(0, Math.Min(1 - dragR.Height, t + dy));
                    sel = new Rect(nx, ny, dragR.Width, dragR.Height);
                }
                else
                {
                    if (HX[dragK] == 0) l = Math.Max(0, Math.Min(r - minW, l + dx)); else if (HX[dragK] == 2) r = Math.Min(1, Math.Max(l + minW, r + dx));
                    if (HY[dragK] == 0) t = Math.Max(0, Math.Min(b - minH, t + dy)); else if (HY[dragK] == 2) b = Math.Min(1, Math.Max(t + minH, b + dy));
                    sel = new Rect(l, t, r - l, b - t);
                }
                LayoutOver();
            };
            over.MouseLeftButtonUp += (s, e) => { if (over.IsMouseCaptured) over.ReleaseMouseCapture(); dragK = -2; };
            over.SizeChanged += delegate { LayoutOver(); };
        }
        // a handle (0–7), -1 inside the crop frame, -3 outside
        int HitHandle(Point p)
        {
            double iw = over.ActualWidth, ih = over.ActualHeight;
            for (int k = 0; k < 8; k++)
            {
                double hx = (sel.Left + sel.Width * HX[k] / 2) * iw, hy = (sel.Top + sel.Height * HY[k] / 2) * ih;
                if (Math.Abs(p.X - hx) <= 9 && Math.Abs(p.Y - hy) <= 9) return k;
            }
            // the frame's own edges grab too
            double L = sel.Left * iw, T = sel.Top * ih, R = sel.Right * iw, B = sel.Bottom * ih;
            bool inY = p.Y > T - 5 && p.Y < B + 5, inX = p.X > L - 5 && p.X < R + 5;
            if (inY && Math.Abs(p.X - L) <= 5) return 7; if (inY && Math.Abs(p.X - R) <= 5) return 3;
            if (inX && Math.Abs(p.Y - T) <= 5) return 1; if (inX && Math.Abs(p.Y - B) <= 5) return 5;
            return p.X >= L && p.X <= R && p.Y >= T && p.Y <= B ? -1 : -3;
        }
        static Cursor CursorFor(int k)
        {
            if (k == -1) return Cursors.SizeAll; if (k < 0) return Cursors.Arrow;
            if (k == 1 || k == 5) return Cursors.SizeNS; if (k == 3 || k == 7) return Cursors.SizeWE;
            return k == 0 || k == 4 ? Cursors.SizeNWSE : Cursors.SizeNESW;
        }
        void LayoutOver()
        {
            if (over == null) return;
            double iw = Math.Max(0, frame.Width - 2), ih = Math.Max(0, frame.Height - 2);
            double L = sel.Left * iw, T = sel.Top * ih, R = sel.Right * iw, B = sel.Bottom * ih;
            Action<Rectangle, double, double, double, double> put = (r, x, y, w, h) => { Canvas.SetLeft(r, x); Canvas.SetTop(r, y); r.Width = Math.Max(0, w); r.Height = Math.Max(0, h); };
            put(shade[0], 0, 0, iw, T); put(shade[1], 0, B, iw, ih - B); put(shade[2], 0, T, L, B - T); put(shade[3], R, T, iw - R, B - T);
            put(dash, L, T, R - L, B - T);
            for (int k = 0; k < 8; k++) { Canvas.SetLeft(hand[k], L + (R - L) * HX[k] / 2 - 6); Canvas.SetTop(hand[k], T + (B - T) * HY[k] / 2 - 6); }
        }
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
        public void SetThrough(bool on) { if (on && Cropping) EndCrop(true); if (on && Drawing) EndPen(); Through = on; Style(on); frame.Cursor = on || Cropping ? null : Cursors.SizeAll; }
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
    // owner 19 Dec (design 5 of the pen design): pictures, no words, on the buttons; the pen swaps the whole bar for the pen's bar
    // (8 colours, size 1–100 %, ↶ ↷, ✓), as cropping does
    class PicBar : Window
    {
        const double ArrowH = 28;
        readonly PicWin pic; readonly Border arrowBtn, barBox; readonly Path arrow; readonly TextBlock opText, sizeText; readonly Slider op, size;
        readonly StackPanel col; readonly DockPanel dp, dpCrop, dpPen; readonly IconBtn thru, cropBtn, penBtn, undoBtn, redoBtn; readonly StackPanel dots;

        static TextBlock T(string s, double sz, string c) { return new TextBlock { Text = s, FontSize = sz, Foreground = Look.B(c), FontFamily = Look.Ui, VerticalAlignment = VerticalAlignment.Center }; }
        // icons: 24 × 24 line drawings
        const string IThru = "M10,10 v11 l3,-3 l2,4 l2,-1 l-2,-4 h4 z", ICrop = "M6,2 v14 a2,2 0 0 0 2,2 h14 M18,22 V8 a2,2 0 0 0 -2,-2 H2",
            IPen = "M4,20 l4,-1 L19,8 l-3,-3 L5,16 z M14,7 l3,3", IUndo = "M9,14 L4,9 l5,-5 M4,9 h11 a5,5 0 0 1 0,10 h-3", IRedo = "M15,14 l5,-5 l-5,-5 M20,9 H9 a5,5 0 0 0 0,10 h3",
            IDrop = "M12,3 c-4,5 -6,8 -6,11 a6,6 0 0 0 12,0 c0,-3 -2,-6 -6,-11 z", IDropHalf = "M12,20 a6,6 0 0 1 -6,-6 c0,-3 2,-6 6,-11 z",
            ICheck = "M5,12 l5,5 L19,7", IFull = "M4,9 V4 h5 M15,4 h5 v5 M20,15 v5 h-5 M9,20 H4 v-5", ISize = "M5,19 L19,5",
            ICopy = "M9,9 h11 v11 h-11 z M5,15 H4 V4 h11 v1", INo = "M6,6 L18,18 M18,6 L6,18";

        class IconBtn : Border
        {
            readonly Canvas cv; bool on, off; DispatcherTimer back;
            public IconBtn(string data, string tip, bool dashBox = false, string filled = null)
            {
                Width = 28; Height = 26; CornerRadius = new CornerRadius(6); BorderThickness = new Thickness(1); Cursor = Cursors.Hand; ToolTip = tip; VerticalAlignment = VerticalAlignment.Center; Margin = new Thickness(1, 0, 1, 0);
                cv = new Canvas { Width = 24, Height = 24 };
                if (dashBox) cv.Children.Add(new Rectangle { Width = 12, Height = 12, RadiusX = 1, RadiusY = 1, StrokeThickness = 1.8, StrokeDashArray = new DoubleCollection { 1.4, 1.4 }, Margin = new Thickness(3, 3, 0, 0) });
                if (filled != null) cv.Children.Add(new Path { Data = Geometry.Parse(filled), StrokeThickness = 0 });
                cv.Children.Add(new Path { Data = Geometry.Parse(data), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
                Child = new Viewbox { Width = 17, Height = 17, Child = cv };
                Background = Look.B("#01000000");
                MouseEnter += delegate { if (!on && !off) Background = Look.B("#FF262C38"); };
                MouseLeave += delegate { Paint(); };
                Paint();
            }
            public void Set(bool isOn, bool isOff) { on = isOn; off = isOff; Cursor = off ? null : Cursors.Hand; Paint(); }
            // another icon for a moment (copied ✓ / failed ✕), then the button's own again
            public void Flash(string data, bool good)
            {
                var p = (Path)cv.Children[cv.Children.Count - 1];
                if (back != null) back.Stop(); else Tag = p.Data;
                p.Data = Geometry.Parse(data); on = good; Paint();
                back = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
                back.Tick += delegate { back.Stop(); back = null; p.Data = (Geometry)Tag; on = false; Paint(); };
                back.Start();
            }
            void Paint()
            {
                string c = off ? "#FF4A4F5A" : on ? "#FFEFCF6A" : "#FFC9CED8";
                Background = Look.B(on ? "#FF2A2410" : "#01000000"); BorderBrush = Look.B(on ? "#FF6A5A2A" : "#00000000");
                foreach (Shape sh in cv.Children) { if (sh is Path && sh.StrokeThickness == 0) sh.Fill = Look.B(c); else sh.Stroke = Look.B(c); }
            }
            public bool Off { get { return off; } }
        }
        // the gold-and-pearl slider
        class Slider : Grid
        {
            readonly Border fill, knob; readonly Func<double> get; readonly Action<double> set;
            public Slider(Func<double> get, Action<double> set, double wheel)
            {
                this.get = get; this.set = set;
                Height = 16; MinWidth = 50; Background = Look.B("#01000000"); Cursor = Cursors.Hand; Margin = new Thickness(4, 0, 4, 0); VerticalAlignment = VerticalAlignment.Center;
                Children.Add(new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = Look.B("#FF2A2F3A"), VerticalAlignment = VerticalAlignment.Center });
                fill = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = Look.B("#FFC9A75A"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
                knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Look.B("#FFF3E9DC"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
                Children.Add(fill); Children.Add(knob);
                MouseLeftButtonDown += (s, e) => { CaptureMouse(); Slide(e.GetPosition(this).X); e.Handled = true; };
                MouseMove += (s, e) => { if (IsMouseCaptured) Slide(e.GetPosition(this).X); };
                MouseLeftButtonUp += (s, e) => ReleaseMouseCapture();
                SizeChanged += delegate { Draw(); };
                MouseWheel += (s, e) => { set(get() + (e.Delta > 0 ? wheel : -wheel)); e.Handled = true; };
            }
            void Slide(double x) { double w = Math.Max(1, ActualWidth - 14); set(Math.Max(0, Math.Min(1, (x - 7) / w))); }
            public void Draw() { double w = Math.Max(0, ActualWidth - 14), p = Math.Max(0, Math.Min(1, get())); fill.Width = 7 + w * p; knob.Margin = new Thickness(w * p, 0, 0, 0); }
        }
        static FrameworkElement Sep() { return new Border { Width = 1, Height = 18, Background = Look.B("#FF3A3F4A"), Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center }; }
        static Border CloseBtn(PicWin pic)
        {
            var close = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(5), Background = Look.B("#FFB33A3A"), Cursor = Cursors.Hand, ToolTip = "ปิดภาพนี้", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) };
            close.Child = new Path { Data = Geometry.Parse("M0,0 L7,7 M7,0 L0,7"), Stroke = Brushes.White, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            close.MouseLeftButtonUp += delegate { pic.Close(); };
            return close;
        }
        static void AddL(DockPanel d, params FrameworkElement[] es) { foreach (var e in es) { DockPanel.SetDock(e, Dock.Left); d.Children.Add(e); } }
        static void AddR(DockPanel d, params FrameworkElement[] es) { foreach (var e in es) { DockPanel.SetDock(e, Dock.Right); d.Children.Add(e); } }

        // the copy button (owner 27 Dec), in the usual bar and in the crop bar: ✓ for a moment = the picture is on the clipboard
        readonly List<IconBtn> copyBtns = new List<IconBtn>();
        IconBtn CopyBtn(string tip) { var b = new IconBtn(ICopy, tip); b.MouseLeftButtonUp += delegate { DoCopy(); }; copyBtns.Add(b); return b; }
        public void DoCopy() { bool ok = pic.Copy(); foreach (var b in copyBtns) b.Flash(ok ? ICheck : INo, ok); }

        public PicBar(PicWin pic)
        {
            this.pic = pic; new TipHost(this);   // our tooltips: WPF's fell behind (23 Dec)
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
            barBox = new Border { Background = Look.B("#FF161A22"), BorderBrush = Look.B("#FF3A3F4A"), BorderThickness = new Thickness(1, 0, 1, 1), CornerRadius = new CornerRadius(0, 0, 8, 8), Padding = new Thickness(6, 5, 8, 6) };

            // the usual bar: ✕ | through, crop, pen, copy | opacity
            dp = new DockPanel();
            thru = new IconBtn(IThru, "คลิกทะลุ: เมาส์ผ่านภาพไปที่เกม (ลาก/ซูมภาพไม่ได้จนกว่าจะปิด)", true);
            thru.MouseLeftButtonUp += delegate { pic.SetThrough(!pic.Through); Look_(); };
            cropBtn = new IconBtn(ICrop, "ครอบภาพ: ลากจุดรอบภาพเข้ามาเพื่อตัดขอบ");
            cropBtn.MouseLeftButtonUp += delegate { pic.BeginCrop(); };
            penBtn = new IconBtn(IPen, "ปากกา: วาด/เขียนลงบนภาพ · ย้อนกลับ/ทำซ้ำอยู่ในแถบปากกา");
            penBtn.MouseLeftButtonUp += delegate { pic.BeginPen(); };
            var drop = new IconBtn(IDrop, "ความทึบของภาพ", false, IDropHalf); drop.Cursor = null; drop.Width = 22;
            opText = T("100%", 12, "#FFF3E9DC"); opText.Width = 36; opText.TextAlignment = TextAlignment.Right;
            op = new Slider(() => (pic.Op - 0.1) / 0.9, v => { SetOp(v > 1.5 ? v : 0.1 + 0.9 * v); }, 0.05 / 0.9);
            AddL(dp, CloseBtn(pic), Sep(), thru, cropBtn, penBtn, CopyBtn("คัดลอกภาพ: เอาไปวางที่อื่นได้เลย (Ctrl+V)"), Sep(), drop);
            AddR(dp, opText); dp.Children.Add(op);

            // while cropping: ✕ | crop (lit) hint … copy, full picture, ✓
            dpCrop = new DockPanel();
            var cropOn = new IconBtn(ICrop, "กำลังครอบภาพ"); cropOn.Set(true, false); cropOn.Cursor = null;
            var full = new IconBtn(IFull, "คืนภาพเต็ม: กรอบกลับเป็นทั้งภาพ"); full.MouseLeftButtonUp += delegate { pic.FullPicture(); };
            var done = new IconBtn(ICheck, "เสร็จ: ครอบตามกรอบ (หรือดับเบิลคลิกในกรอบ)"); done.Set(true, false); done.MouseLeftButtonUp += delegate { pic.EndCrop(true); };
            AddL(dpCrop, CloseBtn(pic), Sep(), cropOn);
            AddR(dpCrop, done, full, CopyBtn("คัดลอกเฉพาะในกรอบ: เอาไปวางที่อื่นได้เลย (Ctrl+V)"));
            var hint = T("ลากจุดรอบภาพเข้ามา", 12, "#FFA9AEB8"); hint.Margin = new Thickness(6, 0, 4, 0); hint.TextTrimming = TextTrimming.CharacterEllipsis;
            dpCrop.Children.Add(hint);

            // the pen: pen (lit) | 8 colours | size | ↶ ↷ ✓
            dpPen = new DockPanel();
            var penOn = new IconBtn(IPen, "ปากกา: ลากบนภาพเพื่อวาด · กด ✓ เมื่อเสร็จ"); penOn.Set(true, false); penOn.MouseLeftButtonUp += delegate { pic.EndPen(); };
            dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < Pics.PenColors.Length; i++)
            {
                int n = i;
                var g = new Grid { Width = 22, Height = 22, Cursor = Cursors.Hand, Background = Look.B("#01000000"), ToolTip = "สีปากกา" };
                g.Children.Add(new Ellipse { Width = 20, Height = 20, StrokeThickness = 2 });
                g.Children.Add(new Ellipse { Width = 14, Height = 14, Fill = Look.B(Pics.PenColors[i]), Stroke = Look.B("#66000000"), StrokeThickness = 1 });
                g.MouseLeftButtonUp += delegate { Pics.PenColor = n; Look_(); };
                dots.Children.Add(g);
            }
            var sz = new IconBtn(ISize, "ขนาดหัวปากกา 1–100%"); sz.Cursor = null; sz.Width = 20;
            sizeText = T("15%", 12, "#FFF3E9DC"); sizeText.Width = 34; sizeText.TextAlignment = TextAlignment.Right;
            size = new Slider(() => (Pics.PenSize - 1) / 99.0, v => { Pics.PenSize = (int)Math.Round(v > 1.5 ? v : 1 + 99 * v); Pics.PenSize = Math.Max(1, Math.Min(100, Pics.PenSize)); Look_(); }, 1 / 99.0 * 5);
            undoBtn = new IconBtn(IUndo, "ย้อนกลับ (เส้นที่วาด / การครอบ)"); undoBtn.MouseLeftButtonUp += delegate { if (!undoBtn.Off) pic.Undo(); };
            redoBtn = new IconBtn(IRedo, "ทำซ้ำ"); redoBtn.MouseLeftButtonUp += delegate { if (!redoBtn.Off) pic.Redo(); };
            var penDone = new IconBtn(ICheck, "เสร็จ: เลิกวาด กลับแถบเดิม"); penDone.Set(true, false); penDone.MouseLeftButtonUp += delegate { pic.EndPen(); };
            AddL(dpPen, penOn, Sep(), dots, Sep(), sz);
            AddR(dpPen, penDone, redoBtn, undoBtn, Sep(), sizeText);
            dpPen.Children.Add(size);

            barBox.Child = dp;
            // the bar's empty space moves the picture too
            barBox.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == barBox || e.OriginalSource == dp || e.OriginalSource == dpCrop || e.OriginalSource == dpPen) { try { pic.DragMove(); } catch { } } };
            col.Children.Add(barBox);
            Content = col;
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x80 | 0x08000000);
            };
            Look_();
        }
        public void Mode()
        {
            barBox.Child = pic.Cropping ? dpCrop : pic.Drawing ? dpPen : dp;
            if (!pic.BarOn && (pic.Cropping || pic.Drawing)) SetBar(true);
            pic.Follow(); Look_();
        }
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
            op.Draw(); opText.Text = Math.Round(pic.Op * 100) + "%";
            size.Draw(); sizeText.Text = Pics.PenSize + "%";
            thru.Set(pic.Through, false);
            cropBtn.Set(pic.IsCropped, false);   // gold = this picture is cropped
            undoBtn.Set(false, !pic.CanUndo); redoBtn.Set(false, !pic.CanRedo);
            for (int i = 0; i < dots.Children.Count; i++) ((Ellipse)((Grid)dots.Children[i]).Children[0]).Stroke = Look.B(i == Pics.PenColor ? "#FFEFCF6A" : "#00000000");
        }
        // the arrow sits over the picture's bottom-left; the bar right under the picture, at least 330 wide (the pen's bar: 470)
        public void Place(double l, double t, double w, double h)
        {
            Width = Math.Max(w, pic.Drawing ? 470 : 330); Left = l; Top = t + h - ArrowH;
        }
    }
}
