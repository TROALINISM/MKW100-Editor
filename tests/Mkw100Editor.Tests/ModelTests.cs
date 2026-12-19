using System;
using System.Linq;
using Mkw100Editor.Model;

namespace Mkw100Editor.Tests
{
    internal static class ModelTests
    {
        private static readonly Rgb Red = new Rgb(255, 0, 0);
        private static readonly Rgb Blue = new Rgb(0, 0, 255);

        public static void LayoutHasEveryLedOnce()
        {
            Check.Equal(119, KeyLayout.Leds.Count, "104 keys and 15 bar LEDs");
            Check.Equal(119, KeyLayout.Leds.Select(l => l.Index).Distinct().Count(), "distinct positions");
            Check.True(KeyLayout.Leds.All(l => l.Index >= 0 && l.Index < KeyLayout.TableSize), "positions inside the table");
            for (int i = 0; i < KeyLayout.Leds.Count; i++)
            {
                for (int j = i + 1; j < KeyLayout.Leds.Count; j++)
                {
                    System.Windows.Rect a = KeyLayout.Leds[i].Bounds, b = KeyLayout.Leds[j].Bounds;
                    bool overlap = a.Left < b.Right - 1e-6 && b.Left < a.Right - 1e-6 && a.Top < b.Bottom - 1e-6 && b.Top < a.Bottom - 1e-6;
                    Check.True(!overlap, KeyLayout.Leds[i].Index + " and " + KeyLayout.Leds[j].Index + " do not overlap");
                }
            }
        }

        public static void LayoutKnowsTheDocumentedPositions()
        {
            Check.Equal("Esc", KeyLayout.Find(1).Label, "1");
            Check.Equal("Pause", KeyLayout.Find(115).Label, "115");
            Check.Equal("]", KeyLayout.Find(49).Label, "49");
            Check.Equal("'", KeyLayout.Find(66).Label, "66");
            Check.Equal("/", KeyLayout.Find(83).Label, "83");
            Check.Equal("PgDn", KeyLayout.Find(121).Label, "121");
            Check.Equal("\u2193", KeyLayout.Find(100).Label, "100");
            Check.Equal("Ctrl", KeyLayout.Find(98).Label, "98");
            Check.True(KeyLayout.Find(114) == null, "114 has no LED");
            Check.True(KeyLayout.Indices(KeyGroup.Wasd).OrderBy(i => i).SequenceEqual(new[] { 39, 56, 57, 58 }), "WASD");
        }

        public static void ColorsParseAndFormat()
        {
            Rgb color;
            Check.True(Rgb.TryParse("#FF8000", out color) && color == new Rgb(255, 128, 0), "#RRGGBB");
            Check.True(Rgb.TryParse(" ff8000 ", out color) && color == new Rgb(255, 128, 0), "RRGGBB");
            Check.True(Rgb.TryParse("#f80", out color) && color == new Rgb(255, 136, 0), "#RGB");
            Check.True(Rgb.TryParse("255,128,0", out color) && color == new Rgb(255, 128, 0), "r,g,b");
            foreach (string bad in new[] { null, "", "#", "#GG0000", "#12345", "256,0,0", "1,2", "-1,0,0", "+12345" })
                Check.True(!Rgb.TryParse(bad, out color), "'" + bad + "' is not a color");
            Check.Equal("#0A0B0C", new Rgb(10, 11, 12).ToHex(), "hex");
        }

        public static void HsvRoundTrip()
        {
            for (int r = 0; r < 256; r += 15)
            for (int g = 0; g < 256; g += 15)
            for (int b = 0; b < 256; b += 15)
            {
                var color = new Rgb((byte)r, (byte)g, (byte)b);
                double h, s, v;
                color.ToHsv(out h, out s, out v);
                Check.Equal(color, Rgb.FromHsv(h, s, v), "round trip");
            }
        }

        public static void BrushSpreadsAGradientOverThePaintedKeys()
        {
            var keys = new Rgb[KeyLayout.TableSize];
            var brush = new PaintBrush { Style = FillStyle.Gradient, First = Red, Second = Blue };
            brush.Apply(keys, KeyLayout.Indices(KeyGroup.Numbers), 0);
            Check.Equal(Red, keys[20], "key 1");
            Check.Equal(Blue, keys[29], "key 0");
            Check.True(keys[24].R > keys[25].R && keys[24].B < keys[25].B, "colors move from left to right");
            Check.True(keys[19].IsBlack && keys[30].IsBlack, "neighbors stay dark");
        }

        public static void BrushHandlesOneKeyInEveryStyleAndShape()
        {
            foreach (FillStyle style in Enum.GetValues(typeof(FillStyle)))
            foreach (FillShape shape in Enum.GetValues(typeof(FillShape)))
            {
                var keys = new Rgb[KeyLayout.TableSize];
                new PaintBrush { Style = style, Shape = shape }.Apply(keys, new[] { 57 }, 3);
                Check.True(!keys[57].IsBlack, style + " " + shape + " colors a single key");
            }
        }

        public static void BrushIgnoresPositionsWithoutLed()
        {
            var keys = new Rgb[KeyLayout.TableSize];
            new PaintBrush().Apply(keys, new[] { 114, 143, 500, -1 }, 0);
            Check.True(keys.All(k => k.IsBlack), "nothing painted");
        }

        public static void MirrorKeepsRows()
        {
            var keys = new Rgb[KeyLayout.TableSize];
            keys[19] = Red; // `, at the left end of the number row
            keys[0] = Blue; // first bar LED
            KeyAdjustments.Mirror(keys);
            Check.Equal(Red, keys[122], "numpad -, at the right end of the same row");
            Check.Equal(1, KeyLayout.Leds.Count(l => l.Group != KeyGroup.LightBar && !keys[l.Index].IsBlack), "lit keys");
            Check.Equal(Blue, keys[125], "last bar LED");
            Check.True(keys[0].IsBlack, "first bar LED");
        }

        public static void ShuffleKeepsTheColors()
        {
            var keys = new Rgb[KeyLayout.TableSize];
            foreach (int i in KeyLayout.Indices(null)) keys[i] = new Rgb((byte)i, 1, 1);
            var before = (Rgb[])keys.Clone();
            KeyAdjustments.Shuffle(keys, new Random(1));
            Check.True(!before.SequenceEqual(keys), "order changed");
            Check.True(before.OrderBy(c => c.ToHex()).SequenceEqual(keys.OrderBy(c => c.ToHex())), "same colors");
        }

        public static void PreviewMovesInTheChosenDirection()
        {
            // The rainbow at one place appears a moment later at the place the wave moves to
            var state = new LightingState { Effect = EffectId.Wave };
            Led from = KeyLayout.Find(56), right = KeyLayout.Find(59);
            double delay = (right.Center.X - from.Center.X) / KeyLayout.Width / (0.1 * state.Active.Speed);
            state.Active.Direction = Direction.Right;
            Near(EffectPreview.ColorOf(state, from, 5), EffectPreview.ColorOf(state, right, 5 + delay));
            state.Active.Direction = Direction.Left;
            Near(EffectPreview.ColorOf(state, right, 5), EffectPreview.ColorOf(state, from, 5 + delay));
        }

        private static void Near(Rgb a, Rgb b)
        {
            Check.True(Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2, a + " is near " + b);
        }

        public static void PreviewWorksForEveryEffectAtAnyTime()
        {
            foreach (EffectInfo info in EffectInfo.All)
            {
                var state = new LightingState { Effect = info.Id };
                for (double time = 0; time < 60; time += 0.37)
                    foreach (Led led in KeyLayout.Leds) EffectPreview.ColorOf(state, led, time);
            }
        }

        public static void PaintPreviewShowsThePaintedColors()
        {
            var state = new LightingState { Effect = EffectId.Paint };
            state.Keys[56] = Red;
            Check.Equal(Red, EffectPreview.ColorOf(state, KeyLayout.Find(56), 0), "painted key");
            Check.Equal(Rgb.Black, EffectPreview.ColorOf(state, KeyLayout.Find(57), 0), "unpainted key");
        }

        public static void EditorUndoesAndRedoes()
        {
            var editor = new Editor<LightingState>(new LightingState());
            Check.True(editor.Edit(s => s.Brightness = 2), "a change");
            Check.True(!editor.Edit(s => s.Brightness = 2), "no change");
            editor.Edit(s => s.Effect = EffectId.Solid);
            editor.Undo();
            Check.Equal(EffectId.Wave, editor.State.Effect, "effect after undo");
            Check.Equal(2, editor.State.Brightness, "brightness after undo");
            editor.Redo();
            Check.Equal(EffectId.Solid, editor.State.Effect, "effect after redo");
            editor.Undo();
            editor.Edit(s => s.Brightness = 3);
            Check.True(!editor.CanRedo, "a new edit drops redo");
            editor.Undo();
            editor.Undo();
            Check.Equal(5, editor.State.Brightness, "start");
            Check.True(!editor.CanUndo, "nothing left to undo");
            editor.Undo();
        }

        public static void EditorMergesQuickEditsOfOneControl()
        {
            DateTime time = new DateTime(2026, 1, 1);
            var editor = new Editor<LightingState>(new LightingState(), () => time);
            editor.Edit(s => s.Brightness = 4, "brightness");
            editor.Edit(s => s.Brightness = 3, "brightness");
            time = time.AddSeconds(5);
            editor.Edit(s => s.Brightness = 2, "brightness");
            editor.Undo();
            Check.Equal(3, editor.State.Brightness, "after one undo");
            editor.Undo();
            Check.Equal(5, editor.State.Brightness, "after two undos");
        }

        public static void ClonesAreIndependent()
        {
            var a = new LightingState { Effect = EffectId.Stacking };
            LightingState b = a.Clone();
            Check.True(a.SameAs(b), "equal");
            b.Active.Colors[4] = Red;
            Check.True(!a.SameAs(b), "different color");
            Check.True(a.Active.Colors[4] != Red, "original untouched");
            Check.True(!a.SameAs(null), "null");
        }
    }
}
