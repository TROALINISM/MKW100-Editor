using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Mkw100Editor.Model;

namespace Mkw100Editor.Storage
{
    /// <summary>Profile files. Reads version 2 and the files of the old MKW100 Programmer.</summary>
    public static class ProfileFormat
    {
        public static string Serialize(LightingState state)
        {
            var text = new StringBuilder();
            text.AppendLine("{");
            text.AppendLine("  \"version\": 2,");
            text.AppendLine("  \"effect\": \"" + NameOf(state.Effect) + "\",");
            text.AppendLine("  \"brightness\": " + Number(state.Brightness) + ",");
            text.AppendLine("  \"effects\": {");
            text.AppendLine(string.Join("," + Environment.NewLine, EffectInfo.All
                .Where(info => info.Id != EffectId.Paint)
                .Select(info => "    \"" + NameOf(info.Id) + "\": { " + Describe(info, state.SettingsOf(info.Id)) + " }")));
            text.AppendLine("  },");
            text.AppendLine("  \"keys\": [");
            for (int i = 0; i < state.Keys.Length; i += 12)
            {
                string row = string.Join(", ", state.Keys.Skip(i).Take(12).Select(Quote));
                text.AppendLine("    " + row + (i + 12 < state.Keys.Length ? "," : ""));
            }
            text.AppendLine("  ]");
            text.AppendLine("}");
            return text.ToString();
        }

        private static string Describe(EffectInfo info, EffectSettings settings)
        {
            var parts = new List<string>();
            if (info.HasSpeed) parts.Add("\"speed\": " + Number(settings.Speed));
            if (info.DirectionCount > 0) parts.Add("\"direction\": \"" + settings.Direction.ToString().ToLowerInvariant() + "\"");
            if (info.ColorCount > 0) parts.Add("\"colors\": [" + string.Join(", ", settings.Colors.Select(Quote)) + "]");
            return string.Join(", ", parts);
        }

        private static string NameOf(EffectId id) { return id.ToString().ToLowerInvariant(); }
        private static string Number(int value) { return value.ToString(CultureInfo.InvariantCulture); }
        private static string Quote(Rgb color) { return "\"" + color.ToHex() + "\""; }

        /// <summary>Missing or odd values fall back to the defaults.</summary>
        /// <exception cref="FormatException">The text is not a lighting profile.</exception>
        public static LightingState Parse(string json)
        {
            IDictionary<string, object> root;
            try
            {
                root = new JavaScriptSerializer().DeserializeObject(json) as IDictionary<string, object>;
            }
            catch (Exception error)
            {
                if (error is ArgumentException || error is InvalidOperationException)
                    throw new FormatException("This file is not a lighting profile.", error);
                throw;
            }
            if (root == null || !root.ContainsKey("effect")) throw new FormatException("This file is not a lighting profile.");

            var state = new LightingState();
            EffectId effect;
            if (TryEnum(Get(root, "effect"), out effect)) state.Effect = effect;
            state.Brightness = Level(Get(root, "brightness"), state.Brightness);

            var effects = Get(root, "effects") as IDictionary<string, object>;
            if (effects != null)
            {
                foreach (EffectInfo info in EffectInfo.All)
                {
                    var values = Get(effects, NameOf(info.Id)) as IDictionary<string, object>;
                    if (values != null) ReadSettings(info, state.SettingsOf(info.Id), values, "colors");
                }
            }
            else
            {
                // Old files hold the settings of the chosen effect only, at the top level
                ReadSettings(state.Info, state.Active, root, "effectColors");
            }

            ReadColors(Get(root, "keys") ?? Get(root, "colors"), state.Keys);
            return state;
        }

        private static void ReadSettings(EffectInfo info, EffectSettings target, IDictionary<string, object> values, string colorsKey)
        {
            if (info.HasSpeed) target.Speed = Level(Get(values, "speed"), target.Speed);
            Direction direction;
            if (TryEnum(Get(values, "direction"), out direction) && info.Allows(direction)) target.Direction = direction;
            ReadColors(Get(values, colorsKey), target.Colors);
        }

        private static void ReadColors(object value, Rgb[] target)
        {
            var list = value as IEnumerable;
            if (list == null || value is string) return;
            int i = 0;
            foreach (object item in list)
            {
                Rgb color;
                if (i < target.Length && Rgb.TryParse(item as string, out color)) target[i] = color;
                i++;
            }
        }

        private static object Get(IDictionary<string, object> values, string key)
        {
            object value;
            return values.TryGetValue(key, out value) ? value : null;
        }

        private static int Level(object value, int fallback)
        {
            return value is int ? LightingState.ClampLevel((int)value) : fallback;
        }

        // Version 2 writes names, the old program wrote the keyboard's numbers
        private static bool TryEnum<T>(object value, out T result) where T : struct
        {
            result = default(T);
            if (value is string)
                return Enum.TryParse((string)value, true, out result) && Enum.IsDefined(typeof(T), result);
            if (!(value is int) || (int)value < 0 || (int)value > 255 || !Enum.IsDefined(typeof(T), (byte)(int)value)) return false;
            result = (T)Enum.ToObject(typeof(T), (byte)(int)value);
            return true;
        }
    }
}
