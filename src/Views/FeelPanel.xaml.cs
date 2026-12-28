using System.Windows.Controls;

namespace DualSenseUtility;

public partial class FeelPanel : UserControl
{
    public FeelPanel() => InitializeComponent();

    /// <summary>Set once, before the panel is shown.</summary>
    public ProfileStore? Store { get; set; }

    /// <summary>The user pressed the vibration test.</summary>
    public event Action? Buzz;

    /// <summary>Called for every frame while this panel is showing, for the marker at the finger's position.</summary>
    public void Update(InputState? state) => _ = Buzz;
}
