// Draws the chosen design (17 Dec 2569): a solid verdict column glued to the left edge of the game's item
// tooltip, its name band carrying on the tooltip's own header frame, one Tier/points row level with every
// mod line, and a glowing gold frame on the key mods (star + sweep of light + slow breathing glow).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Poe2Triage
{
    static class Look
    {
        public static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        public static SolidColorBrush B(string hex) { var b = new SolidColorBrush(C(hex)); b.Freeze(); return b; }
        public static readonly FontFamily Ui = new FontFamily("Leelawadee UI"), Serif = new FontFamily("Palatino Linotype, Book Antiqua, Georgia"), Mono = new FontFamily("Consolas");
        public static readonly Color Gold = C("#EFCF6A");
        public static string Name(Verdict v) { return v == Verdict.Priceless ? "PRICELESS" : v == Verdict.Check ? "CHECK" : v == Verdict.Valuable ? "VALUABLE" : "CRAFT"; }
        public static Color Bg(Verdict v) { return C(v == Verdict.Priceless ? "#A3A8B0" : v == Verdict.Check ? "#EFCF6A" : v == Verdict.Valuable ? "#6FD49A" : "#7DB8EA"); }
        public static Color Fg(Verdict v) { return C(v == Verdict.Priceless ? "#15171B" : v == Verdict.Check ? "#1E1702" : v == Verdict.Valuable ? "#052313" : "#061A2C"); }
    }

    // Everything is built in screen pixels; k scales the mock-up sizes (made for a 57 px tall name header).
    class Painter
    {
        readonly Canvas cv; readonly double k; readonly bool anim;
        public Painter(Canvas cv, double k, bool anim) { this.cv = cv; this.k = k; this.anim = anim; }

        T Put<T>(T e, double x, double y) where T : UIElement { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); cv.Children.Add(e); return e; }

        void Breathe(UIElement e)
        {
            if (!anim) return;
            var a = new DoubleAnimation(1, 0.78, TimeSpan.FromSeconds(0.9)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            e.BeginAnimation(UIElement.OpacityProperty, a);
        }

        // text drawn as a shape, so it can have letter spacing and a thin outline like the design
        Path Word(string s, FontFamily f, FontWeight w, double size, double spacing, Brush fill, double stroke)
        {
            var g = new GeometryGroup(); double x = 0;
            var tf = new Typeface(f, FontStyles.Normal, w, FontStretches.Normal);
            foreach (var ch in s)
            {
                var ft = new FormattedText(ch.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, size, Brushes.Black, 1.0);
                var geo = ft.BuildGeometry(new Point(x, 0)); g.Children.Add(geo);
                x += ft.WidthIncludingTrailingWhitespace + spacing;
            }
            return new Path { Data = g, Fill = fill, Stroke = stroke > 0 ? fill : null, StrokeThickness = stroke, SnapsToDevicePixels = false };
        }

        TextBlock Text(string s, FontFamily f, double size, FontWeight w, Brush b)
        {
            var t = new TextBlock { Text = s, FontFamily = f, FontSize = size, FontWeight = w, Foreground = b };
            TextOptions.SetTextFormattingMode(t, TextFormattingMode.Display);
            return t;
        }

        static Brush Chip(int t, out Brush fg)
        {
            fg = Look.B(t >= 5 || t == 0 ? "#E8E3DA" : t <= 2 ? "#1E1702" : "#15171B");
            return Look.B(t == 1 ? "#EFCF6A" : t == 2 ? "#F3E6BE" : t == 3 || t == 4 ? "#D6D2CB" : "#4A4D55");
        }
        static Brush PointsBrush(double p) { return Look.B(p >= 2 ? "#EFCF6A" : p >= 1 ? "#FFFFFF" : "#A3A8B0"); }

        // the verdict column: name band, score, Prefix/Suffix dots
        public void Column(Result r, double x, double y, double w, double h, double bandH, System.Drawing.Color[] headerCol, int topEnd, int botStart, double scoreY)
        {
            var bg = Look.Bg(r.Verdict); var fgc = Look.Fg(r.Verdict); var fg = new SolidColorBrush(fgc); fg.Freeze();
            Put(new Rectangle { Width = w, Height = h, Fill = new SolidColorBrush(bg) }, x, y);
            // name band: a touch darker, with the tooltip's own frame lines copied in at the top and bottom
            Put(new Rectangle { Width = w, Height = bandH, Fill = Look.B("#26000000") }, x, y);
            if (headerCol != null && headerCol.Length > 2)
            {
                Strip(headerCol, 0, topEnd, x, y, w);
                Strip(headerCol, botStart, headerCol.Length - 1, x, y + botStart, w);
            }
            else Put(new Rectangle { Width = w, Height = Math.Max(2, 3 * k), Fill = Look.B("#574A2C") }, x, y + bandH - Math.Max(2, 3 * k));
            var name = Look.Name(r.Verdict);
            bool longName = name.Length >= 7;
            var word = Word(name, Look.Serif, FontWeights.Bold, (longName ? 16 : 18) * k, (longName ? 1 : 2.5) * k, fg, 0.7 * k);
            var wb = word.Data.Bounds;
            Put(word, x + (w - wb.Width) / 2 - wb.Left, y + (bandH - wb.Height) / 2 - wb.Top);

            // score + Prefix / Suffix
            var sc = Text(r.Score.ToString("0.0", CultureInfo.InvariantCulture), Look.Ui, 50 * k, FontWeights.Bold, fg);
            sc.Width = w; sc.TextAlignment = TextAlignment.Center;
            Put(sc, x, scoreY);
            double py = scoreY + 66 * k;
            Dots("Prefix", r.Prefixes, r.MaxAffix, fg, x + 10 * k, py);
            Dots("Suffix", r.Suffixes, r.MaxAffix, fg, x + 10 * k, py + 18 * k);
        }

        void Strip(System.Drawing.Color[] col, int a, int b, double x, double y, double w)
        {
            if (b < a) return;
            var px = new byte[(b - a + 1) * 4];
            for (int i = a; i <= b; i++) { var c = col[i]; px[(i - a) * 4] = c.B; px[(i - a) * 4 + 1] = c.G; px[(i - a) * 4 + 2] = c.R; px[(i - a) * 4 + 3] = 255; }
            var bmp = BitmapSource.Create(1, b - a + 1, 96, 96, PixelFormats.Bgra32, null, px, 4); bmp.Freeze();
            var img = new Image { Source = bmp, Width = w, Height = b - a + 1, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            Put(img, x, y);
        }

        void Dots(string label, int used, int max, Brush fg, double x, double y)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var t = Text(label, Look.Ui, 12 * k, FontWeights.Bold, fg); t.Margin = new Thickness(0, 0, 4 * k, 0); t.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(t);
            for (int i = 0; i < Math.Max(1, max); i++)
                sp.Children.Add(new Ellipse { Width = 7 * k, Height = 7 * k, Margin = new Thickness(0, 0, 4 * k, 0), Stroke = fg, StrokeThickness = 1.5 * k, Fill = i < used ? fg : Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center });
            Put(sp, x, y);
        }

        // one Tier / points row; key rows get the star, a sweep of light and the breathing glow
        public void Row(ShownLine l, double colX, double cy)
        {
            Brush cfg; var cbg = Chip(l.Tier, out cfg);
            var chip = new Border { Width = 30 * k, Height = 18 * k, CornerRadius = new CornerRadius(4 * k), Background = cbg, VerticalAlignment = VerticalAlignment.Center };
            chip.Child = new TextBlock { Text = l.Tier > 0 ? "T" + l.Tier : "T?", FontFamily = Look.Mono, FontWeight = FontWeights.Bold, FontSize = 12 * k, Foreground = cfg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var pts = Text(l.Points.ToString("0.0", CultureInfo.InvariantCulture), Look.Ui, (l.Key ? 19 : 16) * k, FontWeights.Bold, l.Key ? Look.B("#EFCF6A") : PointsBrush(l.Points));
            pts.HorizontalAlignment = HorizontalAlignment.Right; pts.VerticalAlignment = VerticalAlignment.Center;
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (l.Key)
            {
                var star = new Path { Data = Geometry.Parse("M12 2l2.9 6.9 7.1.6-5.4 4.7 1.7 7-6.3-3.9-6.3 3.9 1.7-7L2 9.5l7.1-.6z"), Fill = Look.B("#EFCF6A"), Stretch = Stretch.Uniform, Width = 14 * k, Height = 14 * k, Margin = new Thickness(0, 0, 4 * k, 0), VerticalAlignment = VerticalAlignment.Center };
                g.Children.Add(star);
            }
            Grid.SetColumn(chip, 1); g.Children.Add(chip);
            Grid.SetColumn(pts, 2); g.Children.Add(pts);
            double w = l.Key ? 110 * k : 102 * k, h = l.Key ? 30 * k : 24 * k;
            var row = new Border
            {
                Width = w, Height = h, Background = Look.B("#1E1702"), CornerRadius = new CornerRadius((l.Key ? 5 : 4) * k),
                Padding = new Thickness(6 * k, 0, 6 * k, 0), Child = g, ClipToBounds = true
            };
            if (l.Key)
            {
                row.BorderBrush = Look.B("#EFCF6A"); row.BorderThickness = new Thickness(Math.Max(1, k));
                row.Effect = new DropShadowEffect { Color = Look.C("#FFF3C4"), ShadowDepth = 0, BlurRadius = 12 * k, Opacity = 1 };
                // the sweep of light lives in its own clipped box on top of the row
                var host = new Canvas { Width = w, Height = h, ClipToBounds = true, IsHitTestVisible = false };
                var shine = new Rectangle
                {
                    Width = 36 * k, Height = h,
                    Fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 246, 214), 0), new GradientStop(Color.FromArgb(0x88, 255, 246, 214), 0.5), new GradientStop(Color.FromArgb(0, 255, 246, 214), 1) }, new Point(0, 0), new Point(1, 0.3))
                };
                var tt = new TranslateTransform(-40 * k, 0); shine.RenderTransform = tt;
                host.Children.Add(shine);
                Put(row, colX + 4 * k, cy - h / 2);
                Put(host, colX + 4 * k, cy - h / 2);
                if (anim)
                {
                    var sweep = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(2.5) };
                    sweep.KeyFrames.Add(new LinearDoubleKeyFrame(-40 * k, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                    sweep.KeyFrames.Add(new EasingDoubleKeyFrame(w, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.5)), new SineEase { EasingMode = EasingMode.EaseInOut }));
                    sweep.KeyFrames.Add(new DiscreteDoubleKeyFrame(w, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.5))));
                    tt.BeginAnimation(TranslateTransform.XProperty, sweep);
                }
                else shine.Visibility = Visibility.Collapsed;
                Breathe(row);
            }
            else Put(row, colX + 8 * k, cy - h / 2);
        }

        public void Connector(double x0, double x1, double y, bool key)
        {
            if (x1 - x0 < 2) return;
            Put(new Rectangle { Width = x1 - x0, Height = Math.Max(1, 2 * k), Fill = new SolidColorBrush(key ? Look.Gold : Color.FromArgb(0x55, Look.Gold.R, Look.Gold.G, Look.Gold.B)) }, x0, y - k);
        }

        public void Frame(double x0, double x1, double cy)
        {
            var f = new Border
            {
                Width = x1 - x0 + 24 * k, Height = 30 * k, CornerRadius = new CornerRadius(6 * k),
                BorderBrush = new SolidColorBrush(Look.Gold), BorderThickness = new Thickness(Math.Max(1, 2 * k)),
                Background = new SolidColorBrush(Color.FromArgb(0x26, Look.Gold.R, Look.Gold.G, Look.Gold.B)),
                Effect = new DropShadowEffect { Color = Look.Gold, ShadowDepth = 0, BlurRadius = 12 * k, Opacity = 0.55 }
            };
            Put(f, x0 - 12 * k, cy - 15 * k);
            Breathe(f);
        }

        // a small dark note (messages like "unidentified")
        public Border Note(string s)
        {
            var b = new Border { Background = Look.B("#F2101114"), BorderBrush = Look.B("#FF4A3B22"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 5, 10, 6) };
            b.Child = Text(s, Look.Ui, 13.5, FontWeights.SemiBold, Look.B("#E8E3DA"));
            return b;
        }
    }

    static class Scene
    {
        public const double ColW = 118;

        // Builds the overlay in screen pixels. Returns the canvas and the pixel rectangle it covers.
        // "working on it": a gold light running along the two frame lines of the item-name bar (design 6, 17 Dec)
        public static Canvas Loader(Layout lay, out Rect area)
        {
            double h = lay.HeaderBottom - lay.HeaderTop + 1, k = h / 57.0, w = lay.Right - lay.Left;
            double trim = Math.Round(18 * k), lw = w - 2 * trim, glow = Math.Round(70 * k);
            area = new Rect(lay.Left, lay.HeaderTop - 2, w, h + 4);
            var cv = new Canvas { Width = w, Height = h + 4, IsHitTestVisible = false };
            Action<double, double, bool> line = (top, thick, back) =>
            {
                var clip = new Canvas { Width = lw, Height = thick, ClipToBounds = true };
                Canvas.SetLeft(clip, trim); Canvas.SetTop(clip, top);
                var gb = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 233, 168), 0));
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 243, 196), 0.5));
                gb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 233, 168), 1));
                var bar = new Rectangle { Width = glow, Height = thick, Fill = gb };
                clip.Children.Add(bar);
                var an = new DoubleAnimation(back ? lw : -glow, back ? -glow : lw, TimeSpan.FromSeconds(1.2)) { RepeatBehavior = RepeatBehavior.Forever };
                bar.BeginAnimation(Canvas.LeftProperty, an);
                cv.Children.Add(clip);
            };
            double t1 = Math.Max(3, lay.TopStripEnd - lay.HeaderTop), t2 = Math.Max(3, lay.HeaderBottom - lay.BottomStripStart);
            line(2, t1, false);
            line(2 + lay.BottomStripStart - lay.HeaderTop, t2, true);
            return cv;
        }

        public static Rect Under; public static double UnderK = 1;   // under the column + item window (screen-relative px), set by Build
        public static Canvas Build(Result r, Layout lay, System.Drawing.Rectangle screen, bool anim, out Rect area)
        {
            var cv = new Canvas();
            int headerH = lay.HeaderBottom - lay.HeaderTop + 1;
            // a rare's name bar has two lines (57 px at 1080p), a magic item's one (33 px): size by the line height (17 Dec)
            double k = Math.Max(0.55, Math.Min(2.6, headerH / (headerH < 45 ? 33.0 : 57.0)));
            var pt = new Painter(cv, k, anim);
            double colW = ColW * k;
            bool right = lay.Left - colW < screen.Left;            // no room on the left: glue it to the right edge
            double colX = right ? lay.Right + 1 : lay.Left - colW;
            var first = lay.Lines.First(); var last = lay.Lines.Last();
            double bandH = headerH;
            double scoreTop = lay.HeaderTop + bandH + 4 * k, scoreH = 104 * k;
            bool scoreBelow = first.Y - 17 * k < scoreTop + scoreH;   // not enough room between the header and the first line
            double bottom = last.Y + Math.Max(lay.Pitch * 0.6, 18 * k);
            double scoreY = scoreBelow ? bottom : scoreTop;
            if (scoreBelow) bottom += scoreH;
            double colH = bottom - lay.HeaderTop;
            pt.Column(r, colX, lay.HeaderTop, colW, colH, bandH, lay.HeaderColumn, lay.TopStripEnd - lay.HeaderTop, lay.BottomStripStart - lay.HeaderTop, scoreY);
            for (int i = 0; i < r.Lines.Count && i < lay.Lines.Count; i++)
            {
                var l = r.Lines[i]; var t = lay.Lines[i];
                if (l.Key) pt.Frame(t.X0, t.X1, t.Y);
                if (right) pt.Connector(t.X1 + (l.Key ? 14 : 8) * k, colX, t.Y, l.Key);
                else pt.Connector(colX + colW, t.X0 - (l.Key ? 14 : 8) * k, t.Y, l.Key);
                pt.Row(l, colX, t.Y);
            }
            Under = new Rect(Math.Min(colX, lay.Left), lay.HeaderTop + colH + 2 * k, Math.Max(colX + colW, lay.Right) - Math.Min(colX, lay.Left), 0); UnderK = k;   // the market price line goes here
            double minX = Math.Min(colX, lay.Left) - 30 * k, maxX = Math.Max(colX + colW, lay.Right) + 30 * k;
            area = new Rect(minX, lay.HeaderTop - 20 * k, maxX - minX, colH + 40 * k);
            foreach (UIElement e in cv.Children) { Canvas.SetLeft(e, Canvas.GetLeft(e) - area.X); Canvas.SetTop(e, Canvas.GetTop(e) - area.Y); }
            cv.Width = area.Width; cv.Height = area.Height;
            return cv;
        }

        // No tooltip found: the same column as a small panel by the cursor, each row followed by its mod text.
        public static Canvas Panel(Result r, bool anim, out Rect size)
        {
            var cv = new Canvas();
            double k = 1;
            var pt = new Painter(cv, k, anim);
            double bandH = 40, pitch = 31, textW = 0;
            var texts = new List<TextBlock>();
            foreach (var l in r.Lines)
            {
                var t = new TextBlock { Text = l.Text, FontFamily = Look.Ui, FontSize = 14, Foreground = Look.B("#8888FF"), FontWeight = FontWeights.SemiBold };
                TextOptions.SetTextFormattingMode(t, TextFormattingMode.Display);
                t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); textW = Math.Max(textW, t.DesiredSize.Width); texts.Add(t);
            }
            double rowsTop = bandH + 112;
            double h = rowsTop + r.Lines.Count * pitch + 8;
            double w = ColW + 20 + textW + 14;
            cv.Children.Add(new Rectangle { Width = w, Height = h, Fill = Look.B("#F208090B"), Stroke = Look.B("#FF4A3B22"), StrokeThickness = 1 });
            pt.Column(r, 0, 0, ColW, h, bandH, null, 0, 0, bandH + 4);
            for (int i = 0; i < r.Lines.Count; i++)
            {
                double cy = rowsTop + i * pitch + pitch / 2;
                var t = texts[i]; Canvas.SetLeft(t, ColW + 20); Canvas.SetTop(t, cy - t.DesiredSize.Height / 2); cv.Children.Add(t);
                if (r.Lines[i].Key) pt.Frame(ColW + 20, ColW + 20 + t.DesiredSize.Width, cy);
                pt.Row(r.Lines[i], 0, cy);
            }
            cv.Width = w; cv.Height = h; size = new Rect(0, 0, w, h);
            return cv;
        }
    }
}
