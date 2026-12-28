using System.Numerics;

namespace DualSenseUtility;

/// <summary>Bits 4 to 18 sit where the controller itself puts them; bits 0 to 3 are the d-pad.</summary>
[Flags]
public enum Buttons
{
    None = 0,
    DpadUp = 1, DpadRight = 2, DpadDown = 4, DpadLeft = 8,
    Square = 1 << 4, Cross = 1 << 5, Circle = 1 << 6, Triangle = 1 << 7,
    L1 = 1 << 8, R1 = 1 << 9, L2 = 1 << 10, R2 = 1 << 11,
    Create = 1 << 12, Options = 1 << 13, L3 = 1 << 14, R3 = 1 << 15,
    PS = 1 << 16, Touchpad = 1 << 17, Mute = 1 << 18,
    All = (1 << 19) - 1,
}

/// <summary>0 to 255 on both axes. The center is about 128 and Y grows downwards.</summary>
public readonly record struct Stick(byte X, byte Y);

/// <summary>X is 0 to 1919 and Y is 0 to 1079, from the top left of the touchpad.</summary>
public readonly record struct Touch(bool Active, int X, int Y);

public enum PowerState { Discharging, Charging, Full, Error }

/// <summary>One reading. Gyro is in degrees per second, Accel in g, SensorTime in thirds of a microsecond.</summary>
public sealed record InputState(
    Stick Left, Stick Right, byte L2, byte R2, Buttons Buttons,
    Touch Touch1, Touch Touch2, Vector3 Gyro, Vector3 Accel,
    int Battery, PowerState Power, uint SensorTime);

public enum TriggerMode { Off, Resistance, Click, Vibration }

/// <summary>
/// The trigger's travel has ten zones, 0 (released) to 9 (fully pressed).
/// Resistance and Vibration act from Start to the end of the travel: Start 0 to 9.
/// Click resists between Start (2 to 7) and End (Start + 1 to 8), then gives way.
/// Strength is 1 to 8. Frequency is in hertz and only used by Vibration.
/// </summary>
public sealed record TriggerSetting
{
    public TriggerMode Mode { get; init; }
    public int Start { get; init; } = 3;
    public int End { get; init; } = 6;
    public int Strength { get; init; } = 6;
    public int Frequency { get; init; } = 30;
}

public sealed record Profile
{
    public string Name { get; init; } = "Default";
    public byte R { get; init; }
    public byte G { get; init; } = 72;
    public byte B { get; init; } = 255;
    /// <summary>Five bits, bit 0 is the leftmost light.</summary>
    public int PlayerLights { get; init; }
    /// <summary>1 (weakest) to 8 (full). The controller applies it to every game's vibration.</summary>
    public int VibrationStrength { get; init; } = 8;
    public TriggerSetting L2 { get; init; } = new();
    public TriggerSetting R2 { get; init; } = new();
}
