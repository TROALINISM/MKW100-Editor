using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Mkw100Editor.Device;
using Mkw100Editor.Model;
using Mkw100Editor.Storage;
using Mkw100Editor.Updates;

namespace Mkw100Editor.Tests
{
    /// <summary>Drives the real window, with a fake keyboard and a temporary profile folder.</summary>
    internal static class WindowTests
    {
        private static Application app;

        private sealed class FakeKeyboard : IKeyboardLink
        {
            public volatile string Version = "2102";
            public volatile string Problem;
            public readonly List<LightingState> Written = new List<LightingState>();
            public readonly List<KeySetup> WrittenKeys = new List<KeySetup>();
            public readonly ManualResetEvent Gate = new ManualResetEvent(true);

            public string FindVersion() { return Version; }

            public void Write(LightingState state)
            {
                Gate.WaitOne();
                if (Problem != null) throw new KeyboardException(Problem);
                lock (Written) Written.Add(state);
            }

            public void Write(KeySetup setup)
            {
                Gate.WaitOne();
                if (Problem != null) throw new KeyboardException(Problem);
                lock (WrittenKeys) WrittenKeys.Add(setup);
            }

            public LightingState StoredLighting = new LightingState();
            public KeySetup StoredKeys = new KeySetup();
            public int UnknownKeys;

            public LightingState Read(LightingState current)
            {
                Gate.WaitOne();
                if (Problem != null) throw new KeyboardException(Problem);
                return StoredLighting;
            }

            public KeySetup Read(KeySetup current, out int unknown)
            {
                Gate.WaitOne();
                if (Problem != null) throw new KeyboardException(Problem);
                unknown = UnknownKeys;
                return StoredKeys;
            }
        }

        private static void WithWindow(Action<MainWindow, FakeKeyboard, ProfileStore> test)
        {
            WithWindow(new FakeReleases(), null, null, test);
        }

        private static void WithWindow(FakeReleases releases, string programFile, Action<ProfileStore> prepare,
            Action<MainWindow, FakeKeyboard, ProfileStore> test)
        {
            if (app == null)
            {
                // Application.Run does this in the real program
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                // Not the real App class: its startup code would open the user's own data and keyboard
                app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("/MKW100 Editor;component/Themes/Theme.xaml", UriKind.Relative)
                });
            }
            using (var folder = new TemporaryFolder())
            {
                var keyboard = new FakeKeyboard();
                var store = new ProfileStore(folder.Path);
                if (prepare != null) prepare(store);
                // On screen but out of sight, so that everything is laid out and drawn
                var window = new MainWindow(store, keyboard, new Updater(releases, new Version(1, 0, 0, 0), programFile))
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -5000, Top = -5000, ShowActivated = false, ShowInTaskbar = false, Width = 1240, Height = 860
                };
                window.Show();
                Pump(() => window.ApplyButton.IsEnabled);
                try
                {
                    test(window, keyboard, store);
                }
                finally
                {
                    keyboard.Gate.Set();
                    window.Close();
                }
            }
        }

        // Lets the window work until the condition holds
        private static void Pump(Func<bool> until)
        {
            DateTime limit = DateTime.UtcNow.AddSeconds(10);
            do
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                if (DateTime.UtcNow > limit) throw new Exception("The window did not get ready in time.");
            }
            while (!until());
        }

        private static void Click(ButtonBase button)
        {
            var radio = button as RadioButton;
            if (radio != null) radio.IsChecked = true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        private static void Choose(Panel panel, object tag)
        {
            Click(panel.Children.OfType<RadioButton>().First(b => tag.Equals(b.Tag)));
        }

        private static void ClickText(Panel panel, string text)
        {
            Click(panel.Children.OfType<Button>().First(b => text.Equals(b.Content)));
        }

        private static void Stroke(MainWindow window, bool turnOff, bool box, params int[] keys)
        {
            window.Board.BeginStroke(KeyLayout.Find(keys[0]).Center, turnOff, box);
            foreach (int key in keys.Skip(1)) window.Board.ContinueStroke(KeyLayout.Find(key).Center);
            window.Board.EndStroke();
        }

        public static void EveryEffectShowsItsOwnSettings()
        {
            WithWindow((window, keyboard, store) =>
            {
                foreach (EffectInfo info in EffectInfo.All)
                {
                    Choose(window.Effects, info.Id);
                    Pump(() => true);
                    bool paint = info.Id == EffectId.Paint;
                    Check.Equal(info.Id, window.Lighting.Effect, "effect");
                    Check.Equal(info.HasSpeed, window.SpeedPanel.IsVisible, info.Name + " speed");
                    Check.Equal(info.DirectionCount > 0, window.DirectionPanel.IsVisible, info.Name + " direction");
                    Check.Equal(info.DirectionCount, window.Directions.Children.OfType<RadioButton>().Count(b => b.IsVisible), info.Name + " arrows");
                    Check.Equal(paint || info.ColorCount > 0, window.ColorPanel.IsVisible, info.Name + " colors");
                    Check.Equal(paint, window.GroupPanel.IsVisible, info.Name + " groups");
                    if (!paint) Check.Equal(info.ColorCount, window.Slots.Children.Count, info.Name + " slots");
                }
            });
        }

        public static void TheArrowsMeanWhatTheySay()
        {
            WithWindow((window, keyboard, store) =>
            {
                Choose(window.Effects, EffectId.Wave);
                foreach (RadioButton arrow in window.Directions.Children)
                {
                    Click(arrow);
                    string expected = new Dictionary<string, string> { { "\u2190", "Left" }, { "\u2191", "Up" }, { "\u2193", "Down" }, { "\u2192", "Right" } }[(string)arrow.Content];
                    Check.Equal(expected, window.Lighting.Active.Direction.ToString(), "direction");
                }
            });
        }

        public static void PaintingWorksLikeABrush()
        {
            WithWindow((window, keyboard, store) =>
            {
                Choose(window.Effects, EffectId.Paint);
                var red = new Rgb(255, 0, 0);

                // A fast drag from A to ; must not skip the keys in between
                Stroke(window, false, false, 56, 65);
                for (int key = 56; key <= 65; key++) Check.Equal(red, window.Lighting.Keys[key], "key " + key);
                Check.True(window.Lighting.Keys[66].IsBlack && window.Lighting.Keys[38].IsBlack, "other keys stay off");

                Stroke(window, true, false, 57);
                Check.True(window.Lighting.Keys[57].IsBlack, "right button turns off");

                Click(window.UndoButton);
                Check.Equal(red, window.Lighting.Keys[57], "one undo per stroke");

                // A box from Q to D covers two rows
                Stroke(window, false, true, 38, 58);
                foreach (int key in new[] { 38, 39, 40, 56, 57, 58 }) Check.Equal(red, window.Lighting.Keys[key], "boxed key " + key);

                // Escape drops a stroke
                LightingState before = window.Lighting;
                window.Board.BeginStroke(KeyLayout.Find(1).Center, false, false);
                Check.True(window.Board.CancelStroke(), "stroke was running");
                Check.True(before.SameAs(window.Lighting), "nothing painted");
            });
        }

        public static void GroupsAndFills()
        {
            WithWindow((window, keyboard, store) =>
            {
                Choose(window.Effects, EffectId.Paint);
                foreach (FillStyle style in Enum.GetValues(typeof(FillStyle)))
                {
                    Choose(window.Fills, style);
                    ClickText(window.Groups, "All keys");
                    Check.True(KeyLayout.Indices(null).All(i => !window.Lighting.Keys[i].IsBlack), style + " paints all keys");
                }
                Choose(window.Fills, FillStyle.Gradient);
                Check.Equal(2, window.Slots.Children.Count, "gradient colors");
                Check.True(window.SwapButton.Visibility == Visibility.Visible, "swap button");

                // The second slot changes the second color
                Click((RadioButton)window.Slots.Children[1]);
                window.Picker.Hex.Text = "#00FF00";
                window.Picker.Hex.RaiseEvent(new System.Windows.Input.KeyEventArgs(
                    System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, System.Windows.Input.Key.Enter)
                    { RoutedEvent = UIElement.KeyDownEvent });
                ClickText(window.Groups, "Numbers");
                Check.Equal(new Rgb(255, 0, 0), window.Lighting.Keys[20], "first color");
                Check.Equal(new Rgb(0, 255, 0), window.Lighting.Keys[29], "second color");
            });
        }

        public static void EffectColorsAndSliders()
        {
            WithWindow((window, keyboard, store) =>
            {
                Choose(window.Effects, EffectId.Stacking);
                Click((RadioButton)window.Slots.Children[3]);
                Click(window.Picker.Swatches.Children.OfType<Button>().First());
                Check.Equal(new Rgb(255, 0, 0), window.Lighting.Active.Colors[3], "color 4");

                Choose(window.Effects, EffectId.Solid);
                Check.Equal(1, window.Slots.Children.Count, "solid has one color");
                window.BrightnessSlider.Value = 2;
                Check.Equal(2, window.Lighting.Brightness, "brightness");
                Choose(window.Effects, EffectId.Wave);
                window.SpeedSlider.Value = 5;
                Check.Equal(5, window.Lighting.Active.Speed, "speed");
            });
        }

        public static void ApplyStoresAndReportsIt()
        {
            WithWindow((window, keyboard, store) =>
            {
                Choose(window.Effects, EffectId.Breathing);
                Click(window.ApplyButton);
                Check.True(!window.ApplyButton.IsEnabled, "no second transfer at the same time");
                Pump(() => window.ApplyButton.IsEnabled);
                Check.Equal(1, keyboard.Written.Count, "transfers");
                Check.Equal(EffectId.Breathing, keyboard.Written[0].Effect, "effect sent");
                Check.True(window.Status.Text.StartsWith("The keyboard has this lighting", StringComparison.Ordinal), window.Status.Text);

                Choose(window.Effects, EffectId.Cycle);
                Check.True(window.Status.Text.Contains("not on the keyboard"), window.Status.Text);

                keyboard.Problem = "Broken cable.";
                Click(window.ApplyButton);
                Pump(() => window.ApplyButton.IsEnabled);
                Check.Equal("Broken cable.", window.Status.Text, "problem");
            });
        }

        public static void ReadingShowsWhatTheKeyboardHas()
        {
            WithWindow((window, keyboard, store) =>
            {
                Choose(window.Effects, EffectId.Solid);
                keyboard.StoredLighting.Effect = EffectId.Breathing;
                keyboard.Gate.Reset();
                Click(window.ReadButton);
                Check.True(!window.ApplyButton.IsEnabled && !window.Board.IsEnabled, "locked while reading");
                keyboard.Gate.Set();
                Pump(() => window.ReadButton.IsEnabled);
                Check.True(window.Board.IsEnabled, "unlocked");
                Check.Equal(EffectId.Breathing, window.Lighting.Effect, "effect read");
                Check.True(window.Status.Text.StartsWith("The keyboard has this lighting", StringComparison.Ordinal), window.Status.Text);
                Click(window.UndoButton);
                Check.Equal(EffectId.Solid, window.Lighting.Effect, "undo");

                Click(window.KeysMode);
                keyboard.StoredKeys.Actions[113] = KeyAction.GameMode;
                Click(window.ReadButton);
                Pump(() => window.ReadButton.IsEnabled);
                Check.Equal(KeyActionKind.GameMode, window.KeyAssignments.Actions[113].Kind, "key read");
                Check.True(window.Status.Text.StartsWith("The keyboard has these keys", StringComparison.Ordinal), window.Status.Text);
                Check.Equal(0, keyboard.Written.Count + keyboard.WrittenKeys.Count, "reading writes nothing");

                keyboard.UnknownKeys = 2;
                Click(window.ReadButton);
                Pump(() => window.ReadButton.IsEnabled);
                Check.True(window.Status.Text.StartsWith("2 keys do something", StringComparison.Ordinal), window.Status.Text);

                keyboard.Problem = "Broken cable.";
                Click(window.ReadButton);
                Pump(() => window.ReadButton.IsEnabled);
                Check.Equal("Broken cable.", window.Status.Text, "problem");

                window.Keys.Selected = 115;
                Choose(window.Keys.Kinds, KeyActionKind.GameMode);
                Check.Equal("Game\nMode", window.Board.KeyLabels[115], "label");
            });
        }

        public static void ClosingWaitsForTheTransfer()
        {
            WithWindow((window, keyboard, store) =>
            {
                bool closed = false;
                window.Closed += delegate { closed = true; };
                keyboard.Gate.Reset();
                Click(window.ApplyButton);
                window.Close();
                Pump(() => true);
                Check.True(!closed, "still open during the transfer");
                keyboard.Gate.Set();
                Pump(() => closed);
                Check.Equal(1, keyboard.Written.Count, "transfers");
            });
        }

        public static void ProfilesSaveAndLoad()
        {
            WithWindow((window, keyboard, store) =>
            {
                Choose(window.Effects, EffectId.Solid);
                window.NewName.Text = "bad:name";
                Click(window.SaveButton);
                Check.True(window.NameProblem.Text.Length > 0, "problem shown");
                window.NewName.Text = "Mine";
                Click(window.SaveButton);
                Check.True(store.Exists("Mine"), "saved");
                Check.Equal("Mine", window.ProfileName.Text, "shown name");

                Choose(window.Effects, EffectId.Wave);
                Check.Equal("Mine (edited)", window.ProfileName.Text, "shown name after a change");

                Click(window.ProfileButton);
                var row = (DockPanel)window.ProfileList.Children[0];
                Click(row.Children.OfType<Button>().Last());
                Check.Equal(EffectId.Solid, window.Lighting.Effect, "loaded");
                Check.Equal("Mine", window.ProfileName.Text, "shown name after loading");

                store.Save("Other", new LightingState());
                window.NewName.Text = "Other";
                Check.Equal("Replace", (string)window.SaveButton.Content, "warns before replacing");

                File.WriteAllText(Path.Combine(store.PrepareFolder(), "Broken.json"), "x");
                Click(window.ProfileButton);
                row = (DockPanel)window.ProfileList.Children[0];
                Click(row.Children.OfType<Button>().Last());
                Check.True(window.Status.Text.StartsWith("Could not open", StringComparison.Ordinal), window.Status.Text);
                Check.Equal(EffectId.Solid, window.Lighting.Effect, "a broken profile changes nothing");
            });
        }

        private static void Choose(MenuItem item)
        {
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }

        public static void AnUpdateIsOfferedAndInstalled()
        {
            using (var folder = new TemporaryFolder())
            {
                string program = Path.Combine(folder.Path, "Editor.exe");
                File.WriteAllText(program, "old version");
                FakeReleases releases = FakeReleases.WithThisProgram();
                WithWindow(releases, program, null, (window, keyboard, store) =>
                {
                    Pump(() => window.UpdateButton.IsVisible && window.UpdateButton.IsEnabled);
                    Check.Equal("Update to " + releases.Latest.Name, (string)window.UpdateButton.Content, "button");
                    Check.True(!window.Status.Text.Contains("available"), "an automatic check is quiet");

                    releases.Problem = "No network.";
                    Click(window.UpdateButton);
                    Pump(() => window.UpdateButton.IsEnabled);
                    Check.Equal("Could not update. No network.", window.Status.Text, "problem");
                    Check.True(!window.RestartAfterClose, "no restart after a problem");

                    // Started during a transfer, the restart has to wait for it
                    releases.Problem = null;
                    bool closed = false;
                    window.Closed += delegate { closed = true; };
                    keyboard.Gate.Reset();
                    Click(window.ApplyButton);
                    Click(window.UpdateButton);
                    Pump(() => window.RestartAfterClose);
                    Check.True(!closed, "still open during the transfer");
                    keyboard.Gate.Set();
                    Pump(() => closed);
                    Check.Equal(1, keyboard.Written.Count, "transfers");
                    Check.True(File.ReadAllBytes(program).SequenceEqual(releases.Program), "new version is in place");
                });
            }
        }

        public static void AboutOpensAndCloses()
        {
            WithWindow((window, keyboard, store) =>
            {
                Choose(window.AboutItem);
                Pump(() => window.About.IsVisible);
                Check.Equal("Version 1.0.0", window.AboutVersion.Text, "version");
                window.RaiseEvent(new System.Windows.Input.KeyEventArgs(
                    System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, System.Windows.Input.Key.Escape)
                    { RoutedEvent = UIElement.PreviewKeyDownEvent });
                Pump(() => !window.About.IsVisible);
                Choose(window.AboutItem);
                Click(window.CloseAboutButton);
                Pump(() => !window.About.IsVisible);
            });
        }

        public static void AutomaticChecksCanBeTurnedOff()
        {
            FakeReleases releases = FakeReleases.WithThisProgram();
            WithWindow(releases, null, s => s.SaveAutomaticUpdates(false), (window, keyboard, store) =>
            {
                Check.True(!window.AutomaticItem.IsChecked, "menu shows the choice");
                Check.True(window.CheckItem.IsEnabled, "no check is running");
                Check.Equal(0, releases.Checks, "checks while turned off");

                // Asking still works
                Choose(window.CheckItem);
                Pump(() => window.CheckItem.IsEnabled);
                Check.Equal(1, releases.Checks, "checks after asking");
                Check.True(window.Status.Text.Contains("is available"), window.Status.Text);

                releases.Latest = null;
                Choose(window.CheckItem);
                Pump(() => window.CheckItem.IsEnabled);
                Check.True(window.Status.Text.StartsWith("You have the latest version", StringComparison.Ordinal), window.Status.Text);
                Check.True(!window.UpdateButton.IsVisible, "no button without an update");

                releases.Problem = "No network.";
                Choose(window.CheckItem);
                Pump(() => window.CheckItem.IsEnabled);
                Check.Equal("Could not check for updates. No network.", window.Status.Text, "problem");

                window.AutomaticItem.IsChecked = true;
                Choose(window.AutomaticItem);
                Check.True(store.LoadAutomaticUpdates(), "choice is remembered");
                Pump(() => window.CheckItem.IsEnabled);
                Check.Equal(4, releases.Checks, "turning it on checks right away");
            });
        }

        private static void Press(MainWindow window, params byte[] keys)
        {
            int time = 1000;
            foreach (byte key in keys) window.Keys.Hear(key, true, time += 40);
            foreach (byte key in keys.Reverse()) window.Keys.Hear(key, false, time += 60);
        }

        public static void KeysGetNewJobs()
        {
            WithWindow((window, keyboard, store) =>
            {
                Click(window.KeysMode);
                Check.True(window.Keys.IsVisible && !window.Effects.IsVisible && !window.EffectSettings.IsVisible, "keys replace the effects");
                Check.True(!window.Keys.Kinds.IsEnabled, "no key is chosen yet");

                window.Keys.Selected = 113;
                Choose(window.Keys.Kinds, KeyActionKind.Key);
                Check.True(window.KeyAssignments.IsNormal, "opening a tab changes nothing");
                Click(window.Keys.CaptureButton);
                Check.True(window.Keys.IsListening, "listening");
                window.Keys.Hear(0xE0, true, 0);
                window.Keys.Hear(0x06, true, 0);
                Check.True(!window.Keys.IsListening, "done after one key");
                Check.True(window.KeyAssignments.Actions[113].SameAs(KeyAction.ForKey(KeyModifiers.LeftCtrl, 6)), "Ctrl+C");
                Check.Equal("Ctrl\nC", window.Board.KeyLabels[113], "label on the picture");

                // Only a modifier
                Click(window.Keys.CaptureButton);
                window.Keys.Hear(0xE1, true, 0);
                window.Keys.Hear(0xE1, false, 0);
                Check.True(window.KeyAssignments.Actions[113].SameAs(KeyAction.ForKey(KeyModifiers.LeftShift, 0)), "Shift");

                ToggleButton shift = window.Keys.Modifiers.Children.OfType<ToggleButton>().ElementAt(1);
                Check.True(shift.IsChecked == true, "Shift is on");
                shift.IsChecked = false;
                Click(shift);
                Check.True(window.KeyAssignments.IsNormal, "nothing left");
                Pump(() => true);
                Check.True(window.Keys.KeyChoice.IsVisible, "the tab stays");

                Click(window.Keys.Shortcuts.Children.OfType<RadioButton>().ElementAt(1));
                Choose(window.Keys.Kinds, KeyActionKind.Media);
                Click(window.Keys.MediaButtons.Children.OfType<RadioButton>().First());
                Check.Equal(KeyActionKind.Media, window.KeyAssignments.Actions[113].Kind, "media");
                Click(window.UndoButton);
                Check.True(window.KeyAssignments.Actions[113].SameAs(KeyAction.ForKey(KeyModifiers.LeftCtrl, 0x19)), "undo");
                Choose(window.Keys.Kinds, KeyActionKind.Off);
                Check.Equal("Off", window.Board.KeyLabels[113], "off");
                Choose(window.Keys.Kinds, KeyActionKind.Normal);
                Check.True(window.KeyAssignments.IsNormal && window.Board.KeyLabels.Count == 0, "normal");

                Click(window.LightingMode);
                Check.True(window.Board.KeyLabels == null && window.Effects.IsVisible && !window.Keys.IsVisible, "lighting again");
                Check.True(!window.UndoButton.IsEnabled, "each side has its own history");
            });
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        public static void RealKeyMessagesAreHeard()
        {
            WithWindow((window, keyboard, store) =>
            {
                IntPtr handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                // A key message as Windows sends it: the scan code is in bits 16 to 23, bit 24 marks an extended key
                Action<int, int, long> post = (message, key, details) => PostMessage(handle, message, new IntPtr(key), new IntPtr(details | 1));
                Click(window.KeysMode);
                window.Keys.Selected = 113;
                Choose(window.Keys.Kinds, KeyActionKind.Key);

                // Alt+F4 must be recorded, not close the window
                Click(window.Keys.CaptureButton);
                post(0x0104, 0x12, 0x38 << 16 | 1 << 29);
                post(0x0104, 0x73, 0x3E << 16 | 1 << 29);
                Pump(() => !window.Keys.IsListening);
                Check.True(window.KeyAssignments.Actions[113].SameAs(KeyAction.ForKey(KeyModifiers.LeftAlt, 0x3D)), "Alt+F4");
                Check.True(window.IsVisible, "window stays open");

                // Windows only reports the release of Print Screen
                Click(window.Keys.CaptureButton);
                post(0x0101, 0x2C, 0x37 << 16 | 1 << 24 | 3L << 30);
                Pump(() => !window.Keys.IsListening);
                Check.True(window.KeyAssignments.Actions[113].SameAs(KeyAction.ForKey(KeyModifiers.None, 0x46)), "Print Screen");
            });
        }

        public static void MacrosAreRecordedAndEdited()
        {
            WithWindow((window, keyboard, store) =>
            {
                Click(window.KeysMode);
                window.Keys.Selected = 115;
                Choose(window.Keys.Kinds, KeyActionKind.Macro);
                Check.True(!window.Keys.MacroEditor.IsVisible, "no macro yet");
                Click(window.Keys.NewMacroButton);
                Pump(() => true);
                Check.Equal("Macro 1", window.Keys.MacroName.Text, "name");
                Check.True(window.Keys.MacroEditor.IsVisible, "editor");

                Click(window.Keys.RecordButton);
                window.Keys.Hear(0x28, false, 990);
                Press(window, 0xE1, 0x04);
                Click(window.Keys.RecordButton);
                Func<Macro> macro = () => window.KeyAssignments.Macros[0];
                Check.Equal("40,60,60,100", string.Join(",", macro().Events.Select(e => e.Delay)), "recorded delays");
                Check.Equal(4, window.Keys.Steps.Children.Count, "steps shown");

                // A click goes after the selected step
                Click((RadioButton)window.Keys.Steps.Children[1]);
                Choose((MenuItem)window.Keys.ClickMenu.Items[0]);
                Check.Equal("Key,Key,Button,Button,Key,Key", string.Join(",", macro().Events.Select(e => e.Kind)), "with a click");

                var step = (RadioButton)window.Keys.Steps.Children[1];
                window.Keys.Delay.Text = "250";
                window.Keys.Delay.RaiseEvent(new System.Windows.Input.KeyEventArgs(
                    System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, System.Windows.Input.Key.Enter)
                    { RoutedEvent = UIElement.KeyDownEvent });
                Check.Equal(250, macro().Events[1].Delay, "delay");
                Check.True(step == window.Keys.Steps.Children[1], "a click on a step survives a new delay");
                window.Keys.Delay.Text = "30";
                Click(window.Keys.SameDelayButton);
                Check.True(macro().Events.All(e => e.Delay == 30), "same delay");
                Click(window.Keys.RemoveButton);
                Check.Equal(4, macro().Events.Count, "a step leaves with its partner");

                window.Keys.MacroName.Text = "Greeting long";
                Check.Equal("Greetin…", window.Board.KeyLabels[115], "label on the picture");
                Choose(window.Keys.Modes, MacroMode.Repeat);
                Check.Equal(MacroMode.Repeat, window.KeyAssignments.Actions[115].Mode, "mode");

                Click(window.Keys.DeleteMacroButton);
                Pump(() => true);
                Check.True(window.KeyAssignments.IsNormal && window.KeyAssignments.Macros.Count == 0, "deleted");
                Check.True(!window.Keys.MacroEditor.IsVisible && window.Keys.MacroChoice.IsVisible, "the tab stays");
                Click(window.UndoButton);
                Check.Equal(1, window.KeyAssignments.Macros.Count, "undo brings it back");
            });
        }

        public static void ApplySendsOnlyWhatIsShown()
        {
            WithWindow(new FakeReleases(), null, s => { var old = new KeySetup(); old.Actions[1] = KeyAction.Off; s.SaveKeys(old); }, (window, keyboard, store) =>
            {
                Check.Equal(KeyActionKind.Off, window.KeyAssignments.Actions[1].Kind, "remembered from last time");
                Click(window.ApplyButton);
                Pump(() => window.ApplyButton.IsEnabled);
                Check.Equal(0, keyboard.WrittenKeys.Count, "the lighting side never sends keys");

                Click(window.KeysMode);
                Check.True(window.Status.Text.StartsWith("Not on the keyboard yet", StringComparison.Ordinal), window.Status.Text);
                Click(window.ApplyButton);
                Pump(() => window.ApplyButton.IsEnabled);
                Check.Equal(1, keyboard.WrittenKeys.Count, "key transfers");
                Check.Equal(1, keyboard.Written.Count, "lighting transfers");
                Check.True(window.Status.Text.StartsWith("The keyboard has these keys", StringComparison.Ordinal), window.Status.Text);

                Choose(window.RestoreItem);
                Pump(() => window.ApplyButton.IsEnabled);
                Check.True(keyboard.WrittenKeys.Count == 2 && keyboard.WrittenKeys[1].IsNormal, "reset sends an empty setup");

                keyboard.Problem = "Broken cable.";
                Click(window.ApplyButton);
                Pump(() => window.ApplyButton.IsEnabled);
                Check.Equal("Broken cable.", window.Status.Text, "problem");
                window.Close();
                Check.True(store.LoadKeys().IsNormal, "saved on closing");
            });
        }

        public static void Screenshots()
        {
            if (Program.ScreenshotFolder == null) return;
            var releases = new FakeReleases();
            WithWindow(releases, null, null, (window, keyboard, store) =>
            {
                foreach (EffectInfo info in EffectInfo.All.Where(i => i.Id != EffectId.Paint))
                {
                    Choose(window.Effects, info.Id);
                    DateTime later = DateTime.UtcNow.AddSeconds(info.Id == EffectId.Breathing ? 1.2 : 2.5);
                    Pump(() => DateTime.UtcNow > later);
                    Save(window.Root, info.Id.ToString().ToLowerInvariant());
                }

                Choose(window.Effects, EffectId.Paint);
                Pump(() => true);
                Save(window.Root, "paint-empty");
                Choose(window.Fills, FillStyle.Gradient);
                window.Picker.Color = new Rgb(0x24, 0x00, 0xC8);
                Click(window.Picker.Swatches.Children.OfType<Button>().ElementAt(9));
                Click((RadioButton)window.Slots.Children[1]);
                Click(window.Picker.Swatches.Children.OfType<Button>().ElementAt(6));
                ClickText(window.Groups, "All keys");
                Choose(window.Fills, FillStyle.Solid);
                Click(window.Picker.Swatches.Children.OfType<Button>().ElementAt(1));
                ClickText(window.Groups, "WASD");
                ClickText(window.Groups, "Arrows");
                Choose(window.Fills, FillStyle.Rainbow);
                ClickText(window.Groups, "Light bar");
                Save(window.Root, "paint-rainbow");
                Choose(window.Fills, FillStyle.Gradient);
                window.NewName.Text = "Sunset";
                Click(window.SaveButton);
                Click(window.ApplyButton);
                Pump(() => window.ApplyButton.IsEnabled);
                Save(window.Root, "paint");

                store.Save("Work", new LightingState());
                Click(window.ProfileButton);
                Save((FrameworkElement)window.ProfilePopup.Child, "menu-profiles");
                window.ProfilePopup.IsOpen = false;
                foreach (Button button in new[] { window.AdjustButton, window.MoreButton })
                {
                    Click(button);
                    Save(button.ContextMenu, "menu-" + button.Name);
                    button.ContextMenu.IsOpen = false;
                }

                window.Width = window.MinWidth;
                window.Height = window.MinHeight;
                Pump(() => true);
                Save(window.Root, "paint-small");
                releases.Latest = FakeReleases.WithThisProgram().Latest;
                window.NewName.Text = "A profile with quite a long name";
                Click(window.SaveButton);
                Choose(window.CheckItem);
                Pump(() => window.CheckItem.IsEnabled);
                Save(window.Root, "update-small");
                Choose(window.AboutItem);
                Save(window.Root, "about-small");
                Click(window.CloseAboutButton);
                window.Width = 1900;
                window.Height = 1040;
                Pump(() => true);
                Save(window.Root, "paint-large");
            });
        }

        public static void KeyScreenshots()
        {
            if (Program.ScreenshotFolder == null) return;
            WithWindow((window, keyboard, store) =>
            {
                Click(window.KeysMode);
                Save(window.Root, "keys-none");
                Action<int, KeyActionKind, Panel, int> give = (key, kind, panel, choice) =>
                {
                    window.Keys.Selected = key;
                    Choose(window.Keys.Kinds, kind);
                    Click(panel.Children.OfType<RadioButton>().ElementAt(choice));
                };
                give(112, KeyActionKind.Media, window.Keys.MediaButtons, 0);
                give(113, KeyActionKind.Media, window.Keys.MediaButtons, 1);
                give(115, KeyActionKind.Media, window.Keys.MediaButtons, 3);
                window.Board.SelectedKey = 115;
                Save(window.Root, "keys-media");
                give(116, KeyActionKind.Mouse, window.Keys.MouseButtons, 4);
                window.Board.SelectedKey = 116;
                Save(window.Root, "keys-mouse");
                window.Keys.Selected = 92;
                Choose(window.Keys.Kinds, KeyActionKind.Off);
                Save(window.Root, "keys-off");
                window.Keys.Selected = 113;
                window.Board.SelectedKey = 113;
                Choose(window.Keys.Kinds, KeyActionKind.GameMode);
                Save(window.Root, "keys-gamemode");
                give(55, KeyActionKind.Key, window.Keys.Shortcuts, 7);
                window.Board.SelectedKey = 55;
                Save(window.Root, "keys-key");
                window.Keys.Selected = 2;
                window.Board.SelectedKey = 2;
                Choose(window.Keys.Kinds, KeyActionKind.Macro);
                Save(window.Root, "keys-macro-none");
                Click(window.Keys.NewMacroButton);
                window.Keys.MacroName.Text = "Hello";
                Click(window.Keys.RecordButton);
                Press(window, 0xE1, 0x0B);
                Save(window.Root, "keys-recording");
                foreach (byte key in new byte[] { 0x08, 0x0F, 0x0F, 0x12, 0x28 }) Press(window, key);
                Click(window.Keys.RecordButton);
                Choose((MenuItem)window.Keys.ClickMenu.Items[0]);
                Click((RadioButton)window.Keys.Steps.Children[2]);
                Save(window.Root, "keys-macro");
                window.Width = window.MinWidth;
                window.Height = window.MinHeight;
                Pump(() => true);
                Save(window.Root, "keys-macro-small");
                window.Keys.Selected = 55;
                window.Board.SelectedKey = 55;
                Save(window.Root, "keys-key-small");
            });
        }

        private static void Save(FrameworkElement element, string name)
        {
            Pump(() => true);
            var picture = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            var background = new DrawingVisual();
            using (DrawingContext dc = background.RenderOpen())
                dc.DrawRectangle((Brush)element.FindResource("Canvas"), null, new Rect(element.RenderSize));
            picture.Render(background);
            picture.Render(element);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using (FileStream file = File.Create(Path.Combine(Program.ScreenshotFolder, name + ".png"))) encoder.Save(file);
        }
    }
}
