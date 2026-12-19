using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Mkw100Editor.Model;

namespace Mkw100Editor.Device
{
    /// <summary>
    /// Writes key assignments and macros to the keyboard's own memory, in the way that NGENUITY 2.39 does it;
    /// see docs/PROTOCOL.md.
    /// </summary>
    public static class KeyProtocol
    {
        private const int PacketLength = LightingProtocol.PacketLength;
        private const int EntryLength = 4;
        private const int MacroTableLength = 400;
        private const int MaximumMacros = MacroTableLength / 4;
        private const int MacroStepLength = 8;
        // All the room there is. NGENUITY sends up to 255, but the firmware erases memory for as many packets as announced
        // before it checks the number, and the key table and the lighting come right after the macros.
        private const int MaximumMacroPackets = 128;

        // Not from NGENUITY: the firmware's own number for its Game Mode key, see docs/PROTOCOL.md
        private const byte GameModeKey = 0xAE;

        private const byte CommandBegin = 0xAB;
        private const byte CommandSave = 0x02;
        private const byte CommandKeys = 0x08;
        private const byte CommandMacros = 0x0C;
        private const byte CommandKeepAlive = 0xE0;
        private const byte CommandStoreMacros = 0x13;
        // NGENUITY ignores the reply to this one
        private const byte CommandFinish = 0x12;

        private const string NoAnswer = "The keyboard did not answer. Unplug it, plug it in again and retry.";
        private const string Interrupted = "The transfer was interrupted. Try again. If the keyboard stops typing, unplug it and plug it in again.";

        /// <summary>The key table, 4 bytes for each position.</summary>
        public static byte[] BuildKeyTable(KeySetup setup)
        {
            IList<Macro> macros = setup.UsedMacros();
            var table = new byte[KeyLayout.TableSize * EntryLength];
            for (int i = 0; i < KeyLayout.TableSize; i++)
            {
                if (KeySetup.CanAssign(KeyLayout.Find(i))) BuildEntry(setup, setup.Actions[i], macros).CopyTo(table, i * EntryLength);
            }
            return table;
        }

        private static byte[] BuildEntry(KeySetup setup, KeyAction action, IList<Macro> macros)
        {
            switch (action.Kind)
            {
                case KeyActionKind.Key: return new byte[] { 2, (byte)action.Modifiers, (byte)action.Code, 0 };
                case KeyActionKind.Mouse: return new byte[] { 1, (byte)(action.Code >> 8), (byte)action.Code, 0 };
                case KeyActionKind.Media: return new byte[] { 3, (byte)action.Code, (byte)(action.Code >> 8), 0 };
                case KeyActionKind.GameMode: return new byte[] { 2, 0, GameModeKey, 0 };
                case KeyActionKind.Off: return new byte[] { 5, 0, 0, 0 };
                case KeyActionKind.Macro:
                    int number = macros.IndexOf(setup.FindMacro(action.Macro));
                    // A macro without steps leaves the key as it is
                    return number < 0 ? new byte[EntryLength] : new byte[] { 6, (byte)number, (byte)action.Mode, 0 };
                default: return new byte[EntryLength];
            }
        }

        /// <summary>All macros as one block: where each one starts, then their steps.</summary>
        /// <exception cref="KeyboardException">They do not fit.</exception>
        public static byte[] BuildMacroBlock(IList<Macro> macros)
        {
            var starts = new List<byte>();
            var steps = new List<byte>();
            foreach (Macro macro in macros)
            {
                IList<MacroEvent> events = macro.BalancedEvents();
                starts.AddRange(BitConverter.GetBytes(MacroTableLength + steps.Count));
                steps.AddRange(BitConverter.GetBytes(events.Count * 2));
                steps.AddRange(new byte[4]);
                foreach (MacroEvent step in events) steps.AddRange(BuildStep(step));
            }
            if (macros.Count > MaximumMacros || MacroTableLength + steps.Count > MaximumMacroPackets * PacketLength)
                throw new KeyboardException("The macros do not fit in the keyboard. Make them shorter or use fewer.");

            starts.AddRange(new byte[MacroTableLength - starts.Count]);
            return starts.Concat(steps).ToArray();
        }

        private static byte[] BuildStep(MacroEvent step)
        {
            byte kind = step.Kind == MacroEventKind.Key ? (byte)0x30 : step.Kind == MacroEventKind.Button ? (byte)0x10 : (byte)0x20;
            // NGENUITY never sends a delay with a low byte of 0, so neither does this program
            int delay = (step.Delay & 0xFF) == 0 ? step.Delay + 1 : step.Delay;
            return new byte[MacroStepLength] { 0, 0, step.Code, (byte)(kind | (step.Down ? 0x80 : 0)), (byte)delay, (byte)(delay >> 8), 0, 0x50 };
        }

        /// <summary>Sends the macros and the key table. This replaces the whole key setup in the keyboard.</summary>
        /// <exception cref="KeyboardException">The keyboard refused the transfer or did not confirm it.</exception>
        public static void Write(IKeyboardChannel channel, KeySetup setup)
        {
            Write(channel, setup, Thread.Sleep);
        }

        public static void Write(IKeyboardChannel channel, KeySetup setup, Action<int> pause)
        {
            // Built first, so that a problem shows before anything is sent
            IList<Macro> macros = setup.UsedMacros();
            byte[] block = BuildMacroBlock(macros);
            byte[] table = BuildKeyTable(setup);

            var transfer = new Transfer(channel, pause);
            if (macros.Count > 0) WriteMacros(transfer, block);
            WriteKeys(transfer, table);
        }

        private static void WriteMacros(Transfer transfer, byte[] block)
        {
            int count = (block.Length + PacketLength - 1) / PacketLength;
            transfer.Pause(10);
            transfer.Begin(10);
            transfer.Command(CommandSave);
            transfer.Pause(10);

            byte[] announce = LightingProtocol.NewPacket(LightingProtocol.Command, CommandMacros);
            announce[8] = (byte)(count + 1);
            announce[9] = (byte)((count + 1) >> 8);
            transfer.Announce(announce, (count + 1) * 2);

            for (int i = 0; i < count; i++)
            {
                transfer.Send(Slice(block, i));
                transfer.Pause(5);
            }
            transfer.Pause(10);
            transfer.End();
            foreach (byte command in new[] { CommandKeepAlive, CommandStoreMacros, CommandKeepAlive })
            {
                transfer.Pause(10);
                if (!transfer.Command(command)) throw new KeyboardException(Interrupted);
            }
            transfer.Pause(10);
            transfer.Command(CommandFinish);
        }

        private static void WriteKeys(Transfer transfer, byte[] table)
        {
            int count = table.Length / PacketLength;
            transfer.Begin(5);
            if (!transfer.Command(CommandSave)) throw new KeyboardException(NoAnswer);
            transfer.Pause(10);

            byte[] announce = LightingProtocol.NewPacket(LightingProtocol.Command, CommandKeys);
            announce[8] = (byte)(count + 1);
            transfer.Announce(announce, (count + 1) * 2);

            for (int i = 0; i < count; i++)
            {
                transfer.Pause(5);
                transfer.Send(Slice(table, i));
            }
            transfer.Pause(10);
            transfer.End();
            transfer.Pause(10);
            transfer.Command(CommandFinish);
        }

        /// <summary>The keys and macros that are stored in the keyboard.</summary>
        /// <param name="current">Gives known macros their names back, and keeps the macros that are not on a key.</param>
        /// <param name="unknown">How many keys do something this program does not know. They are normal in the result.</param>
        /// <exception cref="KeyboardException">The keyboard did not answer.</exception>
        public static KeySetup Read(IKeyboardChannel channel, KeySetup current, out int unknown)
        {
            return Read(channel, current, out unknown, Thread.Sleep);
        }

        public static KeySetup Read(IKeyboardChannel channel, KeySetup current, out int unknown, Action<int> pause)
        {
            byte[] table = KeyboardMemory.Read(channel, KeyboardMemory.CommandKeys, KeyLayout.TableSize * EntryLength / PacketLength, pause);
            int[] positions = KeyLayout.Leds.Where(KeySetup.CanAssign).Select(led => led.Index).ToArray();
            byte[] block = positions.Any(i => table[i * EntryLength] == 6)
                ? KeyboardMemory.Read(channel, KeyboardMemory.CommandMacros, MaximumMacroPackets, pause)
                : null;

            var setup = new KeySetup();
            setup.Macros.AddRange(current.Macros);
            var read = new Dictionary<int, Macro>();
            unknown = 0;
            foreach (int i in positions)
            {
                KeyAction action = ReadEntry(table, i * EntryLength, block, read, setup);
                if (action == null) unknown++;
                else setup.Actions[i] = action;
            }
            return setup;
        }

        // Null if the entry is unknown
        private static KeyAction ReadEntry(byte[] table, int at, byte[] block, Dictionary<int, Macro> read, KeySetup setup)
        {
            byte first = table[at + 1], second = table[at + 2];
            switch (table[at])
            {
                case 0: return KeyAction.Normal;
                case 1: return KeyNames.Mouse.Any(item => item.Code == (first << 8 | second)) ? KeyAction.ForMouse(first << 8 | second) : null;
                case 2:
                    if (first == 0 && second == GameModeKey) return KeyAction.GameMode;
                    return second == 0 || KeyNames.IsKey(second) ? KeyAction.ForKey((KeyModifiers)first, second) : null;
                case 3: return KeyNames.Media.Any(item => item.Code == (first | second << 8)) ? KeyAction.ForMedia(first | second << 8) : null;
                case 5: return KeyAction.Off;
                case 6:
                    Macro macro;
                    if (!Enum.IsDefined(typeof(MacroMode), second)) return null;
                    if (!read.TryGetValue(first, out macro)) read[first] = macro = ReadMacro(block, first, setup);
                    return macro == null ? null : KeyAction.ForMacro(macro.Id, (MacroMode)second);
                default: return null;
            }
        }

        private static Macro ReadMacro(byte[] block, int number, KeySetup setup)
        {
            if (number >= MaximumMacros) return null;
            int start = BitConverter.ToInt32(block, number * 4);
            if (start < MacroTableLength || start > block.Length - 8) return null;
            int count = BitConverter.ToInt32(block, start) / 2;
            if (count < 1 || count > (block.Length - start - 8) / MacroStepLength) return null;

            var steps = new List<MacroEvent>();
            for (int i = 0; i < count; i++)
            {
                int at = start + 8 + i * MacroStepLength;
                byte code = block[at + 2];
                int kind = block[at + 3] & 0x7F;
                if (kind != 0x30 && kind != 0x10 && kind != 0x20) return null;
                steps.Add(new MacroEvent(kind == 0x30 ? MacroEventKind.Key : kind == 0x10 ? MacroEventKind.Button : MacroEventKind.Wheel,
                    code, (block[at + 3] & 0x80) != 0, block[at + 4] | block[at + 5] << 8));
            }

            // The keyboard does not store names, but the program may know this macro
            byte[] content = steps.SelectMany(BuildStep).ToArray();
            Macro known = setup.Macros.FirstOrDefault(m => m.BalancedEvents().SelectMany(BuildStep).SequenceEqual(content));
            if (known != null) return known;
            if (steps.Count > Macro.MaximumEvents) return null;

            int name = 1;
            while (setup.Macros.Any(m => m.Name == "From keyboard " + name)) name++;
            var macro = new Macro(Guid.NewGuid(), "From keyboard " + name, steps);
            setup.Macros.Add(macro);
            return macro;
        }

        private static byte[] Slice(byte[] data, int index)
        {
            var packet = new byte[PacketLength];
            Array.Copy(data, index * PacketLength, packet, 0, Math.Min(PacketLength, data.Length - index * PacketLength));
            return packet;
        }

        /// <summary>The steps that both transfers share.</summary>
        private sealed class Transfer
        {
            private readonly IKeyboardChannel channel;
            private readonly Action<int> pause;
            private bool ok = true;

            public Transfer(IKeyboardChannel channel, Action<int> pause)
            {
                this.channel = channel;
                this.pause = pause;
            }

            public void Pause(int milliseconds) { pause(milliseconds); }

            // Once data is on its way, everything is sent, even after an error
            public void Send(byte[] packet) { ok &= channel.Send(packet); }

            public bool Command(byte command)
            {
                channel.Send(LightingProtocol.NewPacket(LightingProtocol.Command, command));
                return Confirmed(command);
            }

            private bool Confirmed(byte command)
            {
                pause(7);
                return LightingProtocol.Confirmed(channel, command);
            }

            public void Begin(int milliseconds)
            {
                if (!Command(CommandBegin)) throw new KeyboardException(NoAnswer);
                if (!SendChallenge())
                {
                    // The keyboard still waits for the challenge. It takes the first of these for it and the second as the end.
                    Command(CommandSave);
                    Command(CommandSave);
                    throw new KeyboardException(NoAnswer);
                }
                pause(milliseconds);
            }

            // After CommandBegin the keyboard takes one packet of any content as a challenge, and puts its answer in the reply
            // to the next command. NGENUITY sends random bytes and ignores the answer, and so does this program.
            private bool SendChallenge()
            {
                var challenge = new byte[PacketLength];
                new Random().NextBytes(challenge);
                // Never looks like a command, whatever the keyboard expects
                if (challenge[0] == LightingProtocol.Command) challenge[0] = 0;
                return channel.Send(challenge);
            }

            public void Announce(byte[] packet, int milliseconds)
            {
                channel.Send(packet);
                pause(milliseconds);
                if (!Confirmed(packet[1])) throw new KeyboardException(Interrupted);
            }

            public void End()
            {
                var end = new byte[PacketLength];
                end[62] = 0xAA;
                end[63] = 0x55;
                Send(end);
                pause(10);
                Command(CommandSave);
                if (!Confirmed(CommandSave) || !ok) throw new KeyboardException(Interrupted);
            }
        }
    }
}
