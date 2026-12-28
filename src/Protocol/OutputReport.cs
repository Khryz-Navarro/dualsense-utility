namespace DualSenseUtility;

public static class OutputReport
{
    /// <summary>
    /// Builds a report that applies the profile (null leaves lights, triggers and strength alone) and runs or stops the test buzz.
    /// length is the output length Windows reports for the device; the report is padded with zeros up to it.
    /// </summary>
    public static byte[] Build(Profile? profile, bool buzz, bool releaseLights, bool newVibration, bool bluetooth, int sequence, int length) => throw new NotImplementedException();
}
