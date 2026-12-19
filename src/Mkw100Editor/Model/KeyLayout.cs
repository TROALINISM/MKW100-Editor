using System;
using System.Collections.Generic;
using System.Windows;

namespace Mkw100Editor.Model
{
    public enum KeyGroup
    {
        Other,
        Wasd,
        Arrows,
        Function,
        Numbers,
        Numpad,
        LightBar
    }

    /// <summary>One light on the keyboard: a key or a segment of the front light bar.</summary>
    public sealed class Led
    {
        /// <summary>Position in the keyboard's color table.</summary>
        public readonly int Index;
        public readonly string Label;
        /// <summary>Place on the keyboard, in key widths.</summary>
        public readonly Rect Bounds;
        public readonly Point Center;
        public readonly KeyGroup Group;

        public Led(int index, string label, Rect bounds, KeyGroup group)
        {
            Index = index;
            Label = label;
            Bounds = bounds;
            Center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            Group = group;
        }
    }

    /// <summary>
    /// Physical layout and color table positions of the Alloy MKW100 (US, 104 keys + 15 bar LEDs).
    /// The index map comes from MKW100 Studio (MIT).
    /// </summary>
    public static class KeyLayout
    {
        /// <summary>Number of entries in the color table. Some entries have no LED.</summary>
        public const int TableSize = 144;

        public const double Width = 22.5;
        public const double Height = 7.1;

        public static readonly IList<Led> Leds = Build().AsReadOnly();

        private static readonly Led[] ByIndex = BuildIndex();

        /// <summary>Returns null when the table entry has no LED.</summary>
        public static Led Find(int index)
        {
            return index >= 0 && index < TableSize ? ByIndex[index] : null;
        }

        /// <summary>Table positions of a group; null means every LED.</summary>
        public static IEnumerable<int> Indices(KeyGroup? group)
        {
            foreach (Led led in Leds)
            {
                if (group == null || led.Group == group.Value) yield return led.Index;
            }
        }

        private static Led[] BuildIndex()
        {
            var map = new Led[TableSize];
            foreach (Led led in Leds) map[led.Index] = led;
            return map;
        }

        private static List<Led> Build()
        {
            var leds = new List<Led>();

            Action<int, string, double, double, double, double, KeyGroup> key =
                (index, label, x, y, w, h, group) => leds.Add(new Led(index, label, new Rect(x, y, w, h), group));

            // A run of keys with equal width and consecutive table positions
            Action<int, string, double, double, double, KeyGroup> run = (first, labels, x, y, w, group) =>
            {
                string[] names = labels.Split(' ');
                for (int i = 0; i < names.Length; i++) key(first + i, names[i], x + i * w, y, w, 1, group);
            };

            run(1, "Esc", 0, 0, 1, KeyGroup.Other);
            run(2, "F1 F2 F3 F4", 2, 0, 1, KeyGroup.Function);
            run(6, "F5 F6 F7 F8", 6.5, 0, 1, KeyGroup.Function);
            run(10, "F9 F10 F11 F12", 11, 0, 1, KeyGroup.Function);
            run(112, "PrtSc ScrLk", 15.25, 0, 1, KeyGroup.Other);
            run(115, "Pause", 17.25, 0, 1, KeyGroup.Other);

            run(19, "`", 0, 1.25, 1, KeyGroup.Other);
            run(20, "1 2 3 4 5 6 7 8 9 0", 1, 1.25, 1, KeyGroup.Numbers);
            run(30, "- =", 11, 1.25, 1, KeyGroup.Other);
            run(103, "Backspace", 13, 1.25, 2, KeyGroup.Other);
            run(116, "Ins Home PgUp", 15.25, 1.25, 1, KeyGroup.Other);
            run(32, "Num / *", 18.5, 1.25, 1, KeyGroup.Numpad);
            run(122, "-", 21.5, 1.25, 1, KeyGroup.Numpad);

            run(37, "Tab", 0, 2.25, 1.5, KeyGroup.Other);
            run(38, "Q", 1.5, 2.25, 1, KeyGroup.Other);
            run(39, "W", 2.5, 2.25, 1, KeyGroup.Wasd);
            run(40, "E R T Y U I O P [ ]", 3.5, 2.25, 1, KeyGroup.Other);
            run(67, "\\", 13.5, 2.25, 1.5, KeyGroup.Other);
            run(119, "Del End PgDn", 15.25, 2.25, 1, KeyGroup.Other);
            run(50, "7 8 9", 18.5, 2.25, 1, KeyGroup.Numpad);
            key(123, "+", 21.5, 2.25, 1, 2, KeyGroup.Numpad);

            run(55, "Caps", 0, 3.25, 1.75, KeyGroup.Other);
            run(56, "A S D", 1.75, 3.25, 1, KeyGroup.Wasd);
            run(59, "F G H J K L ; '", 4.75, 3.25, 1, KeyGroup.Other);
            run(85, "Enter", 12.75, 3.25, 2.25, KeyGroup.Other);
            run(68, "4 5 6", 18.5, 3.25, 1, KeyGroup.Numpad);

            run(73, "Shift", 0, 4.25, 2.25, KeyGroup.Other);
            run(74, "Z X C V B N M , . /", 2.25, 4.25, 1, KeyGroup.Other);
            run(84, "Shift", 12.25, 4.25, 2.75, KeyGroup.Other);
            run(101, "\u2191", 16.25, 4.25, 1, KeyGroup.Arrows);
            run(140, "1 2 3", 18.5, 4.25, 1, KeyGroup.Numpad);
            key(106, "Enter", 21.5, 4.25, 1, 2, KeyGroup.Numpad);

            run(91, "Ctrl Win Alt", 0, 5.25, 1.25, KeyGroup.Other);
            key(94, "", 3.75, 5.25, 6.25, 1, KeyGroup.Other);
            run(95, "Alt Fn Menu Ctrl", 10, 5.25, 1.25, KeyGroup.Other);
            run(99, "\u2190 \u2193", 15.25, 5.25, 1, KeyGroup.Arrows);
            run(102, "\u2192", 17.25, 5.25, 1, KeyGroup.Arrows);
            key(104, "0", 18.5, 5.25, 2, 1, KeyGroup.Numpad);
            key(105, ".", 20.5, 5.25, 1, 1, KeyGroup.Numpad);

            // Left to right, as the LEDs sit on the real bar
            int[] bar = { 0, 18, 36, 54, 17, 72, 90, 108, 126, 35, 53, 71, 89, 107, 125 };
            for (int i = 0; i < bar.Length; i++) key(bar[i], "", 5 + i * 0.82, 6.7, 0.82, 0.4, KeyGroup.LightBar);

            return leds;
        }
    }
}
