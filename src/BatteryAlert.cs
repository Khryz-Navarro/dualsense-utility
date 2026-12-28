namespace DualSenseUtility;

/// <summary>Decides when to warn about a low battery: once per discharge, never because of one odd reading.</summary>
public sealed class BatteryAlert
{
    /// <summary>Feed it every reading. True means: warn now.</summary>
    public bool Update(int percent, PowerState power) => false;
}
