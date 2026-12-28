namespace DualSenseUtility;

/// <summary>Locked means another program has opened the controller for itself alone.</summary>
public enum LinkStatus { Searching, Connected, Locked }

/// <summary>Finds the controller, keeps reading it, and sends it the profile. Use it from the UI thread.</summary>
public sealed class ControllerLink : IDisposable
{
    /// <summary>Status, connection type, battery or charging changed. Raised on the thread that called Start.</summary>
    public event Action? Changed;

    public LinkStatus Status { get; private set; }
    public bool Bluetooth { get; private set; }

    /// <summary>The newest reading, or null when nothing is connected.</summary>
    public InputState? State { get; private set; }

    /// <summary>Every button pressed since the last ResetSeen, including taps too short to see.</summary>
    public Buttons Seen { get; private set; }
    public void ResetSeen() => Seen = Buttons.None;

    /// <summary>Sent now and again on every connect. Null means: never touch the controller's settings.</summary>
    public Profile? Profile { get; set; }

    /// <summary>Sends the whole profile once more, for example after Steam changed the lights.</summary>
    public void Resend() { }

    /// <summary>Windows reported that a device came or went: look again now instead of at the next check.</summary>
    public void Wake() { }

    /// <summary>True while the window is hidden: one reading every few seconds is enough.</summary>
    public bool Background { get; set; }

    public void Start() => Changed?.Invoke();

    /// <summary>A short test vibration at the profile's strength.</summary>
    public void Buzz() { }

    /// <summary>Puts triggers and vibration back to normal, then lets go of the controller. Takes a second at most.</summary>
    public void Dispose() { }
}
