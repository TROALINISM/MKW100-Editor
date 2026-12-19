using System;
using System.Collections.Generic;
using System.Threading;
using Mkw100Editor.Model;

namespace Mkw100Editor.Device
{
    /// <summary>Moves 64-byte packets to and from the keyboard.</summary>
    public interface IKeyboardChannel
    {
        bool Send(byte[] packet);
        /// <summary>The keyboard's last reply, or null if it did not answer.</summary>
        byte[] Receive();
        /// <summary>
        /// Hands Windows a report of random bytes, as NGENUITY does before key assignments. Its report number is random too,
        /// so Windows may refuse it. That is expected.
        /// </summary>
        void SendNoise();
    }

    /// <summary>
    /// Writes lighting to the keyboard's own memory. Packet layout and timing come from
    /// MKW100 Studio (MIT); see docs/PROTOCOL.md.
    /// </summary>
    public static class LightingProtocol
    {
        internal const int PacketLength = 64;
        private const int EntriesPerPacket = 16;
        internal const byte Command = 0x04;
        private const byte CommandStart = 0x0A;
        private const byte CommandSave = 0x02;

        // One setup packet per effect, with the values NGENUITY sends: first bytes, then bytes 60 to 63
        private static readonly byte[][] SetupHeads =
        {
            new byte[] { (byte)EffectId.Breathing, 0xFF, 0x00, 0x9E },
            new byte[] { (byte)EffectId.Cycle },
            new byte[] { (byte)EffectId.Solid, 0x00, 0xFF, 0xFF },
            new byte[] { (byte)EffectId.Wave },
            new byte[] { (byte)EffectId.Stacking, 0xFF, 0x97, 0x00, 0x00, 0x68, 0xFF, 0x00, 0x68, 0xFF, 0xFF, 0x00, 0x9E, 0x00, 0xFF, 0x67, 0x00 }
        };

        private static readonly byte[][] SetupTails =
        {
            new byte[] { 0, 0, 5, 4 },
            new byte[] { 0, 0, 5, 3 },
            new byte[] { 0, 0, 5, 0 },
            new byte[] { 0, 0, 5, 3 },
            new byte[] { 1, 1, 5, 5 }
        };

        /// <summary>The full transfer, in order: start, 5 setups, 9 color tables, effect choice, save.</summary>
        public static IList<byte[]> BuildPackets(LightingState state)
        {
            var packets = new List<byte[]>();

            byte[] start = NewPacket(Command, CommandStart);
            start[8] = 0x0F;
            packets.Add(start);

            for (int i = 0; i < SetupHeads.Length; i++) packets.Add(BuildSetup(i, state));

            for (int first = 0; first < KeyLayout.TableSize; first += EntriesPerPacket)
            {
                byte[] table = NewPacket();
                for (int i = 0; i < EntriesPerPacket; i++)
                {
                    table[i * 4] = 0x80;
                    WriteColor(table, i * 4 + 1, state.Keys[first + i]);
                }
                packets.Add(table);
            }

            byte[] select = NewPacket((byte)state.Effect, (byte)state.Brightness);
            select[62] = 0xAA;
            select[63] = 0x55;
            packets.Add(select);

            packets.Add(NewPacket(Command, CommandSave));
            return packets;
        }

        private static byte[] BuildSetup(int index, LightingState state)
        {
            byte[] packet = NewPacket(SetupHeads[index]);
            SetupTails[index].CopyTo(packet, 60);

            // Only the chosen effect gets the user's settings
            if (packet[0] != (byte)state.Effect) return packet;

            EffectInfo info = state.Info;
            EffectSettings active = state.Active;
            for (int i = 0; i < info.ColorCount; i++) WriteColor(packet, 1 + i * 3, active.Colors[i]);
            if (info.DirectionCount > 0) packet[61] = (byte)active.Direction;
            packet[62] = (byte)state.Brightness;
            if (info.HasSpeed) packet[63] = (byte)active.Speed;
            return packet;
        }

        internal static byte[] NewPacket(params byte[] head)
        {
            var packet = new byte[PacketLength];
            head.CopyTo(packet, 0);
            return packet;
        }

        private static void WriteColor(byte[] packet, int offset, Rgb color)
        {
            packet[offset] = color.R;
            packet[offset + 1] = color.G;
            packet[offset + 2] = color.B;
        }

        /// <summary>Sends the lighting. Takes about a third of a second.</summary>
        /// <exception cref="KeyboardException">The keyboard refused the transfer or did not confirm it.</exception>
        public static void Write(IKeyboardChannel channel, LightingState state)
        {
            Write(channel, state, Thread.Sleep);
        }

        public static void Write(IKeyboardChannel channel, LightingState state, Action<int> pause)
        {
            IList<byte[]> packets = BuildPackets(state);

            bool started = Send(channel, packets[0], pause);
            pause(9);
            if (!started || !Confirmed(channel, CommandStart))
                throw new KeyboardException("The keyboard did not answer. Unplug it, plug it in again and retry.");
            pause(24);

            // From here on send everything, even after an error: a partial transfer can stop the keyboard from typing
            bool ok = true;
            for (int i = 1; i < packets.Count; i++) ok &= Send(channel, packets[i], pause);

            if (!ok || !Confirmed(channel, CommandSave))
                throw new KeyboardException("The transfer was interrupted. Try again. If the keyboard stops typing, unplug it and plug it in again.");
        }

        private static bool Send(IKeyboardChannel channel, byte[] packet, Action<int> pause)
        {
            bool ok = channel.Send(packet);
            pause(16);
            return ok;
        }

        internal static bool Confirmed(IKeyboardChannel channel, byte command)
        {
            byte[] reply = channel.Receive();
            return reply != null && reply[0] == Command && reply[1] == command && reply[3] == 0x01;
        }
    }
}
