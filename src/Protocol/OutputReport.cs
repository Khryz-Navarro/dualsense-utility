namespace DualSenseUtility;

public static class OutputReport
{
    /// <summary>
    /// Builds a report that applies what differs between the profile and what was sent before (null: nothing sent yet, or no profile to apply)
    /// and runs or stops the test buzz.
    /// length is the output length Windows reports for the device; the report is padded with zeros up to it.
    /// </summary>
    public static byte[] Build(Profile? profile, Profile? sent, bool buzz, bool releaseLights, bool newVibration, bool bluetooth, int sequence, int length) => throw new NotImplementedException();
}
