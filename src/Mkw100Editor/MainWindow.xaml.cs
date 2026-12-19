using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Mkw100Editor.Controls;
using Mkw100Editor.Device;
using Mkw100Editor.Model;
using Mkw100Editor.Storage;
using Mkw100Editor.Updates;

namespace Mkw100Editor
{
    public partial class MainWindow : Window
    {
        private const string ProjectPage = "https://github.com/TROALINISM/MKW100-Editor";

        private enum Tone { Info, Good, Bad }

        private readonly ProfileStore store;
        private readonly IKeyboardLink keyboard;
        private readonly Updater updater;
        private readonly Editor<LightingState> editor;
        private readonly Editor<KeySetup> keyEditor;
        private readonly PaintBrush brush = new PaintBrush();
        private readonly Dictionary<EffectId, Border> effectIcons = new Dictionary<EffectId, Border>();
        private readonly DispatcherTimer autosave;
        private readonly DispatcherTimer deviceCheck;
        private readonly DispatcherTimer updateCheck;

        private bool refreshing;            // the window is being updated, not the user
        private int slot;                   // color being edited
        private string profile;             // open profile, or null
        private LightingState profileState; // what the profile file holds
        private LightingState applied;      // what this program last stored in the keyboard
        private KeySetup appliedKeys;
        private bool keysUnsaved;
        private bool connected;
        private bool busy;                  // a transfer is running
        private bool closeWhenDone;
        private int deviceCheckNumber;
        private Release update;             // newer version, or null
        private bool updaterBusy;           // checking or downloading
        private bool closed;

        public MainWindow(ProfileStore store, IKeyboardLink keyboard, Updater updater)
        {
            this.store = store;
            this.keyboard = keyboard;
            this.updater = updater;
            editor = new Editor<LightingState>(store.LoadSession() ?? new LightingState());
            keyEditor = new Editor<KeySetup>(store.LoadKeys() ?? new KeySetup());

            refreshing = true;
            InitializeComponent();
            refreshing = false;

            Width = Math.Max(MinWidth, Math.Min(Width, SystemParameters.WorkArea.Width - 40));
            Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height - 40));

            BuildEffects();
            BuildFills();
            BuildGroups();
            AboutVersion.Text = "Version " + updater.CurrentName;
            // The icon file holds several sizes, and an image would take a small one by itself
            AboutLogo.Source = System.Windows.Media.Imaging.BitmapDecoder.Create(
                new Uri("pack://application:,,,/MKW100 Editor;component/Assets/app.ico"),
                System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad)
                .Frames.OrderByDescending(frame => frame.PixelWidth).First();
            AutomaticItem.IsChecked = store.LoadAutomaticUpdates();

            Board.Brush = brush;
            Board.Painted += keys => editor.Edit(s => keys.CopyTo(s.Keys, 0));
            Board.ColorPicked += color =>
            {
                SetBrushColor(color);
                ShowColors();
            };
            Board.PaintRefused += () => Say("Choose Paint to give single keys their own color.", Tone.Info);

            autosave = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            autosave.Tick += delegate { SaveSession(); };
            deviceCheck = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            deviceCheck.Tick += delegate
            {
                deviceCheck.Stop();
                CheckDevice();
            };

            updateCheck = new DispatcherTimer { Interval = TimeSpan.FromHours(12) };
            updateCheck.Tick += delegate { CheckForUpdates(false); };

            editor.Changed += delegate
            {
                autosave.Stop();
                autosave.Start();
                ShowState();
                ShowSync();
            };

            Keys.Editor = keyEditor;
            Board.KeyClicked += SelectKey;
            keyEditor.Changed += delegate
            {
                keysUnsaved = true;
                autosave.Stop();
                autosave.Start();
                ShowMode();
                ShowSync();
            };

            StateChanged += delegate { FitMaximized(); };
            Deactivated += delegate { Keys.StopListening(); };
            ShowState();
            ShowSync();
            CheckDevice();
            ApplyAutomaticUpdates();
        }

        /// <summary>The lighting being edited.</summary>
        public LightingState Lighting { get { return editor.State; } }

        /// <summary>The key setup being edited.</summary>
        public KeySetup KeyAssignments { get { return keyEditor.State; } }

        /// <summary>A new version is in place and has to be started when this one has closed.</summary>
        public bool RestartAfterClose { get; private set; }

        // ---- Building the choices ----

        private void BuildEffects()
        {
            foreach (EffectInfo info in EffectInfo.All)
            {
                EffectId id = info.Id;
                var icon = new Border
                {
                    Width = 34,
                    Height = 16,
                    CornerRadius = new CornerRadius(4),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)),
                    Margin = new Thickness(0, 0, 10, 0)
                };
                effectIcons[id] = icon;

                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(icon);
                content.Children.Add(new TextBlock { Text = info.Name, VerticalAlignment = VerticalAlignment.Center });

                RadioButton button = NewChoice("Effect", content, info.Name, info.Description, id);
                button.Height = 44;
                button.Margin = new Thickness(4, 0, 4, 0);
                button.Checked += delegate
                {
                    if (!refreshing) editor.Edit(s => s.Effect = id);
                };
                Effects.Children.Add(button);
            }
        }

        private void BuildFills()
        {
            AddFill(FillStyle.Solid, "Solid", "One color");
            AddFill(FillStyle.Gradient, "Gradient", "From the first color to the second, across the painted keys");
            AddFill(FillStyle.Rainbow, "Rainbow", "All colors, across the painted keys");
            AddFill(FillStyle.Stripes, "Stripes", "Two colors in bands");
            AddFill(FillStyle.Checker, "Checkers", "Two colors, key by key");
            AddFill(FillStyle.Random, "Random", "A random color on each key");
        }

        private void AddFill(FillStyle style, string name, string description)
        {
            RadioButton button = NewChoice("Fill", name, name, description, style);
            button.Height = 28;
            button.FontSize = 13;
            button.Margin = new Thickness(3);
            button.Checked += delegate
            {
                if (refreshing) return;
                brush.Style = style;
                slot = 0;
                ShowState();
            };
            Fills.Children.Add(button);
        }

        private RadioButton NewChoice(string group, object content, string name, string description, object tag)
        {
            var button = new RadioButton
            {
                GroupName = group,
                Content = content,
                Style = (Style)FindResource("Choice"),
                ToolTip = description,
                Tag = tag
            };
            AutomationProperties.SetName(button, name);
            return button;
        }

        private void BuildGroups()
        {
            AddGroup("All keys", null);
            AddGroup("Light bar", KeyGroup.LightBar);
            AddGroup("WASD", KeyGroup.Wasd);
            AddGroup("Arrows", KeyGroup.Arrows);
            AddGroup("F1\u2013F12", KeyGroup.Function);
            AddGroup("Numbers", KeyGroup.Numbers);
            AddGroup("Numpad", KeyGroup.Numpad);
            AddGroup("All the rest", KeyGroup.Other);
        }

        private void AddGroup(string name, KeyGroup? group)
        {
            var button = new Button { Content = name, Height = 28, Padding = new Thickness(0), Margin = new Thickness(3), FontSize = 13 };
            button.Click += delegate { editor.Edit(s => brush.Apply(s.Keys, KeyLayout.Indices(group), Environment.TickCount)); };
            Groups.Children.Add(button);
        }

        // ---- Lighting or keys ----

        private bool EditingKeys { get { return KeysMode.IsChecked == true; } }

        private void OnMode(object sender, RoutedEventArgs e)
        {
            if (refreshing) return;
            Keys.StopListening();
            ShowMode();
            ShowSync();
        }

        private void SelectKey(int index)
        {
            Keys.Selected = index;
            Board.SelectedKey = index;
        }

        private void ShowMode()
        {
            bool keys = EditingKeys;
            Keys.Visibility = Visible(keys);
            Effects.Visibility = EffectSettings.Visibility = ProfileButton.Visibility = Visible(!keys);
            RestoreItem.Header = keys ? "Reset all keys" : "Restore factory lighting";
            if (!keys)
            {
                Board.KeyLabels = null;
                ShowState();
                return;
            }

            KeySetup setup = keyEditor.State;
            Board.KeyLabels = Enumerable.Range(0, setup.Actions.Length)
                .Where(i => setup.Actions[i].Kind != KeyActionKind.Normal)
                .ToDictionary(i => i, i => KeyNames.Label(setup.Actions[i], setup));
            BoardHint.Text = "Click a key, then choose what it does. Red keys do something else than usual.";
            ShowHistory();
        }

        private void ShowHistory()
        {
            UndoButton.IsEnabled = EditingKeys ? keyEditor.CanUndo : editor.CanUndo;
            RedoButton.IsEnabled = EditingKeys ? keyEditor.CanRedo : editor.CanRedo;
        }

        private void Undo()
        {
            Keys.StopListening();
            if (EditingKeys) keyEditor.Undo();
            else editor.Undo();
        }

        private void Redo()
        {
            Keys.StopListening();
            if (EditingKeys) keyEditor.Redo();
            else editor.Redo();
        }

        // ---- Showing the lighting ----

        private void ShowState()
        {
            LightingState state = editor.State;
            EffectInfo info = state.Info;
            bool paint = info.Id == EffectId.Paint;

            refreshing = true;
            Board.State = state;
            BoardHint.Text = paint
                ? "Drag over keys to paint them.  Shift+drag: paint a box.  Right-click: turn off.  Alt+click: pick up a color."
                : info.Description + " The keyboard runs this effect itself, so this preview is close but not exact.";

            Check(Effects, info.Id);
            foreach (EffectInfo effect in EffectInfo.All) effectIcons[effect.Id].Background = IconOf(effect.Id, state);

            BrightnessSlider.Value = state.Brightness;
            BrightnessValue.Text = state.Brightness.ToString(CultureInfo.CurrentCulture);
            SpeedPanel.Visibility = Visible(info.HasSpeed);
            SpeedSlider.Value = state.Active.Speed;
            SpeedValue.Text = state.Active.Speed.ToString(CultureInfo.CurrentCulture);

            DirectionPanel.Visibility = Visible(info.DirectionCount > 0);
            foreach (RadioButton button in Directions.Children) button.Visibility = Visible(info.Allows((Direction)button.Tag));
            Check(Directions, state.Active.Direction);

            FillPanel.Visibility = Visible(paint);
            GroupPanel.Visibility = Visible(paint);
            Check(Fills, brush.Style);
            Check(Shapes, brush.Shape);
            Shapes.Visibility = brush.HasShape ? Visibility.Visible : Visibility.Hidden;
            ShowColors();

            ShowHistory();
            refreshing = false;
        }

        // Colors of the effect, or of the brush while painting
        private Rgb[] EditableColors()
        {
            if (editor.State.Effect != EffectId.Paint) return editor.State.Active.Colors;
            return new[] { brush.First, brush.Second }.Take(brush.ColorCount).ToArray();
        }

        private void ShowColors()
        {
            bool outer = refreshing;
            refreshing = true;
            bool paint = editor.State.Effect == EffectId.Paint;
            Rgb[] colors = EditableColors();
            if (slot >= colors.Length) slot = 0;

            // While painting, the panel stays in place, so that the window does not jump between brushes
            ColorPanel.Visibility = Visible(paint || colors.Length > 0);
            ColorPanel.IsEnabled = colors.Length > 0;
            ColorPanel.Opacity = colors.Length > 0 ? 1 : 0.3;
            ColorLabel.Text = colors.Length > 1 ? "Colors" : "Color";
            SwapButton.Visibility = Visible(paint && colors.Length == 2);

            while (Slots.Children.Count > colors.Length) Slots.Children.RemoveAt(Slots.Children.Count - 1);
            while (Slots.Children.Count < colors.Length)
            {
                int index = Slots.Children.Count;
                var button = new RadioButton { GroupName = "Slot", Style = (Style)FindResource("ColorSlot"), Tag = index };
                AutomationProperties.SetName(button, "Color " + (index + 1));
                button.Checked += delegate
                {
                    if (refreshing) return;
                    slot = index;
                    ShowColors();
                };
                Slots.Children.Add(button);
            }
            for (int i = 0; i < colors.Length; i++)
            {
                var button = (RadioButton)Slots.Children[i];
                button.Background = ColorPicker.BrushOf(colors[i]);
                button.IsChecked = i == slot;
            }
            if (colors.Length > 0) Picker.Color = colors[slot];
            refreshing = outer;
        }

        private static void Check(Panel panel, object tag)
        {
            foreach (RadioButton button in panel.Children.OfType<RadioButton>()) button.IsChecked = tag.Equals(button.Tag);
        }

        private static Visibility Visible(bool visible)
        {
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        private static Brush IconOf(EffectId id, LightingState state)
        {
            Rgb[] own = state.SettingsOf(id).Colors;
            switch (id)
            {
                case EffectId.Solid:
                    return ColorPicker.BrushOf(own[0]);
                case EffectId.Breathing:
                    return Gradient(false, own[0].Scale(0.1), own[0], own[0].Scale(0.1));
                case EffectId.Stacking:
                    return Gradient(true, own);
                case EffectId.Paint:
                    // The keys 1, 3, 5, 7 and 9
                    return Gradient(true, state.Keys[20], state.Keys[22], state.Keys[24], state.Keys[26], state.Keys[28]);
                default:
                    Rgb[] hues = Enumerable.Range(0, 6).Select(i => Rgb.FromHsv(i / 6.0, 1, 1)).ToArray();
                    return Gradient(id == EffectId.Cycle, hues);
            }
        }

        private static Brush Gradient(bool blocks, params Rgb[] colors)
        {
            var stops = new GradientStopCollection();
            for (int i = 0; i < colors.Length; i++)
            {
                Color color = Color.FromRgb(colors[i].R, colors[i].G, colors[i].B);
                if (blocks)
                {
                    stops.Add(new GradientStop(color, (double)i / colors.Length));
                    stops.Add(new GradientStop(color, (i + 1.0) / colors.Length));
                }
                else
                {
                    stops.Add(new GradientStop(color, (double)i / (colors.Length - 1)));
                }
            }
            var gradient = new LinearGradientBrush(stops, 0);
            gradient.Freeze();
            return gradient;
        }

        // ---- Settings ----

        private void OnBrightness(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (refreshing) return;
            editor.Edit(s => s.Brightness = LightingState.ClampLevel((int)Math.Round(e.NewValue)), "brightness");
        }

        private void OnSpeed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (refreshing) return;
            editor.Edit(s => s.Active.Speed = LightingState.ClampLevel((int)Math.Round(e.NewValue)), "speed");
        }

        private void OnDirection(object sender, RoutedEventArgs e)
        {
            if (refreshing) return;
            var direction = (Direction)((RadioButton)sender).Tag;
            editor.Edit(s => s.Active.Direction = direction);
        }

        private void OnShape(object sender, RoutedEventArgs e)
        {
            if (!refreshing) brush.Shape = (FillShape)((RadioButton)sender).Tag;
        }

        private void OnColorPicked(object sender, EventArgs e)
        {
            Rgb color = Picker.Color;
            if (editor.State.Effect == EffectId.Paint)
            {
                SetBrushColor(color);
                ShowColors();
            }
            else
            {
                int index = slot;
                editor.Edit(s => s.Active.Colors[index] = color, "color" + index);
            }
        }

        private void SetBrushColor(Rgb color)
        {
            if (slot == 1) brush.Second = color;
            else brush.First = color;
        }

        private void OnSwap(object sender, RoutedEventArgs e)
        {
            Rgb first = brush.First;
            brush.First = brush.Second;
            brush.Second = first;
            ShowColors();
        }

        private void OnAdjust(object sender, RoutedEventArgs e)
        {
            switch ((string)((MenuItem)sender).Tag)
            {
                case "Brighter": editor.Edit(s => KeyAdjustments.Brighter(s.Keys)); break;
                case "Darker": editor.Edit(s => KeyAdjustments.Darker(s.Keys)); break;
                case "Invert": editor.Edit(s => KeyAdjustments.Invert(s.Keys)); break;
                case "Mirror": editor.Edit(s => KeyAdjustments.Mirror(s.Keys)); break;
                case "Shuffle": editor.Edit(s => KeyAdjustments.Shuffle(s.Keys, new Random())); break;
                case "Clear": editor.Edit(s => KeyAdjustments.Clear(s.Keys)); break;
            }
        }

        private void OnUndo(object sender, RoutedEventArgs e) { Undo(); }
        private void OnRedo(object sender, RoutedEventArgs e) { Redo(); }

        // ---- Keyboard connection ----

        private async void CheckDevice()
        {
            int number = ++deviceCheckNumber;
            string version = await Task.Run(() => keyboard.FindVersion());
            if (number != deviceCheckNumber) return;

            bool was = connected;
            connected = version != null;
            DeviceDot.Fill = (Brush)FindResource(connected ? "Good" : "Bad");
            DeviceText.Text = connected ? "Keyboard connected" : "Keyboard not connected";
            DevicePanel.ToolTip = connected
                ? "HyperX Alloy MKW100" + (version.Length > 0 ? ", device version " + version : "")
                : "Plug in the HyperX Alloy MKW100. The editor finds it by itself.";
            if (was && !connected)
            {
                applied = null;
                appliedKeys = null;
            }
            if (!busy) ShowSync();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            HwndSource source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if (source != null) source.AddHook(OnMessage);
        }

        private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // Windows sends several of these when something is plugged in, so wait until it is quiet
            if (message == NativeMethods.WM_DEVICECHANGE)
            {
                deviceCheck.Stop();
                deviceCheck.Start();
            }
            return IntPtr.Zero;
        }

        private void OnApply(object sender, RoutedEventArgs e) { Apply(); }

        private void Apply()
        {
            if (EditingKeys)
            {
                Keys.StopListening();
                KeySetup sent = keyEditor.State;
                appliedKeys = null;
                Transfer(ApplyButton, "Applying\u2026", "Storing the keys in the keyboard. Do not type until it is done.",
                    () => { keyboard.Write(sent); return () => { appliedKeys = sent; return null; }; });
            }
            else
            {
                LightingState sent = editor.State;
                applied = null;
                Transfer(ApplyButton, "Applying\u2026", "Storing the lighting in the keyboard.",
                    () => { keyboard.Write(sent); return () => { applied = sent; return null; }; });
            }
        }

        private void OnRead(object sender, RoutedEventArgs e)
        {
            if (EditingKeys)
            {
                Keys.StopListening();
                KeySetup current = keyEditor.State;
                Transfer(ReadButton, "Reading\u2026", "Reading the keys from the keyboard. Do not type until it is done.", () =>
                {
                    int unknown;
                    KeySetup read = keyboard.Read(current, out unknown);
                    return () =>
                    {
                        keyEditor.Edit(s => s.CopyFrom(read));
                        appliedKeys = unknown == 0 ? keyEditor.State : null;
                        return unknown == 0 ? null : unknown + (unknown == 1 ? " key does" : " keys do")
                            + " something this editor does not know. Here they are normal, and applying makes them normal.";
                    };
                });
            }
            else
            {
                LightingState current = editor.State;
                Transfer(ReadButton, "Reading\u2026", "Reading the lighting from the keyboard.", () =>
                {
                    LightingState read = keyboard.Read(current);
                    return () =>
                    {
                        editor.Edit(s => s.CopyFrom(read));
                        applied = editor.State;
                        return null;
                    };
                });
            }
        }

        /// <param name="work">Runs in the background. What it returns runs in the window after a success, and may return a message.</param>
        private async void Transfer(Button button, string label, string message, Func<Func<string>> work)
        {
            if (busy || !connected) return;
            busy = true;
            ApplyButton.IsEnabled = ReadButton.IsEnabled = false;
            // What is read replaces what is on screen
            if (button == ReadButton) Board.IsEnabled = Keys.IsEnabled = Effects.IsEnabled = EffectSettings.IsEnabled = false;
            button.Content = label;
            Say(message, Tone.Info);

            string problem = null;
            try
            {
                Func<string> finish = await Task.Run(work);
                problem = finish();
            }
            catch (KeyboardException error)
            {
                problem = error.Message;
            }
            finally
            {
                busy = false;
                Board.IsEnabled = Keys.IsEnabled = Effects.IsEnabled = EffectSettings.IsEnabled = true;
            }

            ShowSync();
            if (problem != null) Say(problem, Tone.Bad);
            if (closeWhenDone) Close();
        }

        // Tells whether the keyboard shows what is on screen
        private void ShowSync()
        {
            ShowProfileName();
            if (busy) return;
            ApplyButton.IsEnabled = ReadButton.IsEnabled = connected;
            ApplyButton.Content = "Apply to keyboard";
            ReadButton.Content = "Read from keyboard";
            ReadButton.ToolTip = EditingKeys ? "Show the keys and macros that are stored in the keyboard" : "Show the lighting that is stored in the keyboard";

            if (EditingKeys)
            {
                if (!connected) Say("Keyboard not connected. You can still edit the keys.", Tone.Info);
                else if (keyEditor.State.SameAs(appliedKeys)) Say("The keyboard has these keys. It keeps them when you close the editor or unplug it.", Tone.Good);
                else Say("Not on the keyboard yet. Applying replaces all key assignments and macros in the keyboard.", Tone.Info);
                return;
            }
            if (!connected) Say("Keyboard not connected. You can still edit and save profiles.", Tone.Info);
            else if (editor.State.SameAs(applied)) Say("The keyboard has this lighting. It keeps it when you close the editor or unplug it.", Tone.Good);
            else Say("Your changes are not on the keyboard yet.", Tone.Info);
        }

        private void Say(string message, Tone tone)
        {
            Status.Text = message;
            StatusIcon.Text = tone == Tone.Good ? "\uE73E" : tone == Tone.Bad ? "\uE7BA" : "\uE946";
            StatusIcon.Foreground = (Brush)FindResource(tone == Tone.Good ? "Good" : tone == Tone.Bad ? "Bad" : "TextMuted");
            Status.Foreground = (Brush)FindResource(tone == Tone.Bad ? "Bad" : "Text");
        }

        // ---- Profiles ----

        private bool ProfileChanged { get { return profile != null && !editor.State.SameAs(profileState); } }

        private void ShowProfileName()
        {
            ProfileName.Text = profile == null ? "Profiles" : profile + (ProfileChanged ? " (edited)" : "");
        }

        private void OnProfileButton(object sender, RoutedEventArgs e) { OpenProfiles(); }

        private void OpenProfiles()
        {
            ListProfiles();
            NewName.Text = profile ?? "";
            ShowNameProblem(null);
            ProfilePopup.IsOpen = true;
            // A popup takes the keyboard only after it is on screen
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                NewName.Focus();
                NewName.SelectAll();
            }));
        }

        private void OnProfilesClosed(object sender, EventArgs e)
        {
            // A click on the profile button closes the popup first; without this, it would open again right away
            ProfileButton.IsHitTestVisible = false;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => ProfileButton.IsHitTestVisible = true));
        }

        private void ListProfiles()
        {
            IList<string> names = store.List();
            NoProfiles.Visibility = Visible(names.Count == 0);
            ProfileList.Children.Clear();
            foreach (string item in names)
            {
                string name = item;
                var open = new Button
                {
                    Style = (Style)FindResource("QuietButton"),
                    Width = double.NaN,
                    Padding = new Thickness(10, 0, 10, 0),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Content = new TextBlock
                    {
                        Text = name,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        FontWeight = name == profile ? FontWeights.SemiBold : FontWeights.Normal
                    }
                };
                AutomationProperties.SetName(open, name);
                open.Click += delegate { LoadProfile(name); };

                var delete = new Button
                {
                    Style = (Style)FindResource("QuietButton"),
                    ToolTip = "Move to the Recycle Bin",
                    Content = new TextBlock { Style = (Style)FindResource("Icon"), Text = "\uE74D", Foreground = (Brush)FindResource("TextMuted") }
                };
                AutomationProperties.SetName(delete, "Delete " + name);
                delete.Click += delegate { DeleteProfile(name); };

                var row = new DockPanel();
                DockPanel.SetDock(delete, Dock.Right);
                row.Children.Add(delete);
                row.Children.Add(open);
                ProfileList.Children.Add(row);
            }
        }

        private void LoadProfile(string name)
        {
            ProfilePopup.IsOpen = false;
            TryFiles("Could not open \u201C" + name + "\u201D", () =>
            {
                LightingState loaded = store.Load(name);
                profile = name;
                profileState = loaded;
                editor.Edit(s => s.CopyFrom(loaded));
                ShowSync();
            });
        }

        private void DeleteProfile(string name)
        {
            TryFiles("Could not delete \u201C" + name + "\u201D", () =>
            {
                store.Delete(name);
                if (profile == name) profile = null;
                ShowProfileName();
                ListProfiles();
                UpdateSaveButton();
            });
        }

        private void OnNameChanged(object sender, TextChangedEventArgs e)
        {
            ShowNameProblem(null);
            UpdateSaveButton();
        }

        // Saving over another profile is allowed, but never by surprise
        private void UpdateSaveButton()
        {
            string name = NewName.Text.Trim();
            bool replaces = ProfileStore.CheckName(name) == null && store.Exists(name)
                && !string.Equals(name, profile, StringComparison.OrdinalIgnoreCase);
            SaveButton.Content = replaces ? "Replace" : "Save";
        }

        private void OnNameKey(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            SaveTypedProfile();
        }

        private void OnSaveProfile(object sender, RoutedEventArgs e) { SaveTypedProfile(); }

        private void SaveTypedProfile()
        {
            string name = NewName.Text.Trim();
            string problem = ProfileStore.CheckName(name);
            if (problem != null)
            {
                ShowNameProblem(problem);
                return;
            }
            ProfilePopup.IsOpen = false;
            SaveProfile(name);
        }

        private void SaveProfile(string name)
        {
            TryFiles("Could not save \u201C" + name + "\u201D", () =>
            {
                store.Save(name, editor.State);
                profile = name;
                profileState = editor.State;
                ShowProfileName();
                Say("Saved \u201C" + name + "\u201D.", Tone.Good);
            });
        }

        private void ShowNameProblem(string problem)
        {
            NameProblem.Text = problem ?? "";
            NameProblem.Visibility = Visible(problem != null);
        }

        private void TryFiles(string failure, Action action)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                if (!ProfileStore.IsFileError(error)) throw;
                Say(failure + ". " + error.Message, Tone.Bad);
            }
        }

        private void SaveSession()
        {
            autosave.Stop();
            TryFiles("Could not remember your lighting for next time", () => store.SaveSession(editor.State));
            if (!keysUnsaved) return;
            TryFiles("Could not remember your keys for next time", () =>
            {
                store.SaveKeys(keyEditor.State);
                keysUnsaved = false;
            });
        }

        // ---- Updates ----

        private void OnAutomaticUpdates(object sender, RoutedEventArgs e)
        {
            TryFiles("Could not remember this choice", () => store.SaveAutomaticUpdates(AutomaticItem.IsChecked));
            ApplyAutomaticUpdates();
        }

        private void ApplyAutomaticUpdates()
        {
            updateCheck.IsEnabled = AutomaticItem.IsChecked;
            if (AutomaticItem.IsChecked) CheckForUpdates(false);
        }

        private void OnCheckForUpdates(object sender, RoutedEventArgs e) { CheckForUpdates(true); }

        // An automatic check only shows the button, and only when there is something new
        private async void CheckForUpdates(bool asked)
        {
            if (updaterBusy) return;
            SetUpdaterBusy(true);
            if (asked) Say("Checking for updates.", Tone.Info);

            string problem = null;
            try
            {
                update = await Task.Run(() => updater.FindUpdate());
            }
            catch (UpdateException error)
            {
                problem = error.Message;
            }
            if (closed) return;

            SetUpdaterBusy(false);
            if (!asked) return;
            if (problem != null) Say("Could not check for updates. " + problem, Tone.Bad);
            else if (update != null) Say("Version " + update.Name + " is available. Press the button at the top to install it.", Tone.Info);
            else Say("You have the latest version, " + updater.CurrentName + ".", Tone.Good);
        }

        private async void OnUpdate(object sender, RoutedEventArgs e)
        {
            if (updaterBusy || update == null) return;
            SetUpdaterBusy(true);
            UpdateButton.Content = "Updating\u2026";
            Say("Downloading version " + update.Name + ". The editor then restarts.", Tone.Info);
            try
            {
                Release release = update;
                byte[] program = await Task.Run(() => updater.Download(release));
                if (closed) return;
                // Not in the background: closing the window halfway could leave the folder without the program
                updater.Install(release, program);
            }
            catch (UpdateException error)
            {
                if (closed) return;
                SetUpdaterBusy(false);
                Say("Could not update. " + error.Message, Tone.Bad);
                return;
            }
            RestartAfterClose = true;
            Close();
        }

        private void SetUpdaterBusy(bool value)
        {
            updaterBusy = value;
            CheckItem.IsEnabled = !value;
            UpdateButton.IsEnabled = !value;
            UpdateButton.Visibility = Visible(update != null);
            if (update == null) return;
            UpdateButton.Content = "Update to " + update.Name;
            UpdateButton.ToolTip = "Download version " + update.Name + " and restart the editor. Your lighting and profiles stay.";
        }

        // ---- Menu ----

        private void OnMenuButton(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.Placement = PlacementMode.Bottom;
            button.ContextMenu.VerticalOffset = 6;
            button.ContextMenu.IsOpen = true;
        }

        private void OnRestoreFactory(object sender, RoutedEventArgs e)
        {
            if (EditingKeys)
            {
                // The macros stay in the list
                Keys.StopListening();
                keyEditor.Edit(s => s.ResetKeys());
                if (connected) Apply();
                return;
            }
            // The painted keys stay, they do not affect the factory lighting
            editor.Edit(s =>
            {
                var factory = new LightingState();
                s.Keys.CopyTo(factory.Keys, 0);
                s.CopyFrom(factory);
            });
            if (connected) Apply();
        }

        private void OnOpenFolder(object sender, RoutedEventArgs e) { Launch(store.PrepareFolder); }
        private void OnProjectPage(object sender, RoutedEventArgs e) { Launch(() => ProjectPage); }
        private void OnLicense(object sender, RoutedEventArgs e) { Launch(() => ProjectPage + "/blob/main/LICENSE"); }

        private void OnAbout(object sender, RoutedEventArgs e)
        {
            Keys.StopListening();
            About.Visibility = Visibility.Visible;
            CloseAboutButton.Focus();
        }

        private void OnCloseAbout(object sender, RoutedEventArgs e)
        {
            About.Visibility = Visibility.Collapsed;
        }

        private void Launch(Func<string> target)
        {
            TryFiles("Windows could not open it", () =>
            {
                try
                {
                    using (Process.Start(target())) { }
                }
                catch (Win32Exception error)
                {
                    Say("Windows could not open it. " + error.Message, Tone.Bad);
                }
            });
        }

        // ---- Window ----

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            ModifierKeys modifiers = Keyboard.Modifiers;
            if (About.Visibility == Visibility.Visible)
            {
                // Nothing behind the page reacts to shortcuts
                if (e.Key == Key.Escape) OnCloseAbout(this, e);
                e.Handled = e.Key == Key.Escape || modifiers == ModifierKeys.Control;
                return;
            }
            bool typing = Keyboard.FocusedElement is TextBox;

            if (e.Key == Key.Escape && Board.CancelStroke()) e.Handled = true;
            else if (modifiers == ModifierKeys.Control && e.Key == Key.Enter) { Apply(); e.Handled = true; }
            else if (modifiers == ModifierKeys.Control && e.Key == Key.S)
            {
                // The keys save themselves
                if (EditingKeys) SaveSession();
                else if (profile != null) SaveProfile(profile);
                else OpenProfiles();
                e.Handled = true;
            }
            else if (typing) return;
            else if (modifiers == ModifierKeys.Control && e.Key == Key.Z) { Undo(); e.Handled = true; }
            else if ((modifiers == ModifierKeys.Control && e.Key == Key.Y)
                || (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.Z)) { Redo(); e.Handled = true; }
        }

        // A click outside a text box ends typing, so that the shortcuts work again
        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            Keyboard.ClearFocus();
        }

        private void OnMinimize(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        private void OnClose(object sender, RoutedEventArgs e) { Close(); }

        private void OnMaximize(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        // Windows lets a maximized window stick out of the screen by its resize border
        private void FitMaximized()
        {
            bool maximized = WindowState == WindowState.Maximized;
            Root.Margin = new Thickness(maximized ? 8 : 0);
            MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
            AutomationProperties.SetName(MaximizeButton, maximized ? "Restore" : "Maximize");
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (!busy) return;
            // A transfer cut in half can stop the keyboard from typing
            e.Cancel = true;
            closeWhenDone = true;
        }

        protected override void OnClosed(EventArgs e)
        {
            closed = true;
            Keys.StopListening();
            deviceCheck.Stop();
            updateCheck.Stop();
            SaveSession();
            base.OnClosed(e);
        }
    }
}
