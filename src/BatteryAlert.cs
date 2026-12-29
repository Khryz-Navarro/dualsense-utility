namespace DualSenseUtility;

/// <summary>Decides when to warn about a low battery: once per discharge, never because of one odd reading.</summary>
public sealed class BatteryAlert
{
    /// <summary>In percent. The controller reports in steps of 10: 5, 15, 25 and so on.</summary>
    public const int Low = 15;

    bool wasLow, wasHigh, warned;

    /// <summary>Feed it every reading. True means: warn now.</summary>
    public bool Update(int percent, PowerState power)
    {
        var low = power == PowerState.Discharging && percent <= Low;
        var high = power == PowerState.Discharging && percent > 50;
        // More than half full again, twice in a row, means that it was charged while it was switched off.
        if (power is PowerState.Charging or PowerState.Full || (high && wasHigh)) warned = false;
        var warn = low && wasLow && !warned;
        (wasLow, wasHigh) = (low, high);
        warned |= warn;
        return warn;
    }
}
