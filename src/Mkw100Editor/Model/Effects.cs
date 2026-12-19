using System.Collections.Generic;
using System.Linq;

namespace Mkw100Editor.Model
{
    /// <summary>The values are the effect numbers the keyboard uses.</summary>
    public enum EffectId : byte
    {
        Breathing = 0x01,
        Cycle = 0x03,
        Solid = 0x04,
        Wave = 0x05,
        Stacking = 0x08,
        Paint = 0x80
    }

    /// <summary>The values are the direction numbers the keyboard uses.</summary>
    public enum Direction : byte
    {
        Right = 0,
        Left = 1,
        Up = 2,
        Down = 3
    }

    /// <summary>What an effect can be told to do, and its factory settings.</summary>
    public sealed class EffectInfo
    {
        public readonly EffectId Id;
        public readonly string Name;
        public readonly string Description;
        /// <summary>0 when the effect has no speed setting.</summary>
        public readonly int DefaultSpeed;
        /// <summary>0, 2 (right and left) or 4.</summary>
        public readonly int DirectionCount;
        public readonly Direction DefaultDirection;
        private readonly Rgb[] defaultColors;

        private EffectInfo(EffectId id, string name, string description, int speed, int directions, Direction direction, params Rgb[] colors)
        {
            Id = id;
            Name = name;
            Description = description;
            DefaultSpeed = speed;
            DirectionCount = directions;
            DefaultDirection = direction;
            defaultColors = colors;
        }

        public int ColorCount { get { return defaultColors.Length; } }
        public bool HasSpeed { get { return DefaultSpeed > 0; } }

        public bool Allows(Direction direction) { return (int)direction < DirectionCount; }

        public EffectSettings CreateDefaults()
        {
            return new EffectSettings(HasSpeed ? DefaultSpeed : 3, DefaultDirection, (Rgb[])defaultColors.Clone());
        }

        /// <summary>In the order the program shows them.</summary>
        public static readonly IList<EffectInfo> All = new List<EffectInfo>
        {
            new EffectInfo(EffectId.Solid, "Solid", "One color on every key.", 0, 0, Direction.Right, new Rgb(0x00, 0xFF, 0xFF)),
            new EffectInfo(EffectId.Breathing, "Breathing", "One color that fades in and out.", 4, 0, Direction.Right, new Rgb(0xFF, 0x00, 0x9E)),
            new EffectInfo(EffectId.Cycle, "Color cycle", "The whole keyboard moves through the rainbow.", 3, 0, Direction.Right),
            new EffectInfo(EffectId.Wave, "Wave", "A rainbow that travels across the keyboard.", 3, 4, Direction.Right),
            new EffectInfo(EffectId.Stacking, "Stacking", "Blocks of color that slide in and pile up.", 5, 2, Direction.Left,
                new Rgb(0xFF, 0x97, 0x00), new Rgb(0x00, 0x68, 0xFF), new Rgb(0x00, 0x68, 0xFF), new Rgb(0xFF, 0x00, 0x9E), new Rgb(0x00, 0xFF, 0x67)),
            new EffectInfo(EffectId.Paint, "Paint", "Your own color on every key.", 0, 0, Direction.Right)
        }.AsReadOnly();

        public static EffectInfo Get(EffectId id)
        {
            return All.First(e => e.Id == id);
        }
    }

    /// <summary>The user's settings for one effect.</summary>
    public sealed class EffectSettings
    {
        public int Speed;
        public Direction Direction;
        public Rgb[] Colors;

        public EffectSettings(int speed, Direction direction, Rgb[] colors)
        {
            Speed = speed;
            Direction = direction;
            Colors = colors;
        }

        public EffectSettings Clone()
        {
            return new EffectSettings(Speed, Direction, (Rgb[])Colors.Clone());
        }

        public bool SameAs(EffectSettings other)
        {
            return Speed == other.Speed && Direction == other.Direction && Colors.SequenceEqual(other.Colors);
        }
    }
}
