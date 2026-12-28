using System.Buffers.Binary;

namespace DualSenseUtility;

public static class TriggerEffect
{
    public const int Size = 11;

    /// <summary>Writes one trigger's effect. Out of range numbers are clamped, because profiles can be edited by hand.</summary>
    public static void Write(Span<byte> block, TriggerSetting setting)
    {
        block.Clear();
        block[0] = 0x05; // off
        if (setting.Strength <= 0) return;

        int force = Math.Min(setting.Strength, 8) - 1;
        int start = Math.Clamp(setting.Start, 0, 9);
        switch (setting.Mode)
        {
            case TriggerMode.Resistance:
                block[0] = 0x21;
                WriteZones(block, start, force);
                break;
            case TriggerMode.Vibration when setting.Frequency > 0:
                block[0] = 0x26;
                WriteZones(block, start, force);
                block[9] = (byte)Math.Min(setting.Frequency, 255);
                break;
            case TriggerMode.Click:
                start = Math.Clamp(start, 2, 7);
                int end = Math.Clamp(setting.End, start + 1, 8);
                block[0] = 0x25;
                BinaryPrimitives.WriteInt16LittleEndian(block[1..], (short)(1 << start | 1 << end));
                block[3] = (byte)force;
                break;
        }
    }

    static void WriteZones(Span<byte> block, int start, int force)
    {
        int zones = 0, forces = 0;
        for (int zone = start; zone <= 9; zone++)
        {
            zones |= 1 << zone;
            forces |= force << 3 * zone;
        }
        BinaryPrimitives.WriteInt16LittleEndian(block[1..], (short)zones);
        BinaryPrimitives.WriteInt32LittleEndian(block[3..], forces);
    }
}
