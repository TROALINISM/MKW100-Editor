using System;
using System.Windows;

namespace Mkw100Editor.Model
{
    /// <summary>
    /// Approximates on screen what the keyboard shows. The real animations run in the keyboard's firmware.
    /// The formulas follow MKW100 Studio (MIT).
    /// </summary>
    public static class EffectPreview
    {
        private const int Blocks = 6;

        public static bool IsAnimated(EffectId id)
        {
            return id != EffectId.Solid && id != EffectId.Paint;
        }

        /// <param name="state">Lighting to show.</param>
        /// <param name="led">LED to color.</param>
        /// <param name="time">Seconds since the preview started.</param>
        public static Rgb ColorOf(LightingState state, Led led, double time)
        {
            EffectSettings active = state.Active;
            double level = 0.2 + 0.16 * state.Brightness;
            double phase = time * 0.1 * active.Speed;

            switch (state.Effect)
            {
                case EffectId.Paint:
                    return state.Keys[led.Index].Scale(level);
                case EffectId.Solid:
                    return active.Colors[0].Scale(level);
                case EffectId.Breathing:
                    return active.Colors[0].Scale(level * (0.5 - 0.5 * Math.Cos(phase * 2 * Math.PI)));
                case EffectId.Cycle:
                    return Rgb.FromHsv(phase * 0.5, 1, 1).Scale(level);
                case EffectId.Wave:
                    return Rgb.FromHsv(Along(led.Center, active.Direction) - phase, 1, 1).Scale(level);
                case EffectId.Stacking:
                    int block = StackedBlock(Along(led.Center, active.Direction), phase * 2);
                    return block < 0 ? Rgb.Black : active.Colors[block % active.Colors.Length].Scale(level);
                default:
                    return Rgb.Black;
            }
        }

        private static double Along(Point center, Direction direction)
        {
            double x = center.X / KeyLayout.Width, y = center.Y / KeyLayout.Height;
            switch (direction)
            {
                case Direction.Left: return 1 - x;
                case Direction.Up: return 1 - y;
                case Direction.Down: return y;
                default: return x;
            }
        }

        // Columns of light cross the keyboard and pile up on the far side. -1 means dark.
        private static int StackedBlock(double along, double phase)
        {
            const double width = 1.0 / Blocks;

            // A block travels less as the pile grows
            double cycle = 0;
            for (int i = 0; i < Blocks; i++) cycle += 1.0 - i * width;

            double time = phase % cycle;
            int moving = 0;
            while (moving < Blocks - 1 && time >= 1.0 - moving * width) time -= 1.0 - moving++ * width;

            if (along >= 1.0 - moving * width) return (int)((1.0 - along) / width);
            double head = time - width;
            return along >= head && along < head + width ? moving : -1;
        }
    }
}
