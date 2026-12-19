using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Mkw100Editor.Model;

namespace Mkw100Editor.Controls
{
    /// <summary>Picks one color: ready-made swatches, a shade square with a hue bar, or a color code.</summary>
    public partial class ColorPicker : UserControl
    {
        private static readonly string[] Palette =
        {
            "Red #FF0000", "Orange #FF6A00", "Yellow #FFD400", "Lime #7CFF00", "Green #00FF40", "White #FFFFFF",
            "Cyan #00FFE0", "Sky #00A2FF", "Blue #0030FF", "Purple #8000FF", "Pink #FF00A0", "Off #000000"
        };

        // Kept apart from the color, because black and gray do not have a hue of their own
        private double hue;
        private double saturation = 1;
        private double value = 1;
        private Rgb color = new Rgb(255, 0, 0);

        /// <summary>The user chose a color.</summary>
        public event EventHandler ColorPicked;

        public ColorPicker()
        {
            InitializeComponent();

            foreach (string entry in Palette)
            {
                string[] parts = entry.Split(' ');
                Rgb preset;
                Rgb.TryParse(parts[1], out preset);
                var button = new Button
                {
                    Style = (Style)FindResource("Swatch"),
                    Background = BrushOf(preset),
                    ToolTip = parts[0]
                };
                AutomationProperties.SetName(button, parts[0]);
                button.Click += delegate { Pick(preset); };
                Swatches.Children.Add(button);
            }

            Track(Shade, point =>
            {
                saturation = point.X / Shade.ActualWidth;
                value = 1 - point.Y / Shade.ActualHeight;
            });
            Track(Hue, point => hue = Math.Min(0.9999, point.Y / Hue.ActualHeight));

            Hex.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                CommitHex();
                Hex.SelectAll();
                e.Handled = true;
            };
            Hex.LostKeyboardFocus += delegate { CommitHex(); };
            Loaded += delegate { ShowColor(); };
            SizeChanged += delegate { ShowColor(); };
        }

        /// <summary>Setting it does not raise <see cref="ColorPicked"/>.</summary>
        public Rgb Color
        {
            get { return color; }
            set
            {
                if (value != color) TakeHsv(value);
                color = value;
                ShowColor();
            }
        }

        private void TakeHsv(Rgb from)
        {
            double h, s, v;
            from.ToHsv(out h, out s, out v);
            if (s > 0) hue = h;
            if (v > 0) saturation = s;
            value = v;
        }

        private void Pick(Rgb picked)
        {
            Color = picked;
            RaisePicked();
        }

        private void CommitHex()
        {
            Rgb typed;
            if (Rgb.TryParse(Hex.Text, out typed) && typed != color) Pick(typed);
            else ShowColor();
        }

        // Runs the action while the mouse is down on an element, also outside its edges
        private void Track(FrameworkElement element, Action<Point> move)
        {
            Action<MouseEventArgs> update = e =>
            {
                Point point = e.GetPosition(element);
                move(new Point(
                    Math.Max(0, Math.Min(element.ActualWidth, point.X)),
                    Math.Max(0, Math.Min(element.ActualHeight, point.Y))));
                color = Rgb.FromHsv(hue, saturation, value);
                ShowColor();
                RaisePicked();
            };
            element.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                element.CaptureMouse();
                update(e);
                e.Handled = true;
            };
            element.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (element.IsMouseCaptured) update(e);
            };
            element.MouseLeftButtonUp += delegate { element.ReleaseMouseCapture(); };
        }

        private void ShowColor()
        {
            ShadeHue.Background = BrushOf(Rgb.FromHsv(hue, 1, 1));
            Canvas.SetLeft(ShadeMark, saturation * Shade.ActualWidth);
            Canvas.SetTop(ShadeMark, (1 - value) * Shade.ActualHeight);
            Canvas.SetTop(HueMark, hue * Hue.ActualHeight);
            Hex.Text = color.ToHex();
        }

        private void RaisePicked()
        {
            EventHandler handler = ColorPicked;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public static SolidColorBrush BrushOf(Rgb rgb)
        {
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(rgb.R, rgb.G, rgb.B));
            brush.Freeze();
            return brush;
        }
    }
}
