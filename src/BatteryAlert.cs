namespace DualSenseUtility;

/// <summary>Decides when to warn about a low battery: once per discharge, never because of one odd reading.</summary>
public sealed class BatteryAlert
{
    /// <summary>In percent. The controller reports in steps of 10: 5, 15, 25 and so on.</summary>
    public const int Low = 15;

    bool wasLow, warned;

    /// <summary>Feed it every reading. True means: warn now.</summary>
    public bool Update(int percent, PowerState power)
    {
        if (power is PowerState.Charging or PowerState.Full) warned = false;
        var low = power == PowerState.Discharging && percent <= Low;
        var warn = low && wasLow && !warned;
        wasLow = low;
        warned |= warn;
        return warn;
    }
}
