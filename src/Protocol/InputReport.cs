using System.Numerics;

namespace DualSenseUtility;

/// <summary>Turns raw sensor numbers into degrees per second and g, using the values stored in this controller.</summary>
public sealed record MotionScale(Vector3 Gyro, Vector3 Accel, Vector3 AccelBias)
{
    public static MotionScale Parse(ReadOnlySpan<byte> feature05) => throw new NotImplementedException();
}

public static class InputReport
{
    /// <summary>Null when this is not a full state report or its checksum is wrong.</summary>
    public static InputState? Parse(ReadOnlySpan<byte> report, bool bluetooth, MotionScale motion) => throw new NotImplementedException();
}
