using System.Buffers.Binary;

namespace DualSenseUtility;

public static class OutputReport
{
    /// <summary>
    /// Builds a report that applies the profile (null leaves lights, triggers and strength alone) and runs or stops the test buzz.
    /// sent is the profile the controller already has, or null when unknown. Only what differs from it is applied, so that
    /// dragging the color slider does not overwrite trigger effects a game has set.
    /// length is the output length Windows reports for the device; the report is padded with zeros up to it.
    /// </summary>
    public static byte[] Build(
        Profile? profile, Profile? sent, bool buzz, bool releaseLights, bool newVibration, bool bluetooth, int sequence, int length)
    {
        var report = new byte[Math.Max(length, bluetooth ? 78 : 48)];
        var block = report.AsSpan(bluetooth ? 3 : 1, 47);
        // The controller only looks at the values whose flags are set in bytes 0, 1 and 38.
        if (profile != null)
        {
            if (profile.R2 != sent?.R2) block[0] |= 0x04;
            if (profile.L2 != sent?.L2) block[0] |= 0x08;
            if ((profile.R, profile.G, profile.B) != (sent?.R, sent?.G, sent?.B)) block[1] |= 0x04;
            if (profile.PlayerLights != sent?.PlayerLights) block[1] |= 0x10;
            if (profile.VibrationStrength != sent?.VibrationStrength) block[1] |= 0x40;

            TriggerEffect.Write(block.Slice(10, TriggerEffect.Size), profile.R2);
            TriggerEffect.Write(block.Slice(21, TriggerEffect.Size), profile.L2);
            // The low half weakens the vibration motors. The high half would weaken the trigger effects, so it stays 0.
            block[36] = (byte)(8 - Math.Clamp(profile.VibrationStrength, 1, 8));
            block[43] = (byte)((profile.PlayerLights & 0x1F) | 0x20); // 0x20: change at once instead of fading
            (block[44], block[45], block[46]) = (profile.R, profile.G, profile.B);
        }
        // Without these flags the vibration stops and the motors go back to games.
        if (buzz)
        {
            block[2] = block[3] = 200;
            block[0] |= 0x02;
            if (newVibration) block[38] |= 0x04;
            else block[0] |= 0x01;
        }
        if (releaseLights) block[1] |= 0x08;

        if (bluetooth)
        {
            report[0] = 0x31;
            report[1] = (byte)((sequence & 15) << 4);
            report[2] = 0x10;
            BinaryPrimitives.WriteUInt32LittleEndian(report.AsSpan(74), Crc32.Compute(0xA2, report.AsSpan(0, 74)));
        }
        else report[0] = 0x02;
        return report;
    }
}
