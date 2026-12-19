using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mkw100Editor.Device;
using Mkw100Editor.Model;
using Mkw100Editor.Storage;

namespace Mkw100Editor.Tests
{
    /// <summary>
    /// Golden/keys.txt holds what the code of NGENUITY 2.39 sends for the setup below, recorded without a keyboard.
    /// </summary>
    internal static class KeyTests
    {
        private const int Esc = 1, ScrollLock = 113, Pause = 115, NumLock = 32, Caps = 55, W = 39, NumMinus = 122, Num3 = 142, Fn = 96;

        private static MacroEvent Key(byte code, bool down, int delay) { return new MacroEvent(MacroEventKind.Key, code, down, delay); }
        private static MacroEvent Button(byte code, bool down, int delay) { return new MacroEvent(MacroEventKind.Button, code, down, delay); }

        private static KeySetup Sample()
        {
            var one = new Macro(Guid.NewGuid(), "One", new[] { Key(0xE1, true, 50), Key(4, true, 300), Key(4, false, 7), Key(0xE1, false, 100) });
            var two = new Macro(Guid.NewGuid(), "Two", new[]
            {
                Button(1, true, 20), Button(1, false, 21), Button(2, true, 22), Button(2, false, 23), Button(4, true, 24), Button(4, false, 25),
                Button(8, true, 26), Button(8, false, 27), Button(16, true, 28), Button(16, false, 29),
                new MacroEvent(MacroEventKind.Wheel, 1, true, 30), new MacroEvent(MacroEventKind.Wheel, 255, true, 100)
            });
            var setup = new KeySetup();
            setup.Macros.Add(two);
            setup.Macros.Add(new Macro(Guid.NewGuid(), "Not on a key", new[] { Key(5, true, 10), Key(5, false, 10) }));
            setup.Macros.Add(one);
            setup.Actions[Esc] = KeyAction.Off;
            setup.Actions[W] = KeyAction.ForKey(KeyModifiers.LeftCtrl, 6);
            setup.Actions[Caps] = KeyAction.ForKey(KeyModifiers.None, 0xE0);
            setup.Actions[NumLock] = KeyAction.ForMouse(0x03FF);
            setup.Actions[NumMinus] = KeyAction.ForMedia(0xE9);
            setup.Actions[ScrollLock] = KeyAction.ForMedia(0x0223);
            setup.Actions[Pause] = KeyAction.ForMacro(one.Id, MacroMode.Once);
            setup.Actions[Num3] = KeyAction.ForMacro(two.Id, MacroMode.WhileHeld);
            return setup;
        }

        public static void GameModeRoundTrips()
        {
            var setup = new KeySetup();
            setup.Actions[ScrollLock] = KeyAction.GameMode;
            Check.True(setup.SameAs(KeySetupFormat.Parse(KeySetupFormat.Serialize(setup))), "in the file");
            Check.Equal("0200AE00", string.Concat(KeyProtocol.BuildKeyTable(setup).Skip(ScrollLock * 4).Take(4).Select(b => b.ToString("X2"))), "entry");
        }

        public static void MatchesWhatNgenuitySends()
        {
            string[] expected;
            using (var reader = new StreamReader(typeof(KeyTests).Assembly.GetManifestResourceStream("keys.txt")))
                expected = reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            var channel = new FakeChannel();
            KeyProtocol.Write(channel, Sample(), ms => { });
            Check.Equal(expected.Length, channel.Sent.Count, "packets");
            for (int i = 0; i < expected.Length; i++) Check.Equal(expected[i], channel.Sent[i], "packet " + (i + 1));
        }

        public static void AnEmptySetupIsAnEmptyTable()
        {
            var channel = new FakeChannel();
            KeyProtocol.Write(channel, new KeySetup(), ms => { });
            Check.Equal(16, channel.Sent.Count, "packets, without macros");
            for (int i = 4; i < 13; i++) Check.Equal(new string('0', 128), channel.Sent[i], "table packet " + (i - 3));
        }

        public static void StopsBeforeTheDataWhenTheKeyboardRefuses()
        {
            var silent = new FakeChannel { RefusedCommand = 0xAB };
            Check.Throws<KeyboardException>(() => KeyProtocol.Write(silent, Sample(), ms => { }));
            Check.Equal(1, silent.Sent.Count, "packets when nothing answers");

            var refusing = new FakeChannel { RefusedCommand = 0x08 };
            Check.Throws<KeyboardException>(() => KeyProtocol.Write(refusing, new KeySetup(), ms => { }));
            Check.Equal(4, refusing.Sent.Count, "packets when the table is refused");
        }

        public static void FinishesTheTableEvenIfAPacketFails()
        {
            var channel = new FakeChannel { FailingPacket = 7 };
            Check.Throws<KeyboardException>(() => KeyProtocol.Write(channel, new KeySetup(), ms => { }));
            Check.Equal(15, channel.Sent.Count, "packets up to the save command");
        }

        public static void TooManyMacrosSendNothing()
        {
            var setup = new KeySetup();
            int[] keys = KeyLayout.Leds.Where(KeySetup.CanAssign).Select(led => led.Index).Take(3).ToArray();
            foreach (int key in keys)
            {
                var macro = new Macro(Guid.NewGuid(), "Long", Enumerable.Range(0, Macro.MaximumEvents).Select(i => Key(4, i % 2 == 0, 10)));
                setup.Macros.Add(macro);
                setup.Actions[key] = KeyAction.ForMacro(macro.Id, MacroMode.Once);
            }
            var channel = new FakeChannel();
            Check.Throws<KeyboardException>(() => KeyProtocol.Write(channel, setup, ms => { }));
            Check.Equal(0, channel.Sent.Count, "packets");
        }

        public static void OddMacrosAreHarmless()
        {
            // Keys that stay down are released, the last one first
            var macro = new Macro(Guid.NewGuid(), "Held", new[] { Key(0xE0, true, 10), Key(4, true, 10) });
            IList<MacroEvent> events = macro.BalancedEvents();
            Check.Equal(4, events.Count, "steps");
            Check.True(events[2].Code == 4 && !events[2].Down && events[3].Code == 0xE0 && !events[3].Down, "releases");

            // Removing a press removes its release
            var two = new Macro(Guid.NewGuid(), "Two", new[] { Key(4, true, 10), Key(5, true, 10), Key(4, false, 10), Key(5, false, 10) });
            Check.Equal("5,5", string.Join(",", two.Without(0).Events.Select(e => e.Code)), "after removing a press");
            Check.Equal("4,4", string.Join(",", two.Without(3).Events.Select(e => e.Code)), "after removing a release");

            // A macro without steps is not sent
            var setup = new KeySetup();
            setup.Macros.Add(new Macro(Guid.NewGuid(), "Empty", new MacroEvent[0]));
            setup.Actions[W] = KeyAction.ForMacro(setup.Macros[0].Id, MacroMode.Repeat);
            Check.True(KeyProtocol.BuildKeyTable(setup).All(b => b == 0), "key with an empty macro stays normal");

            // NGENUITY never sends a low byte of 0
            byte[] block = KeyProtocol.BuildMacroBlock(new[] { new Macro(Guid.NewGuid(), "Wait", new[] { Key(4, true, 256), Key(4, false, 10) }) });
            Check.Equal(257, block[412] | block[413] << 8, "delay");
        }

        public static void FnAndTheLightBarCannotBeAssigned()
        {
            Check.True(!KeySetup.CanAssign(KeyLayout.Find(Fn)) && !KeySetup.CanAssign(KeyLayout.Find(0)) && !KeySetup.CanAssign(null), "not assignable");
            Check.Equal(103, KeyLayout.Leds.Count(KeySetup.CanAssign), "assignable keys");
            var setup = new KeySetup();
            setup.Actions[Fn] = KeyAction.Off;
            setup.Actions[0] = KeyAction.Off;
            Check.True(KeyProtocol.BuildKeyTable(setup).All(b => b == 0), "never sent");
        }

        public static void ScanCodesFindTheRightKeys()
        {
            Action<int, bool, string> check = (scan, extended, name) => Check.Equal(name, KeyNames.OfKey(KeyNames.FromScanCode(scan, extended)), "scan code " + scan);
            check(0x01, false, "Esc");
            check(0x1E, false, "A");
            check(0x2C, false, "Z");
            check(0x1C, false, "Enter");
            check(0x1C, true, "NumEnter");
            check(0x39, false, "Space");
            check(0x3A, false, "Caps");
            check(0x44, false, "F10");
            check(0x57, false, "F11");
            check(0x58, false, "F12");
            check(0x45, false, "Pause");
            check(0x45, true, "NumLk");
            check(0x37, false, "Num*");
            check(0x37, true, "PrtSc");
            check(0x35, true, "Num/");
            check(0x47, false, "Num7");
            check(0x47, true, "Home");
            check(0x53, false, "Num.");
            check(0x53, true, "Del");
            check(0x52, true, "Ins");
            check(0x48, true, "\u2191");
            check(0x50, true, "\u2193");
            check(0x4B, true, "\u2190");
            check(0x4D, true, "\u2192");
            check(0x1D, false, "Ctrl");
            check(0x1D, true, "RCtrl");
            check(0x36, false, "RShift");
            check(0x38, true, "RAlt");
            check(0x5B, true, "Win");
            check(0x5C, true, "RWin");
            check(0x5D, true, "Menu");
            Check.Equal(0, KeyNames.FromScanCode(0x7F, false), "unknown scan code");
        }

        public static void SetupsRoundTrip()
        {
            KeySetup setup = Sample();
            Check.True(setup.SameAs(KeySetupFormat.Parse(KeySetupFormat.Serialize(setup))), "same setup");
            Check.True(new KeySetup().SameAs(KeySetupFormat.Parse(KeySetupFormat.Serialize(new KeySetup()))), "same empty setup");
            using (var folder = new TemporaryFolder())
            {
                var store = new ProfileStore(Path.Combine(folder.Path, "data"));
                Check.True(store.LoadKeys() == null, "nothing saved yet");
                store.SaveKeys(setup);
                Check.True(setup.SameAs(store.LoadKeys()), "same setup from the store");
                File.WriteAllText(Path.Combine(folder.Path, "data", "keys.json"), "{\"keys\":");
                Check.True(store.LoadKeys() == null, "a broken file is ignored");
            }
        }

        public static void OddSetupsAreCleaned()
        {
            foreach (string text in new[] { "", "hello", "[]", "{}", "null", "5" }) Check.Throws<FormatException>(() => KeySetupFormat.Parse(text));
            KeySetup setup = KeySetupFormat.Parse(
                "{\"keys\":{\"96\":{\"action\":\"Off\"},\"0\":{\"action\":\"Off\"},\"999\":{\"action\":\"Off\"},\"x\":{\"action\":\"Off\"}," +
                "\"39\":{\"action\":\"Mouse\",\"code\":77},\"40\":{\"action\":\"Key\",\"code\":300},\"41\":{\"action\":\"Key\",\"modifiers\":999,\"code\":4}," +
                "\"42\":{\"action\":\"Macro\",\"macro\":\"00000000-0000-0000-0000-000000000001\"},\"43\":{\"action\":\"Fly\"},\"44\":7,\"45\":{\"action\":\"9\"}}," +
                "\"macros\":[5,{\"id\":\"x\"},{\"id\":\"00000000-0000-0000-0000-000000000002\",\"name\":\"M\"," +
                "\"steps\":[[\"Key\",4,true,20],[\"Key\",4000,true,20],[\"Button\",3,true,20],[\"Key\",4],7]}]}");
            Check.True(setup.IsNormal, "no odd actions");
            Check.Equal(1, setup.Macros.Count, "macros");
            Check.Equal(1, setup.Macros[0].Events.Count, "steps");
        }

        public static void AFailedChallengeStopsTheTransfer()
        {
            var channel = new FakeChannel { FailingPacket = 2 };
            var setup = new KeySetup();
            setup.Actions[W] = KeyAction.Off;
            Check.Throws<KeyboardException>(() => KeyProtocol.Write(channel, setup, ms => { }));
            Check.Equal("04AB,RANDOM,0402,0402", string.Join(",", channel.Sent.Select(s => s == "RANDOM" ? s : s.Substring(0, 4))), "packets");
        }

        private sealed class FakeChannel : IKeyboardChannel
        {
            public readonly List<string> Sent = new List<string>();
            public int RefusedCommand = -1;
            public int FailingPacket = -1;
            private byte[] last;

            public bool Send(byte[] packet)
            {
                // The golden files have a word in place of the random packet
                bool challenge = last != null && last[0] == 4 && last[1] == 0xAB;
                last = packet;
                if (challenge) Check.True(packet.Length == 64 && packet[0] != 4, "the challenge is no command");
                Sent.Add(challenge ? "RANDOM" : string.Concat(packet.Select(b => b.ToString("X2"))));
                return Sent.Count != FailingPacket;
            }

            public byte[] Receive()
            {
                var reply = new byte[64];
                reply[0] = last[0];
                reply[1] = last[1];
                reply[3] = (byte)(last[1] == RefusedCommand ? 0 : 1);
                return reply;
            }
        }
    }
}
