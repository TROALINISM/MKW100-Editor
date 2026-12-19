using System;
using System.Threading;

namespace Mkw100Editor.Device
{
    /// <summary>
    /// Reads what the keyboard has stored. NGENUITY never does this; the commands come from the keyboard's firmware,
    /// see docs/PROTOCOL.md.
    /// </summary>
    internal static class KeyboardMemory
    {
        public const byte CommandKeys = 0x07;
        public const byte CommandLighting = 0x09;
        public const byte CommandMacros = 0x0B;
        private const byte CommandEnd = 0x02;
        private const int Attempts = 3;

        /// <exception cref="KeyboardException">The keyboard did not answer, or the data arrived damaged.</exception>
        public static byte[] Read(IKeyboardChannel channel, byte command, int packets, Action<int> pause)
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                byte[] data = TryRead(channel, command, packets, pause);
                if (data != null) return data;
                pause(50);
            }
            throw new KeyboardException("The keyboard could not be read. Unplug it, plug it in again and retry.");
        }

        private static byte[] TryRead(IKeyboardChannel channel, byte command, int packets, Action<int> pause)
        {
            byte[] start = LightingProtocol.NewPacket(LightingProtocol.Command, command);
            start[8] = (byte)packets;
            channel.Send(start);
            pause(20);
            if (!LightingProtocol.Confirmed(channel, command)) return null;
            pause(10);

            // Goes on after an error, so that the keyboard does not wait for the rest
            var data = new byte[packets * LightingProtocol.PacketLength];
            bool ok = true;
            uint sum = 0;
            for (int i = 0; i < packets; i++)
            {
                byte[] packet = channel.Receive();
                pause(8);
                if (packet == null) { ok = false; continue; }
                packet.CopyTo(data, i * LightingProtocol.PacketLength);
                foreach (byte value in packet) sum += value;
            }

            // The answer to the last command holds the sum of all bytes the keyboard sent
            channel.Send(LightingProtocol.NewPacket(LightingProtocol.Command, CommandEnd));
            pause(20);
            byte[] reply = channel.Receive();
            return ok && reply != null && reply[0] == LightingProtocol.Command && reply[1] == CommandEnd && reply[3] == 0x01
                && BitConverter.ToUInt32(reply, 4) == sum ? data : null;
        }
    }
}
