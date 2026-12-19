using System;
using System.Collections.Generic;
using System.Linq;
using Mkw100Editor.Device;
using Mkw100Editor.Model;

namespace Mkw100Editor.Tests
{
    internal static class ReadTests
    {
        private static MacroEvent Key(byte code, bool down, int delay) { return new MacroEvent(MacroEventKind.Key, code, down, delay); }

        private static KeySetup ReadKeys(MemoryKeyboard keyboard, KeySetup current, int expectedUnknown)
        {
            int unknown;
            KeySetup read = KeyProtocol.Read(keyboard, current, out unknown, ms => { });
            Check.Equal(expectedUnknown, unknown, "unknown keys");
            return read;
        }

        public static void LightingComesBackAsWritten()
        {
            foreach (EffectInfo info in EffectInfo.All)
            {
                var state = new LightingState { Effect = info.Id, Brightness = 2 };
                if (info.HasSpeed) state.Active.Speed = 1;
                if (info.DirectionCount > 0) state.Active.Direction = Direction.Left;
                for (int i = 0; i < info.ColorCount; i++) state.Active.Colors[i] = new Rgb((byte)(i + 1), 20, 30);
                for (int i = 0; i < state.Keys.Length; i++) state.Keys[i] = new Rgb((byte)i, (byte)(255 - i), 7);
                var keyboard = new MemoryKeyboard();
                LightingProtocol.Write(keyboard, state, ms => { });
                Check.True(state.SameAs(LightingProtocol.Read(keyboard, new LightingState(), ms => { })), info.Name + " comes back");
            }
        }

        public static void ReadingLightingKeepsTheOtherEffects()
        {
            var keyboard = new MemoryKeyboard();
            LightingProtocol.Write(keyboard, new LightingState { Effect = EffectId.Wave }, ms => { });
            var current = new LightingState { Effect = EffectId.Solid };
            current.Active.Colors[0] = new Rgb(1, 2, 3);
            LightingState read = LightingProtocol.Read(keyboard, current, ms => { });
            Check.Equal(EffectId.Wave, read.Effect, "effect");
            Check.Equal(new Rgb(1, 2, 3), read.SettingsOf(EffectId.Solid).Colors[0], "color of another effect");
        }

        public static void KeysComeBackAsWritten()
        {
            var macro = new Macro(Guid.NewGuid(), "Mine", new[] { Key(0xE1, true, 50), Key(4, true, 256), Key(4, false, 7) });
            var spare = new Macro(Guid.NewGuid(), "Spare", new[] { Key(5, true, 10), Key(5, false, 10) });
            var setup = new KeySetup();
            setup.Macros.Add(spare);
            setup.Macros.Add(macro);
            setup.Actions[1] = KeyAction.Off;
            setup.Actions[39] = KeyAction.ForKey(KeyModifiers.LeftCtrl, 6);
            setup.Actions[55] = KeyAction.ForKey(KeyModifiers.None, 0xE0);
            setup.Actions[32] = KeyAction.ForMouse(0x03FF);
            setup.Actions[122] = KeyAction.ForMedia(0x0223);
            setup.Actions[113] = KeyAction.GameMode;
            setup.Actions[115] = KeyAction.ForMacro(macro.Id, MacroMode.WhileHeld);
            setup.Actions[142] = KeyAction.ForMacro(macro.Id, MacroMode.Once);
            var keyboard = new MemoryKeyboard();
            KeyProtocol.Write(keyboard, setup, ms => { });

            Check.True(setup.SameAs(ReadKeys(keyboard, setup, 0)), "same setup, with the names");

            KeySetup other = ReadKeys(keyboard, new KeySetup(), 0);
            Check.Equal(1, other.Macros.Count, "macros without knowing them");
            Check.Equal("From keyboard 1", other.Macros[0].Name, "name");
            Check.Equal("50,257,7,10", string.Join(",", other.Macros[0].Events.Select(e => e.Delay)), "delays");
            Check.Equal(other.Macros[0].Id, other.Actions[142].Macro, "both keys share the macro");
        }

        public static void UnknownEntriesAreCounted()
        {
            var keyboard = new MemoryKeyboard();
            KeyProtocol.Write(keyboard, new KeySetup(), ms => { });
            Check.True(ReadKeys(keyboard, new KeySetup(), 0).IsNormal, "empty table");
            new byte[] { 9, 1, 2, 0 }.CopyTo(keyboard.Keys, 39 * 4);      // unknown kind
            new byte[] { 6, 200, 0, 0 }.CopyTo(keyboard.Keys, 40 * 4);    // macro that is not there
            new byte[] { 3, 0x99, 9, 0 }.CopyTo(keyboard.Keys, 41 * 4);   // unknown media key
            Check.True(ReadKeys(keyboard, new KeySetup(), 3).IsNormal, "unknown keys are normal");
            for (int i = 0; i < keyboard.Macros.Length; i++) keyboard.Macros[i] = 0xFF;
            new byte[] { 6, 0, 0, 0 }.CopyTo(keyboard.Keys, 40 * 4);
            ReadKeys(keyboard, new KeySetup(), 3);
        }

        public static void DamagedDataIsReadAgain()
        {
            var keyboard = new MemoryKeyboard();
            var state = new LightingState { Effect = EffectId.Solid };
            LightingProtocol.Write(keyboard, state, ms => { });
            keyboard.DamagedReads = 2;
            Check.True(state.SameAs(LightingProtocol.Read(keyboard, new LightingState(), ms => { })), "third try");
            keyboard.DamagedReads = 9;
            Check.Throws<KeyboardException>(() => LightingProtocol.Read(keyboard, new LightingState(), ms => { }));
            Check.True(!keyboard.Reading, "no read is left open");

            keyboard.DamagedReads = 0;
            keyboard.Lighting[14 * 64] = 0x33;
            Check.Throws<KeyboardException>(() => LightingProtocol.Read(keyboard, new LightingState(), ms => { }));
        }

        public static void MacrosStayInsideTheirMemory()
        {
            // 400 bytes of places, 8 for each macro and 8 for each step: 972 steps in two macros fill 8192 bytes
            foreach (int last in new[] { 472, 473 })
            {
                var setup = new KeySetup();
                int[] sizes = { 500, last };
                for (int m = 0; m < 2; m++)
                {
                    int size = sizes[m];
                    var macro = new Macro(Guid.NewGuid(), "M" + m, Enumerable.Range(0, size).Select(i => new MacroEvent(MacroEventKind.Wheel, 1, true, 10)));
                    setup.Macros.Add(macro);
                    setup.Actions[38 + m] = KeyAction.ForMacro(macro.Id, MacroMode.Once);
                }
                var keyboard = new MemoryKeyboard();
                if (last == 472)
                {
                    KeyProtocol.Write(keyboard, setup, ms => { });
                    Check.True(setup.SameAs(ReadKeys(keyboard, setup, 0)), "full memory comes back");
                }
                else
                {
                    Check.Throws<KeyboardException>(() => KeyProtocol.Write(keyboard, setup, ms => { }));
                    Check.Equal(0, keyboard.Commands, "commands sent");
                }
            }
        }

        /// <summary>Stores and returns data in the way the keyboard's firmware does.</summary>
        private sealed class MemoryKeyboard : IKeyboardChannel
        {
            public readonly byte[] Keys = new byte[10 * 64], Lighting = new byte[15 * 64], Macros = new byte[129 * 64];
            public int DamagedReads;
            public int Commands;

            private byte[] target, source, reply = new byte[64];
            private int packet, left;
            private uint sum;
            private bool challenge;

            public bool Reading { get { return source != null; } }

            public bool Send(byte[] data)
            {
                if (challenge)
                {
                    challenge = false;
                    return true;
                }
                if (target != null && left > 0)
                {
                    data.CopyTo(target, packet++ * 64);
                    if (--left == 0) target = null;
                    return true;
                }
                Commands++;
                Check.Equal((byte)4, data[0], "start of a command");
                Check.True(source == null || (data[1] == 2 && left == 0), "a read is finished before the next command");
                int count = data[8] | data[9] << 8;
                reply = new byte[64];
                reply[0] = 4;
                reply[1] = data[1];
                reply[3] = 1;
                packet = 0;
                switch (data[1])
                {
                    case 0xAB: challenge = true; break;
                    case 0x08: Begin(ref target, Keys, count, 10); break;
                    case 0x0A: Begin(ref target, Lighting, count, 15); break;
                    case 0x0C: Begin(ref target, Macros, count, 129); break;
                    case 0x07: Begin(ref source, Keys, count, 10); break;
                    case 0x09: Begin(ref source, Lighting, count, 15); break;
                    case 0x0B: Begin(ref source, Macros, count, 129); break;
                    case 0x02:
                        BitConverter.GetBytes(sum).CopyTo(reply, 4);
                        source = null;
                        break;
                }
                return true;
            }

            private void Begin(ref byte[] place, byte[] memory, int count, int limit)
            {
                Check.True(count <= limit, "fits the memory");
                place = memory;
                left = count;
                sum = 0;
                first = true;
            }

            private bool first;

            public byte[] Receive()
            {
                if (source == null || left == 0) return reply;
                if (first) { first = false; return reply; }
                var data = new byte[64];
                Array.Copy(source, packet++ * 64, data, 0, 64);
                foreach (byte b in data) sum += b;
                if (--left == 0 && DamagedReads-- > 0) data[5] ^= 1;
                return data;
            }
        }
    }
}
