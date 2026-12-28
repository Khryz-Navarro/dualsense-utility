using System.Windows.Controls;

namespace DualSenseUtility;

public partial class DriftPanel : UserControl
{
    public DriftPanel() => InitializeComponent();

    /// <summary>Called for every frame while this panel is showing. now is a running clock.</summary>
    public void Update(InputState? state, TimeSpan now) { }
}
