namespace DualSenseUtility;

public static class Crc32
{
    /// <summary>The checksum on every Bluetooth report. The seed byte is 0xA1 for input and 0xA2 for output.</summary>
    public static uint Compute(byte seed, ReadOnlySpan<byte> data)
    {
        uint crc = Add(0xFFFFFFFF, seed);
        foreach (byte value in data) crc = Add(crc, value);
        return ~crc;
    }

    static uint Add(uint crc, byte value)
    {
        crc ^= value;
        for (int bit = 0; bit < 8; bit++)
            crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xEDB88320;
        return crc;
    }
}
