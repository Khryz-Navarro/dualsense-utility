using System.Windows.Controls;

namespace DualSenseUtility;

public partial class TestPanel : UserControl
{
    public TestPanel() => InitializeComponent();

    /// <summary>The user wants to check all buttons again.</summary>
    public event Action? StartOver;

    /// <summary>Called for every frame while this panel is showing.</summary>
    public void Update(InputState? state, Buttons seen) => _ = StartOver;
}
