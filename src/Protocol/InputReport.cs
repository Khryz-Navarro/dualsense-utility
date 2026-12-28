using System.Buffers.Binary;
using System.Numerics;

namespace DualSenseUtility;

/// <summary>Turns raw sensor numbers into degrees per second and g, using the values stored in this controller.</summary>
public sealed record MotionScale(Vector3 Gyro, Vector3 Accel, Vector3 AccelBias)
{
    public static MotionScale Parse(ReadOnlySpan<byte> feature05)
    {
        // The usual scale, for copies of the controller that store zeros.
        Vector3 gyro = new(2048f / 32767), accel = new(1f / 8192), accelBias = default;
        if (feature05.Length < 35) return new(gyro, accel, accelBias);

        int speed = InputReport.Int16(feature05, 19) + InputReport.Int16(feature05, 21);
        for (int axis = 0; axis < 3; axis++)
        {
            int bias = InputReport.Int16(feature05, 1 + 2 * axis);
            int plus = InputReport.Int16(feature05, 7 + 4 * axis);
            int minus = InputReport.Int16(feature05, 9 + 4 * axis);
            int range = Math.Abs(plus - bias) + Math.Abs(minus - bias);
            if (range != 0) gyro[axis] = (float)speed / range;

            plus = InputReport.Int16(feature05, 23 + 4 * axis);
            minus = InputReport.Int16(feature05, 25 + 4 * axis);
            range = plus - minus;
            if (range != 0) (accel[axis], accelBias[axis]) = (2f / range, plus - range / 2);
        }
        return new(gyro, accel, accelBias);
    }
}

/// <summary>The layout is the one in the Linux driver, hid-playstation.</summary>
public static class InputReport
{
    /// <summary>Null when this is not a full state report or its checksum is wrong.</summary>
    public static InputState? Parse(ReadOnlySpan<byte> report, bool bluetooth, MotionScale motion)
    {
        if (report.Length < (bluetooth ? 78 : 64) || report[0] != (bluetooth ? 0x31 : 0x01)) return null;
        if (bluetooth && BinaryPrimitives.ReadUInt32LittleEndian(report[74..]) != Crc32.Compute(0xA1, report[..74])) return null;

        var state = report[(bluetooth ? 2 : 1)..];
        int buttons = state[7] | state[8] << 8 | state[9] << 16;
        int battery = state[52];
        var power = (battery >> 4) switch
        {
            0 => PowerState.Discharging,
            1 => PowerState.Charging,
            2 => PowerState.Full,
            _ => PowerState.Error,
        };
        return new(
            new(state[0], state[1]), new(state[2], state[3]), state[4], state[5],
            (Buttons)(buttons & 0x07FFF0) | Dpad(buttons & 0x0F),
            TouchPoint(state[32..]), TouchPoint(state[36..]),
            Vector(state[15..]) * motion.Gyro, (Vector(state[21..]) - motion.AccelBias) * motion.Accel,
            power == PowerState.Full ? 100 : Math.Min((battery & 0x0F) * 10 + 5, 100), power,
            BinaryPrimitives.ReadUInt32LittleEndian(state[27..]));
    }

    static Buttons Dpad(int direction) => direction switch
    {
        0 => Buttons.DpadUp,
        1 => Buttons.DpadUp | Buttons.DpadRight,
        2 => Buttons.DpadRight,
        3 => Buttons.DpadRight | Buttons.DpadDown,
        4 => Buttons.DpadDown,
        5 => Buttons.DpadDown | Buttons.DpadLeft,
        6 => Buttons.DpadLeft,
        7 => Buttons.DpadLeft | Buttons.DpadUp,
        _ => Buttons.None,
    };

    static Touch TouchPoint(ReadOnlySpan<byte> data) =>
        new((data[0] & 0x80) == 0, data[1] | (data[2] & 0x0F) << 8, data[2] >> 4 | data[3] << 4);

    static Vector3 Vector(ReadOnlySpan<byte> data) => new(Int16(data, 0), Int16(data, 2), Int16(data, 4));

    internal static int Int16(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadInt16LittleEndian(data[offset..]);
}
