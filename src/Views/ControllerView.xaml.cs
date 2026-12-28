using System.Windows.Controls;

namespace DualSenseUtility;

/// <summary>The live drawing of the controller.</summary>
public partial class ControllerView : UserControl
{
    public ControllerView() => InitializeComponent();

    /// <summary>Called for every frame. A null state means nothing is connected; seen marks the buttons that already worked.</summary>
    public void Update(InputState? state, Buttons seen, Profile profile) { }
}
