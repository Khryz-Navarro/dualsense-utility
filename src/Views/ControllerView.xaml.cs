using System.Numerics;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace DualSenseUtility;

/// <summary>The live drawing of the controller.</summary>
public partial class ControllerView : UserControl
{
    // Both are set on a button's group in the drawing. The shapes inside inherit them, and their styles react.
    public static readonly DependencyProperty PressedProperty = DependencyProperty.RegisterAttached(
        "Pressed", typeof(bool), typeof(ControllerView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetPressed(DependencyObject part) => (bool)part.GetValue(PressedProperty);
    public static void SetPressed(DependencyObject part, bool value) => part.SetValue(PressedProperty, value);

    public static readonly DependencyProperty SeenProperty = DependencyProperty.RegisterAttached(
        "Seen", typeof(bool), typeof(ControllerView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetSeen(DependencyObject part) => (bool)part.GetValue(SeenProperty);
    public static void SetSeen(DependencyObject part, bool value) => part.SetValue(SeenProperty, value);

    static readonly InputState Idle = new(new(128, 128), new(128, 128), 0, 0, default, default, default, default, default, 0, default, 0);

    readonly (Buttons Button, UIElement Part)[] _parts;
    readonly SolidColorBrush _lightBar;

    public ControllerView()
    {
        InitializeComponent();
        // Each button's group in the drawing is named after the button.
        _parts = [.. Enum.GetValues<Buttons>().Where(b => BitOperations.IsPow2((int)b)).Select(b => (b, (UIElement)FindName(b.ToString())))];
        _lightBar = (SolidColorBrush)Resources["LightBar"];
    }

    /// <summary>Called for every frame. A null state means nothing is connected; seen marks the buttons that already worked.</summary>
    public void Update(InputState? state, Buttons seen, Profile profile)
    {
        // WPF ignores a value that is already set, so only real changes are drawn.
        Drawing.Opacity = state is null ? 0.4 : 1;
        _lightBar.Color = state is null ? default : LightColor(profile);
        for (int i = 0; i < PlayerLights.Children.Count; i++)
            PlayerLights.Children[i].Opacity = state is not null && (profile.PlayerLights >> i & 1) == 1 ? 1 : 0.2;

        state ??= Idle;
        foreach (var (button, part) in _parts)
        {
            SetPressed(part, state.Buttons.HasFlag(button));
            SetSeen(part, seen.HasFlag(button));
        }
        L2Pull.Y = -70 * state.L2 / 255.0;
        R2Pull.Y = -70 * state.R2 / 255.0;
        Move(LeftCap, state.Left);
        Move(RightCap, state.Right);
        Show(Finger1, state.Touch1);
        Show(Finger2, state.Touch2);
    }

    /// <summary>The profile's color at full brightness. The darker it really is, the more of the unlit strip shows through.</summary>
    static Color LightColor(Profile profile)
    {
        int brightest = Math.Max(profile.R, Math.Max(profile.G, profile.B));
        if (brightest == 0) return default;
        byte Full(byte channel) => (byte)(channel * 255 / brightest);
        // The square root is there because a light at half power looks much brighter than half.
        return Color.FromArgb((byte)(Math.Sqrt(brightest / 255.0) * 255), Full(profile.R), Full(profile.G), Full(profile.B));
    }

    static void Move(TranslateTransform cap, Stick stick)
    {
        cap.X = (stick.X - 128) / 8.0;
        cap.Y = (stick.Y - 128) / 8.0;
    }

    static void Show(UIElement dot, Touch touch)
    {
        dot.Visibility = touch.Active ? Visibility.Visible : Visibility.Hidden;
        var place = (TranslateTransform)dot.RenderTransform;
        place.X = 276 + touch.X * 248 / 1919.0;
        place.Y = 104 + touch.Y * 112 / 1079.0;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new PicturePeer(this);

    /// <summary>Screen readers find one picture without parts, because the Test panel says the same in text.</summary>
    sealed class PicturePeer(ControllerView view) : UserControlAutomationPeer(view)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}
