namespace DualSenseUtility;

public static class Crc32
{
    /// <summary>The checksum on every Bluetooth report. The seed byte is 0xA1 for input and 0xA2 for output.</summary>
    public static uint Compute(byte seed, ReadOnlySpan<byte> data) => throw new NotImplementedException();
}
