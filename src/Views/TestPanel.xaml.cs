using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;

namespace DualSenseUtility;

public partial class TestPanel : UserControl
{
    // In the order of the bits in Buttons.
    static readonly string[] Names =
    [
        "D-pad up", "D-pad right", "D-pad down", "D-pad left", "Square", "Cross", "Circle", "Triangle",
        "L1", "R1", "L2", "R2", "Create", "Options", "L3 (left stick click)", "R3 (right stick click)", "PS", "Touchpad", "Mute",
    ];

    // The last part is for everything that rounds to zero, so "-0.00" never shows.
    const string Whole = "0;-0;0", Decimals = "0.00;-0.00;0.00";

    public TestPanel() => InitializeComponent();

    /// <summary>The user wants to check all buttons again.</summary>
    public event Action? StartOver;

    void OnStartOver(object sender, RoutedEventArgs e) => StartOver?.Invoke();

    /// <summary>Called for every frame while this panel is showing.</summary>
    public void Update(InputState? state, Buttons seen)
    {
        int count = BitOperations.PopCount((uint)seen);
        Set(Count, $"{count} of {Names.Length} checked");
        Set(Missing,
            state is null ? "Connect the controller to test it."
            : count == Names.Length ? $"All {Names.Length} buttons work."
            // With this hyphen a line never ends in the middle of "D-pad".
            : "Still to press: " + string.Join(", ", Names.Where((_, bit) => ((int)seen >> bit & 1) == 0)).Replace('-', '\u2011')
                + (Names.Length - count <= 4 ? ".\nA button that stays here after you pressed it is not working." : ""));

        L2Bar.Value = state?.L2 ?? 0;
        R2Bar.Value = state?.R2 ?? 0;

        void Show(TextBlock text, Func<InputState, string> value) => Set(text, state is null ? "–" : value(state));
        Show(LeftX, s => Axis(s.Left.X));
        Show(LeftY, s => Axis(s.Left.Y));
        Show(RightX, s => Axis(s.Right.X));
        Show(RightY, s => Axis(s.Right.Y));
        Show(L2Percent, s => $"{s.L2 * 100 / 255}%");
        Show(R2Percent, s => $"{s.R2 * 100 / 255}%");
        Show(Touch1X, s => s.Touch1.Active ? $"{s.Touch1.X}" : "");
        Show(Touch1Y, s => s.Touch1.Active ? $"{s.Touch1.Y}" : "Not touched");
        Show(Touch2X, s => s.Touch2.Active ? $"{s.Touch2.X}" : "");
        Show(Touch2Y, s => s.Touch2.Active ? $"{s.Touch2.Y}" : "Not touched");
        Show(GyroX, s => Number(s.Gyro.X, Whole));
        Show(GyroY, s => Number(s.Gyro.Y, Whole));
        Show(GyroZ, s => Number(s.Gyro.Z, Whole));
        Show(AccelX, s => Number(s.Accel.X, Decimals));
        Show(AccelY, s => Number(s.Accel.Y, Decimals));
        Show(AccelZ, s => Number(s.Accel.Z, Decimals));
    }

    static string Axis(byte value) => Number((value - 127.5) / 127.5, Decimals);

    static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

    static void Set(TextBlock text, string value)
    {
        if (text.Text != value) text.Text = value;
    }
}
