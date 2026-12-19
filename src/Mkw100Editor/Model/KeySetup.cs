using System;
using System.Collections.Generic;
using System.Linq;

namespace Mkw100Editor.Model
{
    public enum KeyActionKind
    {
        Normal,
        Key,
        Mouse,
        Media,
        Macro,
        GameMode,
        Off
    }

    /// <summary>Modifier keys, with the bits of the USB HID standard.</summary>
    [Flags]
    public enum KeyModifiers : byte
    {
        None = 0,
        LeftCtrl = 0x01,
        LeftShift = 0x02,
        LeftAlt = 0x04,
        LeftWin = 0x08,
        RightCtrl = 0x10,
        RightShift = 0x20,
        RightAlt = 0x40,
        RightWin = 0x80,
        Ctrl = LeftCtrl | RightCtrl,
        Shift = LeftShift | RightShift,
        Alt = LeftAlt | RightAlt,
        Win = LeftWin | RightWin
    }

    /// <summary>The values are the keyboard's own.</summary>
    public enum MacroMode : byte
    {
        Once = 0,
        Repeat = 2,
        WhileHeld = 3
    }

    /// <summary>What a key does. Does not change after it is made.</summary>
    public sealed class KeyAction
    {
        public static readonly KeyAction Normal = new KeyAction(KeyActionKind.Normal, 0, 0, Guid.Empty, 0);
        /// <summary>Turns the keyboard's Game Mode on or off. While it is on, the keyboard ignores both Windows keys.</summary>
        public static readonly KeyAction GameMode = new KeyAction(KeyActionKind.GameMode, 0, 0, Guid.Empty, 0);
        public static readonly KeyAction Off = new KeyAction(KeyActionKind.Off, 0, 0, Guid.Empty, 0);

        public readonly KeyActionKind Kind;
        /// <summary>Key: USB HID key, or 0 for only modifiers. Media: USB HID consumer control. Mouse: see <see cref="KeyNames.Mouse"/>.</summary>
        public readonly int Code;
        public readonly KeyModifiers Modifiers;
        public readonly Guid Macro;
        public readonly MacroMode Mode;

        private KeyAction(KeyActionKind kind, int code, KeyModifiers modifiers, Guid macro, MacroMode mode)
        {
            Kind = kind;
            Code = code;
            Modifiers = modifiers;
            Macro = macro;
            Mode = mode;
        }

        /// <summary>A key with modifiers. Without either of them it is <see cref="Normal"/>.</summary>
        public static KeyAction ForKey(KeyModifiers modifiers, int code)
        {
            modifiers |= KeyNames.ModifierOf(code);
            if (KeyNames.ModifierOf(code) != KeyModifiers.None) code = 0;
            return code == 0 && modifiers == KeyModifiers.None ? Normal : new KeyAction(KeyActionKind.Key, code, modifiers, Guid.Empty, 0);
        }

        public static KeyAction ForMouse(int code) { return new KeyAction(KeyActionKind.Mouse, code, 0, Guid.Empty, 0); }
        public static KeyAction ForMedia(int code) { return new KeyAction(KeyActionKind.Media, code, 0, Guid.Empty, 0); }
        public static KeyAction ForMacro(Guid macro, MacroMode mode) { return new KeyAction(KeyActionKind.Macro, 0, 0, macro, mode); }

        public bool SameAs(KeyAction other)
        {
            return Kind == other.Kind && Code == other.Code && Modifiers == other.Modifiers && Macro == other.Macro && Mode == other.Mode;
        }
    }

    public enum MacroEventKind
    {
        Key,
        Button,
        Wheel
    }

    /// <summary>One step of a macro: a key or mouse button goes down or up, or the wheel turns.</summary>
    public struct MacroEvent
    {
        public const int MaximumDelay = 65535;

        public readonly MacroEventKind Kind;
        /// <summary>Key: USB HID key. Button: 1 left, 2 right, 4 middle, 8 back, 16 forward. Wheel: 1 up, 255 down.</summary>
        public readonly byte Code;
        public readonly bool Down;
        /// <summary>Milliseconds until the next step.</summary>
        public readonly int Delay;

        public MacroEvent(MacroEventKind kind, byte code, bool down, int delay)
        {
            Kind = kind;
            Code = code;
            Down = down || kind == MacroEventKind.Wheel;
            Delay = Math.Max(1, Math.Min(MaximumDelay, delay));
        }

        public MacroEvent WithDelay(int delay) { return new MacroEvent(Kind, Code, Down, delay); }

        public bool IsSameButton(MacroEvent other) { return Kind == other.Kind && Code == other.Code && Kind != MacroEventKind.Wheel; }
    }

    /// <summary>A named series of steps. Does not change after it is made.</summary>
    public sealed class Macro
    {
        public const int MaximumEvents = 500;

        public readonly Guid Id;
        public readonly string Name;
        public readonly IList<MacroEvent> Events;

        public Macro(Guid id, string name, IEnumerable<MacroEvent> events)
        {
            Id = id;
            Name = name;
            Events = events.Take(MaximumEvents).ToList().AsReadOnly();
        }

        public Macro WithName(string name) { return new Macro(Id, name, Events); }
        public Macro WithEvents(IEnumerable<MacroEvent> events) { return new Macro(Id, Name, events); }

        /// <summary>Removes a step, and the press or release that belongs to it, so that no key stays down.</summary>
        public Macro Without(int index)
        {
            MacroEvent removed = Events[index];
            int partner = -1;
            if (removed.Kind != MacroEventKind.Wheel)
            {
                int step = removed.Down ? 1 : -1;
                for (int i = index + step; i >= 0 && i < Events.Count && partner < 0; i += step)
                {
                    if (!Events[i].IsSameButton(removed)) continue;
                    if (Events[i].Down == removed.Down) break;
                    partner = i;
                }
            }
            return WithEvents(Events.Where((e, i) => i != index && i != partner));
        }

        /// <summary>The steps, plus a release for everything that would stay down at the end.</summary>
        public IList<MacroEvent> BalancedEvents()
        {
            var result = new List<MacroEvent>(Events);
            var held = new List<MacroEvent>();
            foreach (MacroEvent step in Events)
            {
                held.RemoveAll(h => h.IsSameButton(step));
                if (step.Down && step.Kind != MacroEventKind.Wheel) held.Add(step);
            }
            held.Reverse();
            foreach (MacroEvent step in held) result.Add(new MacroEvent(step.Kind, step.Code, false, 10));
            return result;
        }

        public bool SameAs(Macro other)
        {
            return Id == other.Id && Name == other.Name && Events.SequenceEqual(other.Events);
        }
    }

    /// <summary>What all keys do, and the macros.</summary>
    public sealed class KeySetup : IEditable<KeySetup>
    {
        private const int FnPosition = 96;

        /// <summary>One action for each position in the keyboard's table.</summary>
        public readonly KeyAction[] Actions = Enumerable.Repeat(KeyAction.Normal, KeyLayout.TableSize).ToArray();
        public readonly List<Macro> Macros = new List<Macro>();

        /// <summary>The light bar has no keys, and Fn works inside the keyboard.</summary>
        public static bool CanAssign(Led led)
        {
            return led != null && led.Group != KeyGroup.LightBar && led.Index != FnPosition;
        }

        public bool IsNormal { get { return Actions.All(action => action.Kind == KeyActionKind.Normal); } }

        public Macro FindMacro(Guid id) { return Macros.FirstOrDefault(macro => macro.Id == id); }

        /// <summary>The macros that are on a key and have steps, in the order of the keys.</summary>
        public IList<Macro> UsedMacros()
        {
            return Actions.Where(action => action.Kind == KeyActionKind.Macro)
                .Select(action => FindMacro(action.Macro))
                .Where(macro => macro != null && macro.Events.Count > 0)
                .Distinct()
                .ToList();
        }

        public void Replace(Macro macro)
        {
            int index = Macros.FindIndex(m => m.Id == macro.Id);
            if (index >= 0) Macros[index] = macro;
        }

        /// <summary>Removes a macro. Its keys work as normal again.</summary>
        public void Remove(Guid macro)
        {
            Macros.RemoveAll(m => m.Id == macro);
            for (int i = 0; i < Actions.Length; i++)
            {
                if (Actions[i].Kind == KeyActionKind.Macro && Actions[i].Macro == macro) Actions[i] = KeyAction.Normal;
            }
        }

        public void ResetKeys()
        {
            for (int i = 0; i < Actions.Length; i++) Actions[i] = KeyAction.Normal;
        }

        public void CopyFrom(KeySetup other)
        {
            other.Actions.CopyTo(Actions, 0);
            Macros.Clear();
            Macros.AddRange(other.Macros);
        }

        public KeySetup Clone()
        {
            var copy = new KeySetup();
            copy.CopyFrom(this);
            return copy;
        }

        public bool SameAs(KeySetup other)
        {
            return other != null
                && Actions.Zip(other.Actions, (a, b) => a.SameAs(b)).All(same => same)
                && Macros.Count == other.Macros.Count
                && Macros.Zip(other.Macros, (a, b) => a.SameAs(b)).All(same => same);
        }
    }
}
