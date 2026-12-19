using System;
using System.Collections.Generic;
using System.Linq;

namespace Mkw100Editor.Model
{
    /// <summary>Everything a profile holds: the chosen effect, the settings of every effect and the painted keys.</summary>
    public sealed class LightingState : IEditable<LightingState>
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 5;

        public EffectId Effect = EffectId.Wave;
        public int Brightness = MaxLevel;
        public readonly Rgb[] Keys = new Rgb[KeyLayout.TableSize];

        private readonly Dictionary<EffectId, EffectSettings> settings = new Dictionary<EffectId, EffectSettings>();

        /// <summary>Starts with the keyboard's factory lighting.</summary>
        public LightingState()
        {
            foreach (EffectInfo info in EffectInfo.All) settings[info.Id] = info.CreateDefaults();
        }

        public EffectInfo Info { get { return EffectInfo.Get(Effect); } }

        /// <summary>Settings of the active effect.</summary>
        public EffectSettings Active { get { return settings[Effect]; } }

        public EffectSettings SettingsOf(EffectId id) { return settings[id]; }

        public LightingState Clone()
        {
            var copy = new LightingState();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(LightingState other)
        {
            Effect = other.Effect;
            Brightness = other.Brightness;
            other.Keys.CopyTo(Keys, 0);
            foreach (EffectInfo info in EffectInfo.All) settings[info.Id] = other.settings[info.Id].Clone();
        }

        public bool SameAs(LightingState other)
        {
            return other != null
                && Effect == other.Effect
                && Brightness == other.Brightness
                && Keys.SequenceEqual(other.Keys)
                && settings.All(pair => pair.Value.SameAs(other.settings[pair.Key]));
        }

        public static int ClampLevel(int value)
        {
            return Math.Max(MinLevel, Math.Min(MaxLevel, value));
        }
    }
}
