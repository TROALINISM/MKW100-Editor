using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mkw100Editor.Device;
using Mkw100Editor.Model;

namespace Mkw100Editor.Tests
{
    /// <summary>
    /// The files in Golden hold the packets of the first version of this program, which was confirmed on a real keyboard.
    /// </summary>
    internal static class ProtocolTests
    {
        private static readonly Rgb[] StackingColors =
        {
            new Rgb(1, 2, 3), new Rgb(4, 5, 6), new Rgb(7, 8, 9), new Rgb(10, 11, 12), new Rgb(13, 14, 15)
        };

        public static void WaveMatchesGolden() { CompareWithGolden("wave", EffectId.Wave, 4, 2, Direction.Down); }
        public static void StackingMatchesGolden() { CompareWithGolden("stacking", EffectId.Stacking, 3, 4, Direction.Left, StackingColors); }
        public static void SolidMatchesGolden() { CompareWithGolden("solid", EffectId.Solid, 5, 1, Direction.Right, new Rgb(200, 100, 50)); }
        public static void CycleMatchesGolden() { CompareWithGolden("cycle", EffectId.Cycle, 2, 5, Direction.Right); }
        public static void PaintMatchesGolden() { CompareWithGolden("paint", EffectId.Paint, 1, 1, Direction.Right); }

        public static void BreathingMatchesGolden()
        {
            CompareWithGolden("breathing", EffectId.Breathing, 4, 4, Direction.Right, new Rgb(0, 255, 0));
        }

        private static void CompareWithGolden(string name, EffectId effect, int brightness, int speed, Direction direction, params Rgb[] colors)
        {
            var state = new LightingState { Effect = effect, Brightness = brightness };
            state.Active.Speed = speed;
            state.Active.Direction = direction;
            state.Active.Colors = colors;
            for (int i = 0; i < state.Keys.Length; i++) state.Keys[i] = new Rgb((byte)i, (byte)(255 - i), (byte)(i * 7 % 256));

            string[] expected = ReadGolden(name + ".txt");
            string[] actual = LightingProtocol.BuildPackets(state).Select(p => string.Concat(p.Select(b => b.ToString("X2")))).ToArray();
            Check.Equal(17, actual.Length, "packets");
            for (int i = 0; i < expected.Length; i++) Check.Equal(expected[i], actual[i], name + " packet " + (i + 1));
        }

        private static string[] ReadGolden(string name)
        {
            using (var reader = new StreamReader(typeof(ProtocolTests).Assembly.GetManifestResourceStream(name)))
                return reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public static void WriteSendsEverythingInOrderWithPauses()
        {
            var channel = new FakeChannel();
            int waited = 0;
            LightingProtocol.Write(channel, new LightingState(), ms => waited += ms);
            Check.Equal(17, channel.Sent.Count, "packets sent");
            Check.Equal(17 * 16 + 9 + 24, waited, "milliseconds of pauses");
        }

        public static void WriteStopsWhenTheStartIsNotConfirmed()
        {
            var channel = new FakeChannel { Silent = true };
            Check.Throws<KeyboardException>(() => LightingProtocol.Write(channel, new LightingState(), ms => { }));
            Check.Equal(1, channel.Sent.Count, "packets sent");
        }

        public static void WriteFinishesTheTransferEvenIfAPacketFails()
        {
            var channel = new FakeChannel { FailingPacket = 5 };
            Check.Throws<KeyboardException>(() => LightingProtocol.Write(channel, new LightingState(), ms => { }));
            Check.Equal(17, channel.Sent.Count, "packets sent");
        }

        private sealed class FakeChannel : IKeyboardChannel
        {
            public readonly List<byte[]> Sent = new List<byte[]>();
            public bool Silent;
            public int FailingPacket = -1;

            public bool Send(byte[] packet)
            {
                Sent.Add(packet);
                return Sent.Count != FailingPacket;
            }

            public void SendNoise() { Sent.Add(new byte[0]); }

            public byte[] Receive()
            {
                if (Silent) return null;
                byte[] last = Sent[Sent.Count - 1];
                var reply = new byte[64];
                reply[0] = last[0];
                reply[1] = last[1];
                reply[3] = 1;
                return reply;
            }
        }
    }
}
