using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DualSenseUtility;

/// <summary>Edits the active profile: the lights, the vibration and the triggers.</summary>
public partial class FeelPanel : UserControl
{
    static readonly (string Name, Color Color)[] Presets =
    [
        ("Red", Color.FromRgb(255, 0, 0)), ("Orange", Color.FromRgb(255, 96, 0)), ("Green", Color.FromRgb(0, 255, 64)), ("Cyan", Color.FromRgb(0, 208, 255)),
        ("Blue", Color.FromRgb(0, 72, 255)), ("Purple", Color.FromRgb(160, 0, 255)), ("White", Colors.White), ("Off", Colors.Black),
    ];

    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(0.5) };
    bool _showing;
    /// <summary>The light bar's color at full brightness. Black has none of its own, so the last one is kept.</summary>
    Color _fullColor = Colors.White;
    string? _shownName, _shownCode;

    public FeelPanel()
    {
        InitializeComponent();
        foreach (var (name, color) in Presets)
        {
            var dot = new Ellipse { Width = 20, Height = 20, Fill = new SolidColorBrush(color) };
            dot.SetResourceReference(Shape.StrokeProperty, "ControlStrongStrokeColorDefaultBrush");
            var preset = new Button { Content = dot, ToolTip = name, Margin = new(2, 0, 2, 0), Padding = new(0, 5, 0, 5), HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(preset, name);
            preset.Click += (_, _) =>
            {
                var before = Store?.Active;
                SetColor(color);
                if (Store?.Active == before) ApplyAgain?.Invoke(); // the controller may still have another color
            };
            PresetRow.Children.Add(preset);
        }
        for (var i = 0; i < 5; i++)
        {
            var bit = 1 << i;
            var light = new ToggleButton { Margin = new(2, 0, 2, 0), MinHeight = 32, HorizontalAlignment = HorizontalAlignment.Stretch, FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets") };
            AutomationProperties.SetName(light, $"Player light {i + 1}");
            light.Checked += (_, _) => Edit(p => p with { PlayerLights = p.PlayerLights | bit });
            light.Unchecked += (_, _) => Edit(p => p with { PlayerLights = p.PlayerLights & ~bit });
            LightRow.Children.Add(light);
        }
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            Store!.Save();
            ShowProblem();
        };
    }

    /// <summary>Set once, before the panel is shown.</summary>
    public ProfileStore? Store
    {
        get;
        set
        {
            field = value;
            if (value == null) return;
            value.Changed += () =>
            {
                Show();
                _saveTimer.Stop();
                _saveTimer.Start();
            };
            Show();
        }
    }

    /// <summary>The user pressed the vibration test.</summary>
    public event Action? Buzz;

    /// <summary>The user wants the profile sent to the controller again.</summary>
    public event Action? ApplyAgain;

    /// <summary>Called for every frame while this panel is showing, for the marker at the finger's position.</summary>
    public void Update(InputState? state) => Graph.Finger = EditsR2 ? state?.R2 : state?.L2;

    bool EditsR2 => R2Switch.IsChecked == true;

    void Edit(Func<Profile, Profile> change)
    {
        if (_showing || Store == null) return;
        Store.Edit(change(Store.Active));
        Show(); // the store may have corrected or refused it
    }

    void EditTrigger(Func<TriggerSetting, TriggerSetting> change) =>
        Edit(p => EditsR2 ? p with { R2 = change(p.R2) } : p with { L2 = change(p.L2) });

    void SetColor(Color color) => Edit(p => p with { R = color.R, G = color.G, B = color.B });

    /// <summary>Makes every control show what the store holds.</summary>
    void Show()
    {
        if (Store == null) return;
        _showing = true;
        var profile = Store.Active;

        ShowProblem();
        var names = Store.Profiles.Select(p => p.Name).ToArray();
        if (ProfileBox.ItemsSource is not string[] shown || !shown.SequenceEqual(names)) ProfileBox.ItemsSource = names;
        ProfileBox.SelectedIndex = Store.ActiveIndex;
        DeleteButton.IsEnabled = names.Length > 1;
        ShowText(NameBox, profile.Name, ref _shownName);

        ShowColor(Color.FromRgb(profile.R, profile.G, profile.B));
        for (var i = 0; i < 5; i++)
        {
            var light = (ToggleButton)LightRow.Children[i];
            light.IsChecked = (profile.PlayerLights >> i & 1) == 1;
            light.Content = light.IsChecked == true ? "\uEA3B" : "\uEA3A"; // a filled or an empty circle
        }

        VibrationSlider.Value = profile.VibrationStrength;
        ShowValue(VibrationSlider, VibrationText, Eighths(profile.VibrationStrength));

        ShowTrigger(EditsR2 ? profile.R2 : profile.L2);
        _showing = false;
    }

    /// <summary>Leaves alone what is being typed, unless the box has something new to show. A slider can change before the box has lost the focus.</summary>
    static void ShowText(TextBox box, string text, ref string? shown)
    {
        if (!box.IsFocused || text != shown) box.Text = text;
        shown = text;
    }

    /// <summary>Screen readers say the slider's own number, such as 6, so they also get the text, such as 70%.</summary>
    static void ShowValue(Slider slider, TextBlock text, string value)
    {
        text.Text = value;
        AutomationProperties.SetHelpText(slider, value);
    }

    void ShowProblem()
    {
        ProblemText.Text = Store!.Problem;
        ShowOnlyIf(ProblemText, Store.Problem != null);
    }

    void ShowColor(Color color)
    {
        if (color != SliderColor)
        {
            var strongest = Math.Max(color.R, Math.Max(color.G, color.B));
            BrightnessSlider.Value = strongest * 100.0 / 255;
            if (strongest > 0)
            {
                byte Full(byte channel) => (byte)Math.Round(channel * 255.0 / strongest);
                _fullColor = Color.FromRgb(Full(color.R), Full(color.G), Full(color.B));
            }
            if (color.R != color.G || color.G != color.B) // gray has no place on the color wheel
                HueSlider.Value = Math.Round(System.Drawing.Color.FromArgb(color.R, color.G, color.B).GetHue());
        }
        BrightestStop.Color = _fullColor;
        HueSlider.Resources["SliderThumbBackground"] = new SolidColorBrush(OnTheWheel(HueSlider.Value));
        BrightnessSlider.Resources["SliderThumbBackground"] = new SolidColorBrush(color);
        ShowText(HexBox, $"#{color.R:X2}{color.G:X2}{color.B:X2}", ref _shownCode);
    }

    void ShowTrigger(TriggerSetting trigger)
    {
        foreach (RadioButton effect in EffectList.Children) effect.IsChecked = (TriggerMode)effect.Tag == trigger.Mode;
        Graph.Setting = trigger;

        var click = trigger.Mode == TriggerMode.Click;
        StartSlider.Minimum = click ? 2 : 0;
        StartSlider.Maximum = click ? 7 : 9;
        StartSlider.Value = trigger.Start;
        ShowValue(StartSlider, StartText, $"{trigger.Start * 10}%");
        EndSlider.Value = trigger.End;
        ShowValue(EndSlider, EndText, $"{(trigger.End + 1) * 10}%");
        StrengthSlider.Value = trigger.Strength;
        ShowValue(StrengthSlider, StrengthText, Eighths(trigger.Strength));
        SpeedSlider.Value = trigger.Frequency;
        ShowValue(SpeedSlider, SpeedText, $"{trigger.Frequency} Hz");

        ShowOnlyIf(StartRow, trigger.Mode != TriggerMode.Off);
        ShowOnlyIf(EndRow, click);
        ShowOnlyIf(StrengthRow, trigger.Mode != TriggerMode.Off);
        ShowOnlyIf(SpeedRow, trigger.Mode == TriggerMode.Vibration);
    }

    static void ShowOnlyIf(UIElement element, bool condition) => element.Visibility = condition ? Visibility.Visible : Visibility.Collapsed;
    static string Eighths(int steps) => $"{steps * 100 / 8}%";

    /// <summary>The color that the two sliders stand for.</summary>
    Color SliderColor
    {
        get
        {
            byte Dimmed(byte channel) => (byte)Math.Round(channel * BrightnessSlider.Value / 100);
            return Color.FromRgb(Dimmed(_fullColor.R), Dimmed(_fullColor.G), Dimmed(_fullColor.B));
        }
    }

    static Color OnTheWheel(double degrees)
    {
        byte Channel(double shift) => (byte)Math.Round(255 * Math.Clamp(Math.Abs((degrees + shift) % 360 / 60 - 3) - 1, 0, 1));
        return Color.FromRgb(Channel(0), Channel(240), Channel(120));
    }

    void Profile_Picked(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing) Store?.Select(ProfileBox.SelectedIndex);
    }

    /// <summary>With the focus, a closed box would switch profiles when someone scrolls over it.</summary>
    void ProfileBox_Wheel(object sender, MouseWheelEventArgs e)
    {
        if (ProfileBox.IsDropDownOpen) return;
        e.Handled = true;
        ((UIElement)ProfileBox.Parent).RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }

    void New_Click(object sender, RoutedEventArgs e)
    {
        Store?.Add("New profile");
        NameBox.Focus();
        NameBox.SelectAll();
    }

    void Delete_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(Window.GetWindow(this), $"Delete the profile \"{Store?.Active.Name}\"? You cannot undo this.", "Delete profile",
            MessageBoxButton.OKCancel, MessageBoxImage.None, MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK) Store?.Remove();
    }

    void Name_Entered(object sender, RoutedEventArgs e)
    {
        _shownName = null; // or Show would keep the text instead of showing what became of it
        Edit(p => p with { Name = NameBox.Text });
    }

    void Hue_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_showing) return;
        _fullColor = OnTheWheel(e.NewValue);
        if (BrightnessSlider.Value == 0) BrightnessSlider.Value = 100; // or a light that is off would stay off
        SetColor(SliderColor);
    }

    void Brightness_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => SetColor(SliderColor);

    void Hex_Entered(object sender, RoutedEventArgs e)
    {
        _shownCode = null;
        var digits = HexBox.Text.Trim().TrimStart('#');
        if (digits.Length == 6 && int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
            SetColor(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        else
            Show(); // back to the last good value
    }

    void Box_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (sender == NameBox) Name_Entered(sender, e); else Hex_Entered(sender, e);
    }

    void Vibration_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => Edit(p => p with { VibrationStrength = (int)VibrationSlider.Value });

    void Trigger_Picked(object sender, RoutedEventArgs e) => Show();

    void Effect_Picked(object sender, RoutedEventArgs e) => EditTrigger(t => t with { Mode = (TriggerMode)((RadioButton)sender).Tag });

    void Trigger_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => EditTrigger(t => t with
    {
        Start = (int)StartSlider.Value, End = (int)EndSlider.Value, Strength = (int)StrengthSlider.Value, Frequency = (int)SpeedSlider.Value,
    });

    void Buzz_Click(object sender, RoutedEventArgs e) => Buzz?.Invoke();

    void ApplyAgain_Click(object sender, RoutedEventArgs e) => ApplyAgain?.Invoke();
}
