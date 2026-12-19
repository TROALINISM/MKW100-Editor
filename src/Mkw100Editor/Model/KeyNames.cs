using System;
using System.Collections.Generic;
using System.Linq;

namespace Mkw100Editor.Model
{
    /// <summary>Something that can be put on a key, with a name for lists and a short one for the keyboard picture.</summary>
    public sealed class NamedCode
    {
        public readonly int Code;
        public readonly string Name;
        public readonly string Short;

        public NamedCode(int code, string name, string shortName)
        {
            Code = code;
            Name = name;
            Short = shortName;
        }
    }

    /// <summary>A shortcut that many people want on a key.</summary>
    public sealed class Shortcut
    {
        public readonly string Name;
        public readonly KeyModifiers Modifiers;
        public readonly int Code;

        public Shortcut(string name, KeyModifiers modifiers, int code)
        {
            Name = name;
            Modifiers = modifiers;
            Code = code;
        }
    }

    /// <summary>Names and numbers of keys, mouse buttons and media controls.</summary>
    public static class KeyNames
    {
        private const int FirstModifier = 0xE0;

        /// <summary>The high byte is the kind (1 button, 2 double click, 3 wheel), the low byte the button or step.</summary>
        public static readonly IList<NamedCode> Mouse = new[]
        {
            new NamedCode(0x0101, "Left button", "LMB"),
            new NamedCode(0x0102, "Right button", "RMB"),
            new NamedCode(0x0104, "Middle button", "MMB"),
            new NamedCode(0x0201, "Double click", "2\u00D7LMB"),
            new NamedCode(0x0108, "Back button", "M4"),
            new NamedCode(0x0110, "Forward button", "M5"),
            new NamedCode(0x0301, "Wheel up", "Whl\u2191"),
            new NamedCode(0x03FF, "Wheel down", "Whl\u2193")
        };

        /// <summary>USB HID consumer controls.</summary>
        public static readonly IList<NamedCode> Media = new[]
        {
            new NamedCode(0x00EA, "Volume down", "Vol\u2212"),
            new NamedCode(0x00E9, "Volume up", "Vol+"),
            new NamedCode(0x00E2, "Mute", "Mute"),
            new NamedCode(0x00CD, "Play or pause", "Play"),
            new NamedCode(0x00B6, "Previous", "Prev"),
            new NamedCode(0x00B5, "Next", "Next"),
            new NamedCode(0x00B7, "Stop", "Stop"),
            new NamedCode(0x0192, "Calculator", "Calc"),
            new NamedCode(0x018A, "Mail", "Mail"),
            new NamedCode(0x0194, "My computer", "PC"),
            new NamedCode(0x0223, "Web browser", "Web"),
            new NamedCode(0x0221, "Web search", "Find"),
            new NamedCode(0x0224, "Web back", "Back"),
            new NamedCode(0x0225, "Web forward", "Fwd"),
            new NamedCode(0x022A, "Favorites", "Fav")
        };

        public static readonly IList<Shortcut> Shortcuts = new[]
        {
            new Shortcut("Copy", KeyModifiers.LeftCtrl, 0x06),
            new Shortcut("Paste", KeyModifiers.LeftCtrl, 0x19),
            new Shortcut("Cut", KeyModifiers.LeftCtrl, 0x1B),
            new Shortcut("Undo", KeyModifiers.LeftCtrl, 0x1D),
            new Shortcut("Switch app", KeyModifiers.LeftAlt, 0x2B),
            new Shortcut("Close app", KeyModifiers.LeftAlt, 0x3D),
            new Shortcut("Show desktop", KeyModifiers.LeftWin, 0x07),
            new Shortcut("Task Manager", KeyModifiers.LeftCtrl | KeyModifiers.LeftShift, 0x29),
            new Shortcut("Screenshot", KeyModifiers.LeftWin | KeyModifiers.LeftShift, 0x16)
        };

        private static readonly Dictionary<int, string> Keys = BuildKeys();
        private static readonly Dictionary<int, int> ScanCodes = BuildScanCodes();

        private static Dictionary<int, string> BuildKeys()
        {
            var keys = new Dictionary<int, string>();
            Action<int, string> run = (first, names) =>
            {
                foreach (string name in names.Split(' ')) keys.Add(first++, name);
            };
            run(0x04, "A B C D E F G H I J K L M N O P Q R S T U V W X Y Z");
            run(0x1E, "1 2 3 4 5 6 7 8 9 0");
            run(0x28, "Enter Esc Backspace Tab Space - = [ ] \\");
            run(0x33, "; ' ` , . / Caps F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12");
            run(0x46, "PrtSc ScrLk Pause Ins Home PgUp Del End PgDn \u2192 \u2190 \u2193 \u2191 NumLk Num/ Num* Num- Num+ NumEnter");
            run(0x59, "Num1 Num2 Num3 Num4 Num5 Num6 Num7 Num8 Num9 Num0 Num. \\ Menu");
            run(FirstModifier, "Ctrl Shift Alt Win RCtrl RShift RAlt RWin");
            return keys;
        }

        // What Windows calls a key by its place (scan code set 1), to the USB HID number of the same key
        private static Dictionary<int, int> BuildScanCodes()
        {
            var codes = new Dictionary<int, int>();
            Action<int, string> run = (first, hex) =>
            {
                foreach (string code in hex.Split(' ')) codes.Add(first++, Convert.ToInt32(code, 16));
            };
            run(0x01, "29 1E 1F 20 21 22 23 24 25 26 27 2D 2E 2A 2B");
            run(0x10, "14 1A 08 15 17 1C 18 0C 12 13 2F 30 28 E0");
            run(0x1E, "04 16 07 09 0A 0B 0D 0E 0F 33 34 35 E1 31");
            run(0x2C, "1D 1B 06 19 05 11 10 36 37 38 E5 55 E2 2C 39");
            run(0x3B, "3A 3B 3C 3D 3E 3F 40 41 42 43 48 47");
            run(0x47, "5F 60 61 56 5C 5D 5E 57 59 5A 5B 62 63");
            run(0x56, "64 44 45");
            const int Extended = 0x100;
            run(Extended | 0x1C, "58 E4");
            run(Extended | 0x35, "54 E5 46 E6");
            run(Extended | 0x45, "53 48 4A 52 4B");
            run(Extended | 0x4B, "50");
            run(Extended | 0x4D, "4F");
            run(Extended | 0x4F, "4D 51 4E 49 4C");
            run(Extended | 0x5B, "E3 E7 65");
            return codes;
        }

        /// <summary>USB HID number of a key from its Windows scan code, or 0 if it is unknown.</summary>
        public static int FromScanCode(int scanCode, bool extended)
        {
            int code;
            return ScanCodes.TryGetValue(scanCode | (extended ? 0x100 : 0), out code) ? code : 0;
        }

        public static bool IsKey(int code) { return Keys.ContainsKey(code); }

        public static KeyModifiers ModifierOf(int code)
        {
            return code >= FirstModifier && code < FirstModifier + 8 ? (KeyModifiers)(1 << (code - FirstModifier)) : KeyModifiers.None;
        }

        public static string OfKey(int code)
        {
            string name;
            return Keys.TryGetValue(code, out name) ? name : "Key " + code;
        }

        public static string OfModifiers(KeyModifiers modifiers)
        {
            return string.Join("+", Enumerable.Range(0, 8)
                .Where(i => ((int)modifiers & (1 << i)) != 0)
                .Select(i => Keys[FirstModifier + i]));
        }

        /// <summary>Name of a key on the picture, such as W or Numpad 7.</summary>
        public static string OfPosition(Led led)
        {
            if (led.Label.Length == 0) return "Space";
            return led.Group == KeyGroup.Numpad ? "Numpad " + led.Label : led.Label;
        }

        /// <summary>A short text for the keyboard picture. A line break separates modifiers from their key.</summary>
        public static string Label(KeyAction action, KeySetup setup)
        {
            switch (action.Kind)
            {
                case KeyActionKind.Key:
                    if (action.Code == 0) return OfModifiers(action.Modifiers);
                    return action.Modifiers == KeyModifiers.None ? OfKey(action.Code) : OfModifiers(action.Modifiers) + "\n" + OfKey(action.Code);
                case KeyActionKind.Mouse: return ShortOf(Mouse, action.Code);
                case KeyActionKind.Media: return ShortOf(Media, action.Code);
                case KeyActionKind.Macro:
                    Macro macro = setup.FindMacro(action.Macro);
                    string name = macro == null || macro.Name.Trim().Length == 0 ? "Macro" : macro.Name.Trim();
                    return name.Length <= 8 ? name : name.Substring(0, 7) + "\u2026";
                case KeyActionKind.GameMode: return "Game\nMode";
                case KeyActionKind.Off: return "Off";
                default: return "";
            }
        }

        private static string ShortOf(IEnumerable<NamedCode> list, int code)
        {
            NamedCode item = list.FirstOrDefault(i => i.Code == code);
            return item == null ? "?" : item.Short;
        }

        public static string OfEvent(MacroEvent step)
        {
            switch (step.Kind)
            {
                case MacroEventKind.Key: return OfKey(step.Code);
                case MacroEventKind.Wheel: return step.Code == 1 ? "Wheel up" : "Wheel down";
                default:
                    return step.Code == 1 ? "Left click" : step.Code == 2 ? "Right click" : step.Code == 4 ? "Middle click"
                        : step.Code == 8 ? "Back click" : "Forward click";
            }
        }
    }
}
