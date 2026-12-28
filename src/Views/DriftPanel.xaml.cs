using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DualSenseUtility;

public partial class DriftPanel : UserControl
{
    readonly DriftMeter left = new(), right = new();
    InputState? last;

    public DriftPanel()
    {
        InitializeComponent();
        ShowResults();
    }

    /// <summary>Called for every frame while this panel is showing. now is a running clock.</summary>
    public void Update(InputState? state, TimeSpan now)
    {
        var spots = left.Rests.Count + right.Rests.Count;
        // A connection that stalls keeps its last reading, and that must not pass for a stick at rest.
        if (state is not null && !ReferenceEquals(state, last))
        {
            left.Add(state.Left, now);
            right.Add(state.Right, now);
        }
        last = state;

        Instruction.Text = state is null
            ? "Connect your controller, then flick each stick in a few directions and let go."
            : "Flick each stick in a few directions and let go.\nA dot appears each time it settles.";
        LeftTarget.Update(left.Rests, state?.Left);
        RightTarget.Update(right.Rests, state?.Right);
        if (left.Rests.Count + right.Rests.Count != spots) ShowResults();
    }

    void StartOver(object sender, RoutedEventArgs e)
    {
        left.Reset();
        right.Reset();
        ShowResults();
    }

    void ShowResults()
    {
        ShowResult("Left stick", left, LeftTarget, LeftVerdict, LeftDetails);
        ShowResult("Right stick", right, RightTarget, RightVerdict, RightDetails);
    }

    static void ShowResult(string name, DriftMeter meter, DriftTarget target, TextBlock verdict, TextBlock details)
    {
        var missing = DriftMeter.SpotsNeeded - meter.Rests.Count;
        var (words, color) = meter.Verdict switch
        {
            DriftVerdict.Good => ("Good", "SystemFillColorSuccessBrush"),
            DriftVerdict.SomeDrift => ("Some drift", "SystemFillColorCautionBrush"),
            DriftVerdict.StrongDrift => ("Strong drift", "SystemFillColorCriticalBrush"),
            _ => (missing == 1 ? "1 more flick" : $"{missing} more flicks", "TextFillColorPrimaryBrush"),
        };
        verdict.Text = words;
        verdict.SetResourceReference(TextBlock.ForegroundProperty, color);

        var offset = $"Rests up to {meter.WorstOffset * 100:0.0}% off center";
        var deadzone = $"Suggested deadzone: {meter.SuggestedDeadzone}%";
        details.Text = $"{offset}\n{deadzone}";
        // Hidden text keeps its place, so nothing jumps when the result comes in.
        details.Visibility = meter.Verdict == DriftVerdict.NoData ? Visibility.Hidden : Visibility.Visible;

        AutomationProperties.SetName(target, meter.Verdict == DriftVerdict.NoData ? $"{name}: {words}" : $"{name}: {words}. {offset}. {deadzone}");
    }
}
