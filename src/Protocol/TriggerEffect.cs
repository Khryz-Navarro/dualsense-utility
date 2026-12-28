namespace DualSenseUtility;

public static class TriggerEffect
{
    public const int Size = 11;

    /// <summary>Writes one trigger's effect. Out of range numbers are clamped, because profiles can be edited by hand.</summary>
    public static void Write(Span<byte> block, TriggerSetting setting) => throw new NotImplementedException();
}
