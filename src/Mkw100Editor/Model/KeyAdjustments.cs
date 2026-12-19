using System;
using System.Collections.Generic;
using System.Linq;

namespace Mkw100Editor.Model
{
    /// <summary>Changes to the painted keys as a whole.</summary>
    public static class KeyAdjustments
    {
        public static void Brighter(Rgb[] keys) { Map(keys, c => c.Scale(1.25)); }
        public static void Darker(Rgb[] keys) { Map(keys, c => c.Scale(0.8)); }
        public static void Invert(Rgb[] keys) { Map(keys, c => c.Invert()); }
        public static void Clear(Rgb[] keys) { Map(keys, c => Rgb.Black); }

        /// <summary>Flips left and right. Each key takes the color of the key nearest to its mirror image.</summary>
        public static void Mirror(Rgb[] keys)
        {
            var before = (Rgb[])keys.Clone();

            // The bar is not centered on the keyboard, so it mirrors by itself
            foreach (var part in KeyLayout.Leds.GroupBy(led => led.Group == KeyGroup.LightBar))
            {
                List<Led> leds = part.ToList();
                double axis = leds.Min(l => l.Bounds.Left) + leds.Max(l => l.Bounds.Right);
                foreach (Led led in leds)
                {
                    double x = axis - led.Center.X, y = led.Center.Y;
                    Led nearest = leds.OrderBy(l => Square(l.Center.X - x) + Square(l.Center.Y - y)).First();
                    keys[led.Index] = before[nearest.Index];
                }
            }
        }

        public static void Shuffle(Rgb[] keys, Random random)
        {
            List<int> indices = KeyLayout.Indices(null).ToList();
            for (int i = indices.Count - 1; i > 0; i--)
            {
                int a = indices[i], b = indices[random.Next(i + 1)];
                Rgb swap = keys[a];
                keys[a] = keys[b];
                keys[b] = swap;
            }
        }

        private static void Map(Rgb[] keys, Func<Rgb, Rgb> change)
        {
            foreach (int index in KeyLayout.Indices(null)) keys[index] = change(keys[index]);
        }

        private static double Square(double value) { return value * value; }
    }
}
