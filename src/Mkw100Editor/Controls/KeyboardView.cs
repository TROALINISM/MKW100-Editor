using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Mkw100Editor.Model;

namespace Mkw100Editor.Controls
{
    /// <summary>
    /// Draws the keyboard with its lighting, and paints keys with the mouse: drag to paint, Shift+drag for a box,
    /// right button to turn keys off, Alt+click to pick up a color. With <see cref="KeyLabels"/> it shows what
    /// the keys do instead, and a click chooses a key.
    /// </summary>
    public sealed class KeyboardView : FrameworkElement
    {
        // All in key widths
        private const double Padding = 0.55;
        private const double KeyGap = 0.05;
        private const double BarReach = 0.3;
        private static readonly TimeSpan FrameTime = TimeSpan.FromMilliseconds(30);

        private static readonly Brush BodyBrush = Frozen(new LinearGradientBrush(Hex(0x1D2025), Hex(0x121418), 90));
        private static readonly Pen BodyPen = FrozenPen(Hex(0x2C3038), 1);
        private static readonly Brush WellBrush = Frozen(new SolidColorBrush(Hex(0x090A0C)));
        private static readonly Brush DarkLegend = Frozen(new SolidColorBrush(Hex(0x101216)));
        private static readonly Brush LightLegend = Frozen(new SolidColorBrush(Hex(0xF4F5F7)));
        private static readonly Brush OffLegend = Frozen(new SolidColorBrush(Hex(0x8A909C)));
        private static readonly Brush BoxBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)));
        private static readonly Pen BoxPen = FrozenPen(Colors.White, 1);
        private static readonly Pen HoverPen = FrozenPen(Colors.White, 2);
        private static readonly Color OffKey = Hex(0x262A31);
        private static readonly Rgb ChangedKey = new Rgb(0xA0, 0x24, 0x38);
        private static readonly Typeface LegendFace = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Dictionary<int, FormattedText> legends = new Dictionary<int, FormattedText>();
        private double legendUnit;
        private double legendDpi;
        private TimeSpan lastFrame;
        private bool animating;

        private LightingState state = new LightingState();
        private Led hover;
        private IDictionary<int, string> keyLabels;
        private int selectedKey = -1;

        // The stroke in progress. The lighting itself changes only when it ends.
        private enum StrokeKind { None, Paint, TurnOff }
        private StrokeKind stroke;
        private readonly HashSet<int> touched = new HashSet<int>();
        private Rgb[] strokeKeys;
        private bool boxed;
        private Point strokeStart;
        private Point strokeLast;
        private int strokeSeed;

        public KeyboardView()
        {
            Brush = new PaintBrush();
            ClipToBounds = true;
            IsVisibleChanged += delegate { UpdateAnimation(); };
            Unloaded += delegate { StopAnimation(); };
            Loaded += delegate { UpdateAnimation(); };
        }

        public PaintBrush Brush { get; set; }

        /// <summary>Lighting to show.</summary>
        public LightingState State
        {
            get { return state; }
            set
            {
                if (value.Effect != state.Effect) clock.Restart();
                state = value;
                CancelStroke();
                UpdateAnimation();
                UpdateHover(null);
                InvalidateVisual();
            }
        }

        /// <summary>New labels of the keys that do something else than usual, or null to show the lighting.</summary>
        public IDictionary<int, string> KeyLabels
        {
            get { return keyLabels; }
            set
            {
                keyLabels = value;
                CancelStroke();
                UpdateAnimation();
                UpdateHover(null);
                InvalidateVisual();
            }
        }

        /// <summary>Position of the chosen key, or -1.</summary>
        public int SelectedKey
        {
            get { return selectedKey; }
            set
            {
                selectedKey = value;
                InvalidateVisual();
            }
        }

        /// <summary>The user clicked a key while the picture shows what the keys do.</summary>
        public event Action<int> KeyClicked;
        /// <summary>The user finished painting. Holds the new color table.</summary>
        public event Action<Rgb[]> Painted;
        /// <summary>The user picked up the color of a key.</summary>
        public event Action<Rgb> ColorPicked;
        /// <summary>The user clicked a key while an effect is active, so it cannot be painted.</summary>
        public event Action PaintRefused;

        private bool CanPaint { get { return keyLabels == null && state.Effect == EffectId.Paint; } }

        // ---- Geometry ----

        private double Unit
        {
            get
            {
                return Math.Max(1, Math.Min(
                    ActualWidth / (KeyLayout.Width + 2 * Padding),
                    ActualHeight / (KeyLayout.Height + 2 * Padding)));
            }
        }

        private Point Origin
        {
            get { return new Point((ActualWidth - KeyLayout.Width * Unit) / 2, (ActualHeight - KeyLayout.Height * Unit) / 2); }
        }

        private Point ToKeys(Point pixel)
        {
            Point origin = Origin;
            return new Point((pixel.X - origin.X) / Unit, (pixel.Y - origin.Y) / Unit);
        }

        private Rect ToPixels(Rect keys)
        {
            Point origin = Origin;
            return new Rect(origin.X + keys.X * Unit, origin.Y + keys.Y * Unit, keys.Width * Unit, keys.Height * Unit);
        }

        /// <summary>Center of an LED in this element's coordinates.</summary>
        public Point PixelCenter(Led led)
        {
            Rect rect = ToPixels(led.Bounds);
            return new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        }

        // The light bar is thin, so it accepts clicks a bit above and below itself
        private static Rect HitArea(Led led)
        {
            return led.Group == KeyGroup.LightBar ? Rect.Inflate(led.Bounds, 0, BarReach) : led.Bounds;
        }

        private static Led HitTest(Point point)
        {
            foreach (Led led in KeyLayout.Leds)
            {
                Rect area = HitArea(led);
                if (point.X >= area.Left && point.X < area.Right && point.Y >= area.Top && point.Y < area.Bottom) return led;
            }
            return null;
        }

        // ---- Animation ----

        private void UpdateAnimation()
        {
            if (IsLoaded && IsVisible && keyLabels == null && EffectPreview.IsAnimated(state.Effect)) StartAnimation();
            else StopAnimation();
        }

        private void StartAnimation()
        {
            if (animating) return;
            animating = true;
            CompositionTarget.Rendering += OnFrame;
        }

        private void StopAnimation()
        {
            if (!animating) return;
            animating = false;
            CompositionTarget.Rendering -= OnFrame;
        }

        private void OnFrame(object sender, EventArgs e)
        {
            TimeSpan time = ((RenderingEventArgs)e).RenderingTime;
            if (time - lastFrame < FrameTime) return;
            lastFrame = time;
            InvalidateVisual();
        }

        // ---- Drawing ----

        protected override void OnRender(DrawingContext dc)
        {
            // Makes the whole area react to the mouse
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            double unit = Unit;
            if (unit < 4) return;

            Rect body = ToPixels(new Rect(-Padding, -Padding, KeyLayout.Width + 2 * Padding, KeyLayout.Height + 2 * Padding));
            body.Inflate(-1, -1);
            dc.DrawRoundedRectangle(BodyBrush, BodyPen, body, unit * 0.35, unit * 0.35);
            DrawWell(dc, new Rect(0, 0, 1, 1));
            DrawWell(dc, new Rect(2, 0, 4, 1));
            DrawWell(dc, new Rect(6.5, 0, 4, 1));
            DrawWell(dc, new Rect(11, 0, 4, 1));
            DrawWell(dc, new Rect(15.25, 0, 3, 1));
            DrawWell(dc, new Rect(0, 1.25, 15, 5));
            DrawWell(dc, new Rect(15.25, 1.25, 3, 2));
            DrawWell(dc, new Rect(16.25, 4.25, 1, 1));
            DrawWell(dc, new Rect(15.25, 5.25, 3, 1));
            DrawWell(dc, new Rect(18.5, 1.25, 4, 5));

            PrepareLegends(unit);
            if (keyLabels != null)
            {
                DrawKeyActions(dc, unit);
                return;
            }
            LightingState shown = state;
            if (strokeKeys != null)
            {
                shown = state.Clone();
                strokeKeys.CopyTo(shown.Keys, 0);
            }

            double time = clock.Elapsed.TotalSeconds;
            var colors = new Rgb[KeyLayout.TableSize];
            foreach (Led led in KeyLayout.Leds) colors[led.Index] = EffectPreview.ColorOf(shown, led, time);

            // All glows first, so that no key is dimmed by its neighbor's glow
            foreach (Led led in KeyLayout.Leds) DrawGlow(dc, led, colors[led.Index], unit);
            foreach (Led led in KeyLayout.Leds)
            {
                if (led.Group == KeyGroup.LightBar) DrawBarLed(dc, led, colors[led.Index]);
                else DrawKey(dc, led, colors[led.Index], unit);
            }

            if (hover != null && CanPaint && stroke == StrokeKind.None)
            {
                Rect rect = hover.Group == KeyGroup.LightBar ? ToPixels(hover.Bounds) : KeyRect(hover, unit);
                dc.DrawRoundedRectangle(null, HoverPen, rect, unit * 0.11, unit * 0.11);
            }
            if (stroke != StrokeKind.None && boxed) dc.DrawRectangle(BoxBrush, BoxPen, ToPixels(new Rect(strokeStart, strokeLast)));
        }

        private void DrawKeyActions(DrawingContext dc, double unit)
        {
            foreach (Led led in KeyLayout.Leds)
            {
                string label;
                if (led.Group == KeyGroup.LightBar) DrawBarLed(dc, led, Rgb.Black);
                else if (keyLabels.TryGetValue(led.Index, out label)) DrawKey(dc, led, ChangedKey, unit, NewLegend(label, led, unit));
                else DrawKey(dc, led, Rgb.Black, unit);
            }
            Led selected = KeyLayout.Find(selectedKey);
            foreach (Led led in new[] { selected, hover })
            {
                if (led != null) dc.DrawRoundedRectangle(null, led == selected ? HoverPen : BoxPen, KeyRect(led, unit), unit * 0.11, unit * 0.11);
            }
        }

        private void DrawWell(DrawingContext dc, Rect keys)
        {
            keys.Inflate(0.07, 0.07);
            dc.DrawRoundedRectangle(WellBrush, null, ToPixels(keys), Unit * 0.14, Unit * 0.14);
        }

        private Rect KeyRect(Led led, double unit)
        {
            Rect rect = ToPixels(led.Bounds);
            rect.Inflate(-unit * KeyGap, -unit * KeyGap);
            return rect;
        }

        private void DrawGlow(DrawingContext dc, Led led, Rgb color, double unit)
        {
            if (color.IsBlack) return;
            byte strength = Math.Max(color.R, Math.Max(color.G, color.B));
            Rect rect = ToPixels(led.Bounds);

            if (led.Group == KeyGroup.LightBar)
            {
                // Fades out above and below, so that neighbors blend into one strip
                Color solid = Color.FromArgb((byte)(strength / 2), color.R, color.G, color.B);
                Color clear = Color.FromArgb(0, color.R, color.G, color.B);
                rect.Inflate(0, unit * 0.22);
                var stops = new GradientStopCollection { new GradientStop(clear, 0), new GradientStop(solid, 0.3), new GradientStop(solid, 0.7), new GradientStop(clear, 1) };
                dc.DrawRectangle(Frozen(new LinearGradientBrush(stops, 90)), null, rect);
                return;
            }

            for (int ring = 1; ring <= 2; ring++)
            {
                Rect halo = Rect.Inflate(rect, unit * 0.06 * ring, unit * 0.06 * ring);
                double radius = unit * (0.14 + 0.05 * ring);
                dc.DrawRoundedRectangle(Frozen(new SolidColorBrush(Color.FromArgb((byte)(strength / (3 * ring)), color.R, color.G, color.B))), null, halo, radius, radius);
            }
        }

        private void DrawBarLed(DrawingContext dc, Led led, Rgb color)
        {
            Rect rect = ToPixels(led.Bounds);
            dc.DrawRectangle(Frozen(new SolidColorBrush(color.IsBlack ? OffKey : ToColor(color))), null, rect);
        }

        private void DrawKey(DrawingContext dc, Led led, Rgb rgb, double unit, FormattedText legend = null)
        {
            // Dim colors fade into the look of an unlit key instead of turning into black holes
            double light = Math.Max(rgb.R, Math.Max(rgb.G, rgb.B)) / 255.0;
            Color face = Color.FromRgb(
                Blend(OffKey.R, rgb.R, light), Blend(OffKey.G, rgb.G, light), Blend(OffKey.B, rgb.B, light));

            Rect rect = KeyRect(led, unit);
            double radius = unit * 0.11;
            dc.DrawRoundedRectangle(Frozen(new SolidColorBrush(Shade(face, 0.55))), null, rect, radius, radius);

            // The cap sits a little higher than its skirt
            var cap = new Rect(rect.X + unit * 0.06, rect.Y + unit * 0.025, rect.Width - unit * 0.12, rect.Height - unit * 0.13);
            dc.DrawRoundedRectangle(Frozen(new LinearGradientBrush(face, Shade(face, 0.86), 90)), null, cap, radius * 0.85, radius * 0.85);

            if (legend == null && !legends.TryGetValue(led.Index, out legend)) return;
            double luma = (0.299 * face.R + 0.587 * face.G + 0.114 * face.B) / 255;
            legend.SetForegroundBrush(light < 0.15 ? OffLegend : luma > 0.5 ? DarkLegend : LightLegend);
            dc.DrawText(legend, new Point(cap.X + (cap.Width - legend.Width) / 2, cap.Y + (cap.Height - legend.Height) / 2));
        }

        private void PrepareLegends(double unit)
        {
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (unit == legendUnit && dpi == legendDpi) return;
            legendUnit = unit;
            legendDpi = dpi;
            legends.Clear();

            foreach (Led led in KeyLayout.Leds)
            {
                if (led.Label.Length == 0) continue;
                legends[led.Index] = NewLegend(led.Label, led, unit);
            }
        }

        private FormattedText NewLegend(string label, Led led, double unit)
        {
            double size = unit * (label.Length == 1 ? 0.34 : label.Length <= 3 ? 0.27 : 0.235);
            var text = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LegendFace, size, OffLegend, legendDpi);
            double room = (led.Bounds.Width - 0.24) * unit;
            if (text.Width > room) text.SetFontSize(size * room / text.Width);
            if (label.IndexOf('\n') >= 0)
            {
                // Centers the lines below each other
                text.MaxTextWidth = text.Width + 1;
                text.TextAlignment = TextAlignment.Center;
            }
            return text;
        }

        // ---- Painting ----

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            bool left = e.ChangedButton == MouseButton.Left;
            if (stroke != StrokeKind.None || (!left && e.ChangedButton != MouseButton.Right)) return;

            // Finishes typing in a text box, so that its color counts and the shortcuts work again
            Keyboard.ClearFocus();

            Point point = ToKeys(e.GetPosition(this));
            Led led = HitTest(point);
            e.Handled = true;

            if (keyLabels != null)
            {
                if (left && KeySetup.CanAssign(led) && KeyClicked != null) KeyClicked(led.Index);
                return;
            }
            if (!CanPaint)
            {
                if (led != null && PaintRefused != null) PaintRefused();
                return;
            }
            if (left && (Keyboard.Modifiers & ModifierKeys.Alt) != 0)
            {
                if (led != null && ColorPicked != null) ColorPicked(state.Keys[led.Index]);
                return;
            }

            BeginStroke(point, !left, (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
            CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point point = ToKeys(e.GetPosition(this));
            if (stroke != StrokeKind.None) ContinueStroke(point);
            else
            {
                Led led = HitTest(point);
                UpdateHover(CanPaint || (keyLabels != null && KeySetup.CanAssign(led)) ? led : null);
            }
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            base.OnMouseUp(e);
            if (stroke == StrokeKind.None) return;
            if (e.ChangedButton != (stroke == StrokeKind.TurnOff ? MouseButton.Right : MouseButton.Left)) return;
            e.Handled = true;
            EndStroke();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            UpdateHover(null);
        }

        // Another window took the mouse in the middle of a stroke
        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            CancelStroke();
        }

        /// <summary>Starts a stroke at a point in key widths.</summary>
        public void BeginStroke(Point point, bool turnOff, bool box)
        {
            stroke = turnOff ? StrokeKind.TurnOff : StrokeKind.Paint;
            boxed = box;
            strokeStart = strokeLast = point;
            strokeSeed = Environment.TickCount;
            touched.Clear();
            ContinueStroke(point);
        }

        public void ContinueStroke(Point point)
        {
            int before = touched.Count;
            if (boxed)
            {
                touched.Clear();
                var box = new Rect(strokeStart, point);
                foreach (Led led in KeyLayout.Leds)
                {
                    if (box.IntersectsWith(led.Bounds)) touched.Add(led.Index);
                }
            }
            else
            {
                // Fills in the path, because a fast mouse jumps over keys
                Vector path = point - strokeLast;
                int steps = Math.Max(1, (int)Math.Ceiling(path.Length / 0.2));
                for (int i = 1; i <= steps; i++)
                {
                    Led led = HitTest(strokeLast + path * ((double)i / steps));
                    if (led != null) touched.Add(led.Index);
                }
            }
            strokeLast = point;

            if (boxed || touched.Count != before)
            {
                strokeKeys = (Rgb[])state.Keys.Clone();
                if (stroke == StrokeKind.TurnOff)
                {
                    foreach (int index in touched) strokeKeys[index] = Rgb.Black;
                }
                else
                {
                    Brush.Apply(strokeKeys, touched, strokeSeed);
                }
            }
            InvalidateVisual();
        }

        public void EndStroke()
        {
            Rgb[] result = strokeKeys;
            CancelStroke();
            if (result != null && Painted != null) Painted(result);
        }

        /// <summary>Drops the stroke in progress. Returns false if there is none.</summary>
        public bool CancelStroke()
        {
            if (stroke == StrokeKind.None) return false;
            stroke = StrokeKind.None;
            strokeKeys = null;
            if (IsMouseCaptured) ReleaseMouseCapture();
            InvalidateVisual();
            return true;
        }

        private void UpdateHover(Led led)
        {
            Cursor = CanPaint ? Cursors.Cross : led != null ? Cursors.Hand : null;
            if (led == hover) return;
            hover = led;
            InvalidateVisual();
        }

        // ---- Colors ----

        private static Color Hex(int rgb) { return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }
        private static Color ToColor(Rgb c) { return Color.FromRgb(c.R, c.G, c.B); }
        private static byte Blend(byte from, byte to, double t) { return (byte)(from + (to - from) * t); }
        private static Color Shade(Color c, double f) { return Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f)); }

        private static Brush Frozen(Brush brush)
        {
            brush.Freeze();
            return brush;
        }

        private static Pen FrozenPen(Color color, double width)
        {
            var pen = new Pen(new SolidColorBrush(color), width);
            pen.Freeze();
            return pen;
        }
    }
}
