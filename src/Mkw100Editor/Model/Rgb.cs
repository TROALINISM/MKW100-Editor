using System;
using System.Globalization;

namespace Mkw100Editor.Model
{
    /// <summary>One LED color, exactly as the keyboard receives it.</summary>
    public struct Rgb : IEquatable<Rgb>
    {
        public static readonly Rgb Black = new Rgb(0, 0, 0);

        public readonly byte R;
        public readonly byte G;
        public readonly byte B;

        public Rgb(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public bool IsBlack { get { return R == 0 && G == 0 && B == 0; } }

        /// <summary>Perceived lightness from 0 to 1. Used to pick a readable legend color.</summary>
        public double Luma { get { return (0.299 * R + 0.587 * G + 0.114 * B) / 255.0; } }

        public string ToHex()
        {
            return "#" + R.ToString("X2") + G.ToString("X2") + B.ToString("X2");
        }

        /// <summary>Accepts "#RRGGBB", "RRGGBB", "#RGB" and "r,g,b" (the old program's format).</summary>
        public static bool TryParse(string text, out Rgb color)
        {
            color = Black;
            if (text == null) return false;
            text = text.Trim();

            if (text.IndexOf(',') >= 0)
            {
                string[] parts = text.Split(',');
                byte r, g, b;
                if (parts.Length != 3 || !TryByte(parts[0], out r) || !TryByte(parts[1], out g) || !TryByte(parts[2], out b))
                    return false;
                color = new Rgb(r, g, b);
                return true;
            }

            if (text.StartsWith("#", StringComparison.Ordinal)) text = text.Substring(1);
            if (text.Length == 3)
                text = new string(new[] { text[0], text[0], text[1], text[1], text[2], text[2] });
            if (text.Length != 6) return false;

            int value;
            if (!int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value)) return false;
            color = new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
            return true;
        }

        private static bool TryByte(string text, out byte value)
        {
            return byte.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        public static Rgb Mix(Rgb from, Rgb to, double t)
        {
            t = Clamp01(t);
            return new Rgb(
                ToByte(from.R + t * (to.R - from.R)),
                ToByte(from.G + t * (to.G - from.G)),
                ToByte(from.B + t * (to.B - from.B)));
        }

        public Rgb Scale(double factor)
        {
            return new Rgb(ToByte(R * factor), ToByte(G * factor), ToByte(B * factor));
        }

        public Rgb Invert()
        {
            return new Rgb((byte)(255 - R), (byte)(255 - G), (byte)(255 - B));
        }

        /// <summary>All arguments are 0 to 1. The hue wraps around.</summary>
        public static Rgb FromHsv(double h, double s, double v)
        {
            h = (h - Math.Floor(h)) * 6;
            s = Clamp01(s);
            v = Clamp01(v);

            int sector = (int)h;
            double f = h - sector;
            double p = v * (1 - s);
            double q = v * (1 - f * s);
            double t = v * (1 - (1 - f) * s);

            double r, g, b;
            switch (sector % 6)
            {
                case 0: r = v; g = t; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = t; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = t; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }
            return new Rgb(ToByte(r * 255), ToByte(g * 255), ToByte(b * 255));
        }

        public void ToHsv(out double h, out double s, out double v)
        {
            double r = R / 255.0, g = G / 255.0, b = B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double delta = max - Math.Min(r, Math.Min(g, b));

            v = max;
            s = max > 0 ? delta / max : 0;
            h = 0;
            if (delta <= 0) return;

            if (max == r) h = (g - b) / delta;
            else if (max == g) h = 2 + (b - r) / delta;
            else h = 4 + (r - g) / delta;
            h /= 6;
            if (h < 0) h += 1;
        }

        private static double Clamp01(double value)
        {
            return Math.Max(0, Math.Min(1, value));
        }

        private static byte ToByte(double value)
        {
            return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(value)));
        }

        public bool Equals(Rgb other) { return R == other.R && G == other.G && B == other.B; }
        public override bool Equals(object obj) { return obj is Rgb && Equals((Rgb)obj); }
        public override int GetHashCode() { return (R << 16) | (G << 8) | B; }
        public override string ToString() { return ToHex(); }
        public static bool operator ==(Rgb a, Rgb b) { return a.Equals(b); }
        public static bool operator !=(Rgb a, Rgb b) { return !a.Equals(b); }
    }
}
