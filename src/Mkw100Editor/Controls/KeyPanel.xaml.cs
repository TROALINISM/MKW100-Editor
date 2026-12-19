using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Mkw100Editor.Model;

namespace Mkw100Editor.Controls
{
    /// <summary>Chooses what one key does, and edits the macros.</summary>
    public partial class KeyPanel : UserControl
    {
        private const int NewStepDelay = 50;
        private const int LastStepDelay = 100;

        private struct Heard
        {
            public byte Code;
            public bool Down;
            public int Time;
        }

        private readonly KeyListener listener;
        private readonly List<Heard> heard = new List<Heard>();
        private Editor<KeySetup> editor;
        private bool refreshing;
        private bool recording;                 // the listener records a macro, not a single key
        private KeyModifiers held;
        private int selected = -1;
        private KeyActionKind? opened;          // a tab the user opened without choosing anything yet
        private int step = -1;                  // selected step of the macro
        private IList<MacroEvent> shownSteps;

        public KeyPanel()
        {
            refreshing = true;
            InitializeComponent();
            refreshing = false;
            listener = new KeyListener(Hear);

            AddKind(KeyActionKind.Normal, "Normal", "\uE765", "The key does what is printed on it");
            AddKind(KeyActionKind.Key, "Key", "\uE8AB", "Another key or a shortcut");
            AddKind(KeyActionKind.Mouse, "Mouse", "\uE962", "A mouse button or the wheel");
            AddKind(KeyActionKind.Media, "Media", "\uE767", "Volume, music, web and more");
            AddKind(KeyActionKind.Macro, "Macro", "\uE768", "A series of keys and clicks");
            AddKind(KeyActionKind.GameMode, "Game Mode", "\uE7FC", "Turns the keyboard's Game Mode on and off");
            AddKind(KeyActionKind.Off, "Off", "\uE711", "The key does nothing");

            foreach (Shortcut item in KeyNames.Shortcuts)
            {
                Shortcut shortcut = item;
                AddChoice(Shortcuts, "Shortcut", item.Name, () => KeyAction.ForKey(shortcut.Modifiers, shortcut.Code)).ToolTip =
                    KeyNames.OfModifiers(item.Modifiers) + "+" + KeyNames.OfKey(item.Code);
            }
            foreach (NamedCode item in KeyNames.Mouse)
            {
                int code = item.Code;
                AddChoice(MouseButtons, "MouseButton", item.Name, () => KeyAction.ForMouse(code));
            }
            foreach (NamedCode item in KeyNames.Media)
            {
                int code = item.Code;
                AddChoice(MediaButtons, "MediaButton", item.Name, () => KeyAction.ForMedia(code));
            }
            AddClick("Left click", MacroEventKind.Button, 1);
            AddClick("Right click", MacroEventKind.Button, 2);
            AddClick("Middle click", MacroEventKind.Button, 4);
            AddClick("Wheel up", MacroEventKind.Wheel, 1);
            AddClick("Wheel down", MacroEventKind.Wheel, 255);
        }

        /// <summary>The key setup being edited. Set it once.</summary>
        public Editor<KeySetup> Editor
        {
            get { return editor; }
            set
            {
                editor = value;
                editor.Changed += delegate { ShowSetup(); };
                ShowSetup();
            }
        }

        /// <summary>Position of the chosen key, or -1.</summary>
        public int Selected
        {
            get { return selected; }
            set
            {
                StopListening();
                selected = value;
                opened = null;
                step = -1;
                ShowSetup();
            }
        }

        private KeyAction Current { get { return selected < 0 ? KeyAction.Normal : editor.State.Actions[selected]; } }
        private Macro CurrentMacro { get { return Current.Kind == KeyActionKind.Macro ? editor.State.FindMacro(Current.Macro) : null; } }

        internal bool IsListening { get { return listener.IsOn; } }

        // ---- Building the choices ----

        private void AddKind(KeyActionKind kind, string name, string icon, string description)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new TextBlock { Style = (Style)FindResource("Icon"), Text = icon, FontSize = 15, Margin = new Thickness(0, 0, 10, 0) });
            content.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
            var button = new RadioButton
            {
                GroupName = "KeyKind", Content = content, Style = (Style)FindResource("Choice"), ToolTip = description, Tag = kind,
                Height = 44, Margin = new Thickness(4, 0, 4, 0)
            };
            AutomationProperties.SetName(button, name);
            button.Checked += delegate { if (!refreshing) Open(kind); };
            Kinds.Children.Add(button);
        }

        private RadioButton AddChoice(Panel panel, string group, string name, Func<KeyAction> action)
        {
            var button = new RadioButton
            {
                GroupName = group, Content = name, Style = (Style)FindResource("Choice"), Tag = action(),
                Height = 38, Margin = new Thickness(3)
            };
            button.Checked += delegate { if (!refreshing) Assign(action()); };
            panel.Children.Add(button);
            return button;
        }

        private void AddClick(string name, MacroEventKind kind, byte code)
        {
            var item = new MenuItem { Header = name };
            item.Click += delegate
            {
                var events = new List<MacroEvent> { new MacroEvent(kind, code, true, NewStepDelay) };
                if (kind == MacroEventKind.Button) events.Add(new MacroEvent(kind, code, false, NewStepDelay));
                // After the selected step, or at the end
                int at = step >= 0 ? step + 1 : CurrentMacro.Events.Count;
                ChangeMacro(m => m.WithEvents(m.Events.Take(at).Concat(events).Concat(m.Events.Skip(at))));
            };
            ClickMenu.Items.Add(item);
        }

        // ---- Showing ----

        private void ShowSetup()
        {
            refreshing = true;
            KeyAction action = Current;
            KeyActionKind kind = opened ?? action.Kind;
            bool chosen = selected >= 0;

            Kinds.IsEnabled = chosen;
            foreach (RadioButton button in Kinds.Children) button.IsChecked = chosen && kind.Equals(button.Tag);

            string name = chosen ? KeyNames.OfPosition(KeyLayout.Find(selected)) : "";
            Message.Text = !chosen ? "Click a key on the picture to change what it does."
                : kind == KeyActionKind.Normal ? name + " works as usual."
                : kind == KeyActionKind.GameMode ? name + " turns Game Mode on and off.\nWhile it is on, the keyboard ignores both Windows keys. This works without the editor."
                : kind == KeyActionKind.Off ? name + " does nothing." : "";
            KeyChoice.Visibility = Visible(chosen && kind == KeyActionKind.Key);
            MouseChoice.Visibility = Visible(chosen && kind == KeyActionKind.Mouse);
            MediaChoice.Visibility = Visible(chosen && kind == KeyActionKind.Media);
            MacroChoice.Visibility = Visible(chosen && kind == KeyActionKind.Macro);

            ShowCapture();
            foreach (ToggleButton button in Modifiers.Children)
                button.IsChecked = action.Kind == KeyActionKind.Key && (action.Modifiers & (KeyModifiers)button.Tag) != 0;
            foreach (RadioButton button in Shortcuts.Children.OfType<RadioButton>().Concat(MouseButtons.Children.OfType<RadioButton>())
                .Concat(MediaButtons.Children.OfType<RadioButton>()))
                button.IsChecked = action.SameAs((KeyAction)button.Tag);

            ShowMacros(action);
            refreshing = false;
        }

        private void ShowCapture()
        {
            bool waiting = listener.IsOn && !recording;
            CaptureButton.BorderBrush = (Brush)FindResource(waiting ? "Accent" : "LineStrong");
            CaptureButton.Content = waiting ? "Press a key\u2026"
                : Current.Kind == KeyActionKind.Key ? KeyNames.Label(Current, editor.State).Replace("\n", "+")
                : "Click, then press a key";
        }

        private void ShowMacros(KeyAction action)
        {
            Macro current = CurrentMacro;
            MacroList.Children.Clear();
            foreach (Macro item in editor.State.Macros)
            {
                Guid id = item.Id;
                string name = item.Name.Trim().Length == 0 ? "Macro" : item.Name;
                var button = new RadioButton
                {
                    GroupName = "Macro", Style = (Style)FindResource("Choice"), Height = 30, Margin = new Thickness(0, 0, 4, 4),
                    Padding = new Thickness(10, 0, 10, 0), HorizontalContentAlignment = HorizontalAlignment.Left,
                    Content = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis },
                    IsChecked = item == current
                };
                AutomationProperties.SetName(button, name);
                button.Checked += delegate
                {
                    if (refreshing) return;
                    step = -1;
                    Assign(KeyAction.ForMacro(id, Current.Mode));
                };
                MacroList.Children.Add(button);
            }

            MacroEditor.Visibility = ModePanel.Visibility = Visible(current != null);
            foreach (RadioButton button in Modes.Children) button.IsChecked = action.Mode.Equals(button.Tag);
            if (current == null) return;

            // Not while the user types, so that the cursor stays where it is
            if (MacroName.Text != current.Name) MacroName.Text = current.Name;
            ShowSteps(current);
        }

        private void ShowSteps(Macro macro)
        {
            if (step >= macro.Events.Count) step = -1;
            bool busy = listener.IsOn && recording;
            RecordButton.Content = busy ? "Stop" : "Record";
            RecordButton.BorderBrush = (Brush)FindResource(busy ? "Accent" : "Line");
            ClickButton.IsEnabled = MacroName.IsEnabled = !busy;

            StepsMessage.Text = busy ? "Recording: " + heard.Count + (heard.Count == 1 ? " step" : " steps") + ". Press Stop when you are done."
                : macro.Events.Count == 0 ? "Press Record and type." : "";
            if (busy || shownSteps != macro.Events)
            {
                shownSteps = busy ? null : macro.Events;
                int count = busy ? 0 : macro.Events.Count;
                // Keeps the buttons, because one of them may be in the middle of a click
                while (Steps.Children.Count > count) Steps.Children.RemoveAt(Steps.Children.Count - 1);
                while (Steps.Children.Count < count) Steps.Children.Add(NewStep(Steps.Children.Count));
                for (int i = 0; i < count; i++) Describe((RadioButton)Steps.Children[i], macro.Events[i]);
            }
            for (int i = 0; i < Steps.Children.Count; i++) ((RadioButton)Steps.Children[i]).IsChecked = i == step;

            bool any = !busy && macro.Events.Count > 0;
            Delay.IsEnabled = SameDelayButton.IsEnabled = any;
            RemoveButton.IsEnabled = any && step >= 0;
            DelayLabel.Text = step >= 0 ? "Wait after this step" : "Wait after a step";
            int shown = any ? macro.Events[Math.Max(0, step)].Delay : NewStepDelay;
            Delay.Text = shown.ToString(CultureInfo.CurrentCulture);
        }

        private void Describe(RadioButton button, MacroEvent item)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            string arrow = item.Kind == MacroEventKind.Wheel ? "" : item.Down ? " \u2193" : " \u2191";
            content.Children.Add(new TextBlock { Text = KeyNames.OfEvent(item) + arrow });
            content.Children.Add(new TextBlock
            {
                Text = item.Delay.ToString(CultureInfo.CurrentCulture), Foreground = (Brush)FindResource("TextMuted"),
                FontSize = 11, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            });
            button.Content = content;
            AutomationProperties.SetName(button, KeyNames.OfEvent(item) + (item.Down ? " down" : " up"));
        }

        private RadioButton NewStep(int index)
        {
            var button = new RadioButton
            {
                GroupName = "Step", Style = (Style)FindResource("Choice"), Height = 26, FontSize = 12.5,
                Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(2)
            };
            button.Checked += delegate
            {
                if (refreshing) return;
                step = index;
                ShowSetup();
            };
            return button;
        }

        private static Visibility Visible(bool visible) { return visible ? Visibility.Visible : Visibility.Collapsed; }

        // ---- Choosing ----

        private void Open(KeyActionKind kind)
        {
            StopListening();
            if (kind == KeyActionKind.Normal || kind == KeyActionKind.Off || kind == KeyActionKind.GameMode)
            {
                Assign(kind == KeyActionKind.Off ? KeyAction.Off : kind == KeyActionKind.GameMode ? KeyAction.GameMode : KeyAction.Normal);
                return;
            }
            opened = kind;
            ShowSetup();
        }

        private void Assign(KeyAction action)
        {
            if (selected < 0) return;
            opened = null;
            // Without a change there is no event, but the panel may still show another tab
            if (!editor.Edit(s => s.Actions[selected] = action)) ShowSetup();
        }

        private void OnModifier(object sender, RoutedEventArgs e)
        {
            var button = (ToggleButton)sender;
            var both = (KeyModifiers)button.Tag;
            KeyAction now = Current.Kind == KeyActionKind.Key ? Current : KeyAction.Normal;
            KeyModifiers next = now.Modifiers & ~both;
            // The left one of the two
            if (button.IsChecked == true) next |= both & (KeyModifiers)0x0F;
            Assign(KeyAction.ForKey(next, now.Code));
            if (Current.Kind == KeyActionKind.Normal) Open(KeyActionKind.Key);
        }

        private void OnMode(object sender, RoutedEventArgs e)
        {
            if (refreshing || Current.Kind != KeyActionKind.Macro) return;
            Assign(KeyAction.ForMacro(Current.Macro, (MacroMode)((RadioButton)sender).Tag));
        }

        // ---- Listening to the keyboard ----

        private void OnCapture(object sender, RoutedEventArgs e)
        {
            if (listener.IsOn)
            {
                StopListening();
                return;
            }
            recording = false;
            held = KeyModifiers.None;
            listener.Start();
            ShowCapture();
        }

        private void OnRecord(object sender, RoutedEventArgs e)
        {
            if (listener.IsOn)
            {
                StopListening();
                return;
            }
            recording = true;
            heard.Clear();
            step = -1;
            listener.Start();
            ShowSetup();
        }

        /// <summary>Ends waiting for a key, or ends a recording and keeps it.</summary>
        public void StopListening()
        {
            if (!listener.IsOn) return;
            listener.Stop();
            if (recording && heard.Count > 0 && CurrentMacro != null)
            {
                var events = new List<MacroEvent>();
                for (int i = 0; i < heard.Count; i++)
                {
                    int delay = i + 1 < heard.Count ? unchecked(heard[i + 1].Time - heard[i].Time) : LastStepDelay;
                    events.Add(new MacroEvent(MacroEventKind.Key, heard[i].Code, heard[i].Down, delay));
                }
                heard.Clear();
                ChangeMacro(m => m.WithEvents(m.WithEvents(events).BalancedEvents()));
            }
            ShowSetup();
        }

        internal void Hear(byte code, bool down, int time)
        {
            if (recording)
            {
                // The release of a key that was already down when the recording began
                if (!down && !heard.Any(h => h.Code == code)) return;
                heard.Add(new Heard { Code = code, Down = down, Time = time });
                // Leaves room for the releases
                if (heard.Count >= Macro.MaximumEvents - 20) StopListening();
                else ShowSetup();
                return;
            }

            KeyModifiers modifier = KeyNames.ModifierOf(code);
            if (down && modifier != KeyModifiers.None)
            {
                held |= modifier;
                return;
            }
            if (!down && (modifier & held) == 0) return;
            KeyAction action = KeyAction.ForKey(held, down ? code : 0);
            listener.Stop();
            Assign(action);
        }

        // ---- Macros ----

        private void ChangeMacro(Func<Macro, Macro> change, string mergeKey = null)
        {
            Macro macro = CurrentMacro;
            if (macro != null) editor.Edit(s => s.Replace(change(macro)), mergeKey);
        }

        private void OnNewMacro(object sender, RoutedEventArgs e)
        {
            StopListening();
            int number = 1;
            while (editor.State.Macros.Any(m => m.Name == "Macro " + number)) number++;
            var macro = new Macro(Guid.NewGuid(), "Macro " + number, new MacroEvent[0]);
            opened = null;
            step = -1;
            MacroMode mode = Current.Mode;
            editor.Edit(s =>
            {
                s.Macros.Add(macro);
                s.Actions[selected] = KeyAction.ForMacro(macro.Id, mode);
            });
        }

        private void OnDeleteMacro(object sender, RoutedEventArgs e)
        {
            Macro macro = CurrentMacro;
            if (macro == null) return;
            listener.Stop();
            opened = KeyActionKind.Macro;
            step = -1;
            editor.Edit(s => s.Remove(macro.Id));
        }

        private void OnMacroName(object sender, TextChangedEventArgs e)
        {
            if (!refreshing) ChangeMacro(m => m.WithName(MacroName.Text), "macro name");
        }

        private void OnAddClick(object sender, RoutedEventArgs e)
        {
            ClickMenu.PlacementTarget = ClickButton;
            ClickMenu.Placement = PlacementMode.Bottom;
            ClickMenu.VerticalOffset = 6;
            ClickMenu.IsOpen = true;
        }

        private bool ReadDelay(out int delay)
        {
            return int.TryParse(Delay.Text.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out delay) && delay > 0;
        }

        private void OnDelayKey(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            ChangeDelay();
        }

        private void OnDelayLeft(object sender, KeyboardFocusChangedEventArgs e) { ChangeDelay(); }

        private void ChangeDelay()
        {
            int delay;
            if (step < 0 || CurrentMacro == null) return;
            if (ReadDelay(out delay)) ChangeMacro(m => m.WithEvents(m.Events.Select((item, i) => i == step ? item.WithDelay(delay) : item)));
            ShowSetup();
        }

        private void OnSameDelay(object sender, RoutedEventArgs e)
        {
            int delay;
            if (ReadDelay(out delay)) ChangeMacro(m => m.WithEvents(m.Events.Select(item => item.WithDelay(delay))));
            ShowSetup();
        }

        private void OnRemoveStep(object sender, RoutedEventArgs e)
        {
            if (step < 0 || CurrentMacro == null) return;
            int index = step;
            step = -1;
            ChangeMacro(m => m.Without(index));
        }
    }
}
