using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Mkw100Editor.Model
{
    public enum FillStyle
    {
        Solid,
        Gradient,
        Rainbow,
        Stripes,
        Checker,
        Random
    }

    public enum FillShape
    {
        Right,
        Down,
        DiagonalDown,
        DiagonalUp,
        Radial
    }

    /// <summary>What painting puts on the keys. Patterns spread over the painted keys, not the whole keyboard.</summary>
    public sealed class PaintBrush
    {
        // The rainbow stops short of the end so that it does not return to its first color
        private const double RainbowSpan = 0.85;
        private const int StripeCount = 6;

        public FillStyle Style = FillStyle.Solid;
        public FillShape Shape = FillShape.Right;
        public Rgb First = new Rgb(0xFF, 0x00, 0x00);
        public Rgb Second = new Rgb(0x00, 0x78, 0xFF);

        /// <summary>Number of colors the user picks for this style.</summary>
        public int ColorCount
        {
            get
            {
                switch (Style)
                {
                    case FillStyle.Solid: return 1;
                    case FillStyle.Rainbow:
                    case FillStyle.Random: return 0;
                    default: return 2;
                }
            }
        }

        public bool HasShape
        {
            get { return Style == FillStyle.Gradient || Style == FillStyle.Rainbow || Style == FillStyle.Stripes; }
        }

        /// <summary>
        /// Paints the given table positions. The seed keeps random colors steady while one stroke grows.
        /// </summary>
        public void Apply(Rgb[] table, IEnumerable<int> indices, int seed)
        {
            List<Led> leds = indices.Select(KeyLayout.Find).Where(led => led != null).ToList();
            if (leds.Count == 0) return;

            double left = leds.Min(l => l.Center.X), right = leds.Max(l => l.Center.X);
            double top = leds.Min(l => l.Center.Y), bottom = leds.Max(l => l.Center.Y);
            var area = new Rect(new Point(left, top), new Point(right, bottom));

            foreach (Led led in leds) table[led.Index] = ColorAt(led, area, seed);
        }

        private Rgb ColorAt(Led led, Rect area, int seed)
        {
            switch (Style)
            {
                case FillStyle.Gradient:
                    return Rgb.Mix(First, Second, Position(led.Center, area));
                case FillStyle.Rainbow:
                    return Rgb.FromHsv(Position(led.Center, area) * RainbowSpan, 1, 1);
                case FillStyle.Stripes:
                    int stripe = Math.Min(StripeCount - 1, (int)(Position(led.Center, area) * StripeCount));
                    return stripe % 2 == 0 ? First : Second;
                case FillStyle.Checker:
                    int cell = (int)Math.Floor(led.Center.X) + (int)Math.Floor(led.Center.Y);
                    return cell % 2 == 0 ? First : Second;
                case FillStyle.Random:
                    return Rgb.FromHsv(new Random(unchecked(seed * 397 ^ led.Index * 7919)).NextDouble(), 1, 1);
                default:
                    return First;
            }
        }

        /// <summary>How far a point is along the shape, from 0 to 1.</summary>
        private double Position(Point point, Rect area)
        {
            double x = area.Width > 0 ? (point.X - area.X) / area.Width : 0;
            double y = area.Height > 0 ? (point.Y - area.Y) / area.Height : 0;

            switch (Shape)
            {
                case FillShape.Down: return y;
                case FillShape.DiagonalDown: return (x + y) / 2;
                case FillShape.DiagonalUp: return (x + 1 - y) / 2;
                case FillShape.Radial:
                    double reach = Math.Sqrt(area.Width * area.Width + area.Height * area.Height) / 2;
                    if (reach <= 0) return 0;
                    double dx = point.X - (area.X + area.Width / 2);
                    double dy = point.Y - (area.Y + area.Height / 2);
                    return Math.Min(1, Math.Sqrt(dx * dx + dy * dy) / reach);
                default: return x;
            }
        }
    }
}
