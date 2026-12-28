using System.Runtime.InteropServices;

namespace DualSenseUtility.Tests;

[TestClass]
public class ProtocolTests
{
    // Every field has its own value and unused bytes are 0xEE, so a wrong offset shows up.
    static readonly byte[] State =
    [
        0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0xEE,       // left stick, right stick, L2, R2
        0x13, 0x91, 0xFC, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, // buttons, and five set bits that mean nothing
        0x64, 0x00, 0x38, 0xFF, 0x2C, 0x01,             // gyro 100, -200, 300
        0x0A, 0x10, 0x14, 0xE0, 0x1E, 0x08,             // accel 4106, -8172, 2078
        0x78, 0x56, 0x34, 0x12, 0xEE,                   // sensor time
        0x05, 0xE8, 0x43, 0x1F,                         // touching at 1000, 500
        0x86, 0xD2, 0xB4, 0x3D,                         // not touching, last at 1234, 987
        0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE,
        0x16,                                           // battery: level 6, charging
        0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE,
    ];

    static readonly byte[] Usb = [0x01, .. State];

    static readonly byte[] Bluetooth =
    [
        0x31, 0xEE, .. State, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE, 0xEE,
        0x1B, 0xB8, 0xD0, 0xF8, // zlib.crc32 of 0xA1 and the 74 bytes above
    ];

    static readonly MotionScale Motion = new(new(0.5f, 0.25f, 2), new(1f / 8192, 1f / 4096, 1f / 2048), new(10, 20, 30));

    static readonly InputState Expected = new(
        new(0x11, 0x12), new(0x13, 0x14), 0x15, 0x16,
        Buttons.DpadRight | Buttons.DpadDown | Buttons.Square | Buttons.L1 | Buttons.Create | Buttons.R3 | Buttons.Mute,
        new(true, 1000, 500), new(false, 1234, 987),
        new(50, -50, 600), new(0.5f, -2, 1),
        65, PowerState.Charging, 0x12345678);

    /// <summary>The numbers a controller stores about its motion sensors.</summary>
    static byte[] Feature05(params short[] values) => [0x05, .. MemoryMarshal.AsBytes<short>(values)];

    static readonly Profile Sample = new()
    {
        R = 0x11, G = 0x22, B = 0x33, PlayerLights = 0b10101, VibrationStrength = 3,
        R2 = new() { Mode = TriggerMode.Resistance }, L2 = new() { Mode = TriggerMode.Click },
    };

    static byte[] Build(Profile? profile = null, Profile? sent = null, bool buzz = false, bool releaseLights = false,
        bool newVibration = false, bool bluetooth = false, int sequence = 0, int length = 0) =>
        OutputReport.Build(profile, sent, buzz, releaseLights, newVibration, bluetooth, sequence, length);

    [TestMethod]
    public void A_reading_captured_from_a_real_controller_makes_sense()
    {
        var motion = MotionScale.Parse(Convert.FromHexString("05FFFFFFFF0000B52249DD5222ACDDD2222EDD1C021C02D11F0EE0B81F9CDF3C2055E0040065D94E65"));
        var state = InputReport.Parse(Convert.FromHexString(
            "31A18180837A00000108000000764DFB2F0500FEFFFEFFD80204200007779242060E8000000080" +
            "00000000090900000000005F954206010000FE6DD8DF698CB60A0000000000000000004D1F4C3A"), true, motion);

        // It was lying still on a desk, not charging.
        Assert.IsNotNull(state);
        Assert.AreEqual((new Stick(129, 128), new Stick(131, 122), Buttons.None), (state.Left, state.Right, state.Buttons));
        Assert.AreEqual((15, PowerState.Discharging, false, false), (state.Battery, state.Power, state.Touch1.Active, state.Touch2.Active));
        Assert.AreEqual(1, state.Accel.Length(), 0.05); // only gravity
        Assert.AreEqual(0, state.Gyro.Length(), 1);
    }

    [TestMethod]
    public void Checksum_gives_the_known_value() =>
        Assert.AreEqual(0xCBF43926, Crc32.Compute((byte)'1', "23456789"u8));

    [TestMethod]
    public void Usb_and_Bluetooth_reports_give_the_whole_state()
    {
        Assert.AreEqual(Expected, InputReport.Parse(Usb, false, Motion));
        Assert.AreEqual(Expected, InputReport.Parse(Bluetooth, true, Motion));
    }

    [TestMethod]
    public void The_buffer_may_be_longer_than_the_report()
    {
        Assert.AreEqual(Expected, InputReport.Parse([.. Usb, 0xEE], false, Motion));
        Assert.AreEqual(Expected, InputReport.Parse([.. Bluetooth, 0xEE], true, Motion));
    }

    [TestMethod]
    public void Empty_short_and_wrong_id_reports_give_null()
    {
        for (int length = 0; length < Usb.Length; length++)
            Assert.IsNull(InputReport.Parse(Usb.AsSpan(0, length), false, Motion));
        for (int length = 0; length < Bluetooth.Length; length++)
            Assert.IsNull(InputReport.Parse(Bluetooth.AsSpan(0, length), true, Motion));

        Assert.IsNull(InputReport.Parse(Bluetooth, false, Motion));
        // Bluetooth sends short 0x01 reports until it switches to full ones.
        Assert.IsNull(InputReport.Parse([.. Usb, .. new byte[14]], true, Motion));
    }

    [TestMethod]
    public void Any_flipped_bit_on_Bluetooth_gives_null()
    {
        for (int bit = 0; bit < Bluetooth.Length * 8; bit++)
        {
            byte[] report = [.. Bluetooth];
            report[bit / 8] ^= (byte)(1 << bit % 8);
            Assert.IsNull(InputReport.Parse(report, true, Motion), $"bit {bit}");
        }
    }

    [TestMethod]
    [DataRow(0, Buttons.DpadUp)]
    [DataRow(1, Buttons.DpadUp | Buttons.DpadRight)]
    [DataRow(2, Buttons.DpadRight)]
    [DataRow(3, Buttons.DpadRight | Buttons.DpadDown)]
    [DataRow(4, Buttons.DpadDown)]
    [DataRow(5, Buttons.DpadDown | Buttons.DpadLeft)]
    [DataRow(6, Buttons.DpadLeft)]
    [DataRow(7, Buttons.DpadLeft | Buttons.DpadUp)]
    [DataRow(8, Buttons.None)]
    [DataRow(15, Buttons.None)]
    public void Dpad(int value, Buttons expected)
    {
        var report = new byte[64];
        (report[0], report[8]) = (0x01, (byte)value);
        Assert.AreEqual(expected, InputReport.Parse(report, false, Motion)?.Buttons);
    }

    [TestMethod]
    [DataRow(0x00, 5, PowerState.Discharging)]
    [DataRow(0x0A, 100, PowerState.Discharging)]
    [DataRow(0x19, 95, PowerState.Charging)]
    [DataRow(0x20, 100, PowerState.Full)]
    [DataRow(0x34, 45, PowerState.Error)]
    [DataRow(0xF4, 45, PowerState.Error)]
    public void Battery(int value, int percent, PowerState power)
    {
        var report = new byte[64];
        (report[0], report[53]) = (0x01, (byte)value);
        var state = InputReport.Parse(report, false, Motion);
        Assert.AreEqual((percent, power), (state?.Battery, state?.Power));
    }

    [TestMethod]
    public void Motion_scale_comes_from_the_stored_numbers()
    {
        // The sums do not fit in 16 bits, and the bias of Z is outside its plus and minus.
        var stored = Feature05(
            5, -5, 5000,                                // gyro bias
            20005, -19995, 9995, -10005, 0, 0,          // gyro plus and minus of X, Y, Z
            20001, 19999,                               // speed
            20100, -19900, 4046, -4146, 2073, -2023);   // accel plus and minus of X, Y, Z
        Assert.AreEqual(
            new MotionScale(new(1, 2, 4), new(1f / 20000, 1f / 4096, 1f / 2048), new(100, -50, 25)),
            MotionScale.Parse(stored));
    }

    [TestMethod]
    public void Motion_scale_falls_back_to_the_usual_numbers()
    {
        const float gyro = 2048f / 32767, accel = 1f / 8192;
        var usual = new MotionScale(new(gyro), new(accel), default);
        Assert.AreEqual(usual, MotionScale.Parse(new byte[41]));
        Assert.AreEqual(usual, MotionScale.Parse([]));

        // Only Y is unusable.
        var stored = Feature05(0, 7, 0, 100, -100, 7, 7, 50, -50, 100, 100, 1024, -1024, 9, 9, 512, -512);
        Assert.AreEqual(new MotionScale(new(1, gyro, 2), new(1f / 1024, accel, 1f / 512), default), MotionScale.Parse(stored));
        Assert.AreEqual(usual, MotionScale.Parse(stored.AsSpan(0, 34)));
    }

    [TestMethod]
    [DataRow("05-00-00-00-00-00-00-00-00-00-00", TriggerMode.Off, 3, 6, 6, 30)]
    [DataRow("21-F8-03-00-DA-B6-2D-00-00-00-00", TriggerMode.Resistance, 3, 6, 6, 30)]
    [DataRow("26-F8-03-00-DA-B6-2D-00-00-1E-00", TriggerMode.Vibration, 3, 6, 6, 30)]
    [DataRow("25-48-00-05-00-00-00-00-00-00-00", TriggerMode.Click, 3, 6, 6, 30)]
    // The ends of every range.
    [DataRow("21-FF-03-00-00-00-00-00-00-00-00", TriggerMode.Resistance, 0, 6, 1, 30)]
    [DataRow("21-00-02-00-00-00-38-00-00-00-00", TriggerMode.Resistance, 9, 6, 8, 30)]
    [DataRow("26-00-02-00-00-00-38-00-00-FF-00", TriggerMode.Vibration, 9, 6, 8, 255)]
    [DataRow("25-04-01-00-00-00-00-00-00-00-00", TriggerMode.Click, 2, 8, 1, 30)]
    // Beyond them.
    [DataRow("21-FF-03-FF-FF-FF-3F-00-00-00-00", TriggerMode.Resistance, -1, 6, 9, 30)]
    [DataRow("26-00-02-00-00-00-38-00-00-FF-00", TriggerMode.Vibration, 10, 6, 9, 256)]
    [DataRow("25-0C-00-07-00-00-00-00-00-00-00", TriggerMode.Click, 1, 1, 9, 30)]
    [DataRow("25-80-01-07-00-00-00-00-00-00-00", TriggerMode.Click, 8, 9, 9, 30)]
    [DataRow("05-00-00-00-00-00-00-00-00-00-00", TriggerMode.Resistance, 3, 6, 0, 30)]
    [DataRow("05-00-00-00-00-00-00-00-00-00-00", TriggerMode.Click, 3, 6, int.MinValue, 30)]
    [DataRow("05-00-00-00-00-00-00-00-00-00-00", TriggerMode.Vibration, 3, 6, 6, 0)]
    [DataRow("05-00-00-00-00-00-00-00-00-00-00", TriggerMode.Vibration, 3, 6, 6, -1)]
    [DataRow("05-00-00-00-00-00-00-00-00-00-00", (TriggerMode)99, 3, 6, 6, 30)]
    public void Trigger_effect(string expected, TriggerMode mode, int start, int end, int strength, int frequency)
    {
        var block = new byte[TriggerEffect.Size];
        Array.Fill<byte>(block, 0xEE);
        TriggerEffect.Write(block, new() { Mode = mode, Start = start, End = end, Strength = strength, Frequency = frequency });
        Assert.AreEqual(expected, BitConverter.ToString(block));
    }

    [TestMethod]
    public void Without_a_profile_only_the_buzz_and_the_lights_release_are_sent()
    {
        CollectionAssert.AreEqual((byte[])[0x02, .. new byte[47]], Build());
        CollectionAssert.AreEqual((byte[])[0x02, 0x03, 0, 200, 200, .. new byte[43]], Build(buzz: true));
        CollectionAssert.AreEqual((byte[])[0x02, 0x02, 0, 200, 200, .. new byte[34], 0x04, .. new byte[8]], Build(buzz: true, newVibration: true));
        CollectionAssert.AreEqual((byte[])[0x02, 0, 0x08, .. new byte[45]], Build(releaseLights: true));
        CollectionAssert.AreEqual((byte[])[0x02, .. new byte[47]], Build(newVibration: true));
    }

    [TestMethod]
    public void A_profile_fills_the_report()
    {
        byte[] expected =
        [
            0x02, 0x0C, 0x54, 0, 0, 0, 0, 0, 0, 0, 0,             // id, flags, motors
            0x21, 0xF8, 0x03, 0x00, 0xDA, 0xB6, 0x2D, 0, 0, 0, 0, // R2
            0x25, 0x48, 0x00, 0x05, 0, 0, 0, 0, 0, 0, 0,          // L2
            0, 0, 0, 0, 0x05, 0, 0, 0, 0, 0, 0,                   // vibration reduction
            0x35, 0x11, 0x22, 0x33,                               // player lights, color
        ];
        CollectionAssert.AreEqual(expected, Build(Sample));

        (expected[1], expected[2], expected[3], expected[4], expected[39]) = (0x0E, 0x5C, 200, 200, 0x04);
        CollectionAssert.AreEqual(expected, Build(Sample, buzz: true, releaseLights: true, newVibration: true));
    }

    [TestMethod]
    public void Only_what_differs_from_the_sent_profile_is_flagged()
    {
        static string Flags(Profile profile, Profile? sent) => BitConverter.ToString(Build(profile, sent), 1, 2);

        Assert.AreEqual("0C-54", Flags(Sample, null));
        Assert.AreEqual("00-00", Flags(new(), new()));
        Assert.AreEqual("00-00", Flags(Sample with { Name = "Other" }, Sample));
        Assert.AreEqual("00-04", Flags(Sample with { R = 1 }, Sample));
        Assert.AreEqual("00-04", Flags(Sample with { G = 1 }, Sample));
        Assert.AreEqual("00-04", Flags(Sample with { B = 1 }, Sample));
        Assert.AreEqual("00-10", Flags(Sample with { PlayerLights = 1 }, Sample));
        Assert.AreEqual("00-40", Flags(Sample with { VibrationStrength = 1 }, Sample));
        Assert.AreEqual("04-00", Flags(Sample with { R2 = new() }, Sample));
        Assert.AreEqual("08-00", Flags(Sample with { L2 = new() }, Sample));
    }

    [TestMethod]
    [DataRow(8, 0x00)]
    [DataRow(1, 0x07)]
    [DataRow(9, 0x00)]
    [DataRow(0, 0x07)]
    [DataRow(int.MinValue, 0x07)]
    public void Vibration_strength_becomes_a_reduction(int strength, int expected) =>
        Assert.AreEqual(expected, Build(new() { VibrationStrength = strength })[37]);

    [TestMethod]
    public void Player_lights_use_five_bits() =>
        Assert.AreEqual(0x3F, Build(new() { PlayerLights = -1 })[44]);

    [TestMethod]
    public void Bluetooth_carries_the_same_block_with_a_checksum()
    {
        byte[] expected =
        [
            0x31, 0x50, 0x10, .. Build(Sample)[1..], .. new byte[24],
            0x4E, 0xE5, 0x33, 0xAB, // zlib.crc32 of 0xA2 and the 74 bytes above
        ];
        CollectionAssert.AreEqual(expected, Build(Sample, bluetooth: true, sequence: 0x15));
    }

    [TestMethod]
    [DataRow(false, 47, 48)]
    [DataRow(false, 64, 64)]
    [DataRow(true, 77, 78)]
    [DataRow(true, 547, 547)]
    public void Output_is_padded_to_the_length_Windows_wants(bool bluetooth, int length, int expected)
    {
        var shortest = Build(Sample, bluetooth: bluetooth);
        CollectionAssert.AreEqual(
            (byte[])[.. shortest, .. new byte[expected - shortest.Length]],
            Build(Sample, bluetooth: bluetooth, length: length));
    }
}
