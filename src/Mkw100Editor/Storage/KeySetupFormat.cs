using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;
using Mkw100Editor.Model;

namespace Mkw100Editor.Storage
{
    /// <summary>The file with the key setup.</summary>
    public static class KeySetupFormat
    {
        public static string Serialize(KeySetup setup)
        {
            var keys = new Dictionary<string, object>();
            for (int i = 0; i < setup.Actions.Length; i++)
            {
                if (setup.Actions[i].Kind != KeyActionKind.Normal) keys.Add(i.ToString(CultureInfo.InvariantCulture), Describe(setup.Actions[i]));
            }
            var root = new Dictionary<string, object>
            {
                { "version", 1 },
                { "keys", keys },
                { "macros", setup.Macros.Select(Describe).ToArray() }
            };
            return NewSerializer().Serialize(root);
        }

        private static Dictionary<string, object> Describe(KeyAction action)
        {
            var values = new Dictionary<string, object> { { "action", action.Kind.ToString() } };
            if (action.Code != 0) values.Add("code", action.Code);
            if (action.Modifiers != KeyModifiers.None) values.Add("modifiers", (int)action.Modifiers);
            if (action.Kind == KeyActionKind.Macro)
            {
                values.Add("macro", action.Macro.ToString());
                values.Add("mode", action.Mode.ToString());
            }
            return values;
        }

        private static Dictionary<string, object> Describe(Macro macro)
        {
            return new Dictionary<string, object>
            {
                { "id", macro.Id.ToString() },
                { "name", macro.Name },
                { "steps", macro.Events.Select(e => new object[] { e.Kind.ToString(), (int)e.Code, e.Down, e.Delay }).ToArray() }
            };
        }

        private static JavaScriptSerializer NewSerializer() { return new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 }; }

        /// <summary>Odd entries are left out.</summary>
        /// <exception cref="FormatException">The text is not a key setup.</exception>
        public static KeySetup Parse(string json)
        {
            IDictionary<string, object> root;
            try
            {
                root = NewSerializer().DeserializeObject(json) as IDictionary<string, object>;
            }
            catch (Exception error)
            {
                if (error is ArgumentException || error is InvalidOperationException) throw new FormatException("This file is not a key setup.", error);
                throw;
            }
            if (root == null || !root.ContainsKey("keys")) throw new FormatException("This file is not a key setup.");

            var setup = new KeySetup();
            foreach (IDictionary<string, object> values in ListOf(Get(root, "macros")).OfType<IDictionary<string, object>>())
            {
                Guid id;
                if (!Guid.TryParse(Get(values, "id") as string, out id) || setup.FindMacro(id) != null) continue;
                setup.Macros.Add(new Macro(id, Get(values, "name") as string ?? "", ReadSteps(Get(values, "steps"))));
            }

            foreach (KeyValuePair<string, object> item in Get(root, "keys") as IDictionary<string, object> ?? new Dictionary<string, object>())
            {
                int index;
                var values = item.Value as IDictionary<string, object>;
                if (values == null || !int.TryParse(item.Key, NumberStyles.None, CultureInfo.InvariantCulture, out index)) continue;
                if (KeySetup.CanAssign(KeyLayout.Find(index))) setup.Actions[index] = ReadAction(values, setup);
            }
            return setup;
        }

        // Only known numbers get in, because they go to the keyboard's memory
        private static KeyAction ReadAction(IDictionary<string, object> values, KeySetup setup)
        {
            KeyActionKind kind;
            TryEnum(Get(values, "action"), out kind);
            int code = Number(Get(values, "code"));
            switch (kind)
            {
                case KeyActionKind.Key:
                    int modifiers = Number(Get(values, "modifiers"));
                    if (modifiers < 0 || modifiers > 255 || (code != 0 && !KeyNames.IsKey(code))) return KeyAction.Normal;
                    return KeyAction.ForKey((KeyModifiers)modifiers, code);
                case KeyActionKind.Mouse:
                    return KeyNames.Mouse.Any(item => item.Code == code) ? KeyAction.ForMouse(code) : KeyAction.Normal;
                case KeyActionKind.Media:
                    return KeyNames.Media.Any(item => item.Code == code) ? KeyAction.ForMedia(code) : KeyAction.Normal;
                case KeyActionKind.Macro:
                    Guid macro;
                    MacroMode mode;
                    if (!Guid.TryParse(Get(values, "macro") as string, out macro) || setup.FindMacro(macro) == null) return KeyAction.Normal;
                    TryEnum(Get(values, "mode"), out mode);
                    return KeyAction.ForMacro(macro, mode);
                case KeyActionKind.GameMode:
                    return KeyAction.GameMode;
                case KeyActionKind.Off:
                    return KeyAction.Off;
                default:
                    return KeyAction.Normal;
            }
        }

        private static IEnumerable<MacroEvent> ReadSteps(object value)
        {
            foreach (object item in ListOf(value))
            {
                object[] parts = ListOf(item).ToArray();
                MacroEventKind kind;
                if (parts.Length != 4 || !TryEnum(parts[0], out kind) || !(parts[2] is bool) || !(parts[3] is int)) continue;
                int code = Number(parts[1]);
                bool known = kind == MacroEventKind.Key ? KeyNames.IsKey(code)
                    : kind == MacroEventKind.Wheel ? code == 1 || code == 255
                    : new[] { 1, 2, 4, 8, 16 }.Contains(code);
                if (known) yield return new MacroEvent(kind, (byte)code, (bool)parts[2], (int)parts[3]);
            }
        }

        private static IEnumerable<object> ListOf(object value)
        {
            return value is string || value is IDictionary<string, object> || !(value is IEnumerable) ? new object[0] : ((IEnumerable)value).Cast<object>();
        }

        private static object Get(IDictionary<string, object> values, string key)
        {
            object value;
            return values.TryGetValue(key, out value) ? value : null;
        }

        private static int Number(object value) { return value is int ? (int)value : 0; }

        private static bool TryEnum<T>(object value, out T result) where T : struct
        {
            result = default(T);
            T parsed;
            if (!(value is string) || !Enum.TryParse((string)value, true, out parsed) || !Enum.IsDefined(typeof(T), parsed)) return false;
            result = parsed;
            return true;
        }
    }
}
