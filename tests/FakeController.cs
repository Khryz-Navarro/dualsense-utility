using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using Microsoft.Win32.SafeHandles;

namespace DualSenseUtility.Fake;

/// <summary>A controller without the hardware. Like a real one, it keeps its settings when a connection ends.</summary>
sealed class FakeController
{
    public volatile Buttons Buttons;
    public volatile int Outputs;
    public volatile bool Shaking;
    volatile string triggers = Normal;

    const string Normal = "L2 05, R2 05, vibration weakened by 0";
    public bool IsNormal => triggers == Normal && !Shaking;
    public override string ToString() => $"{triggers}, shaking: {Shaking}";

    public void Take(ReadOnlySpan<byte> report)
    {
        var block = report[(report[0] == 0x31 ? 3 : 1)..];
        var parts = triggers.Split(", ");
        if ((block[0] & 0x08) != 0) parts[0] = $"L2 {block[21]:X2}";
        if ((block[0] & 0x04) != 0) parts[1] = $"R2 {block[10]:X2}";
        if ((block[1] & 0x40) != 0) parts[2] = $"vibration weakened by {block[36]}";
        triggers = string.Join(", ", parts);
        Shaking = (block[0] & 0x03) != 0 && block[2] != 0;
        Outputs++;
    }

    public byte[] Report(bool bluetooth)
    {
        var report = new byte[bluetooth ? 78 : 64];
        report[0] = (byte)(bluetooth ? 0x31 : 0x01);
        var state = report.AsSpan(bluetooth ? 2 : 1);
        int buttons = (int)Buttons & ~0x0F | 8; // 8: nothing pressed on the d-pad
        (state[7], state[8], state[9], state[52]) = ((byte)buttons, (byte)(buttons >> 8), (byte)(buttons >> 16), 6);
        if (bluetooth) BinaryPrimitives.WriteUInt32LittleEndian(report.AsSpan(74), Crc32.Compute(0xA1, report.AsSpan(0, 74)));
        return report;
    }
}

/// <summary>The cable or Bluetooth, for as long as it is not disposed: a pipe that sends and takes the controller's reports.</summary>
sealed class Connection : IDisposable
{
    static readonly List<Connection> all = [];
    public static Connection[] All { get { lock (all) return [.. all]; } }

    readonly CancellationTokenSource gone = new();
    readonly NamedPipeServerStream pipe;
    readonly FakeController controller;
    public string Path { get; }
    public bool Bluetooth { get; }

    public Connection(FakeController controller, bool bluetooth)
    {
        (this.controller, Bluetooth) = (controller, bluetooth);
        var name = (bluetooth ? "vid&0002054c_pid&0ce6 " : "vid_054c&pid_0ce6 ") + Guid.NewGuid();
        Path = @"\\.\pipe\" + name;
        pipe = new(name, PipeDirection.InOut, 1, PipeTransmissionMode.Message, PipeOptions.Asynchronous);
        lock (all) all.Add(this);
        _ = Run(async () =>
        {
            await pipe.WaitForConnectionAsync(gone.Token);
            _ = Run(async () =>
            {
                var report = new byte[1024];
                while (await pipe.ReadAsync(report, gone.Token) > 0) controller.Take(report);
            });
            for (; ; await Task.Delay(1, gone.Token)) await pipe.WriteAsync(controller.Report(bluetooth), gone.Token);
        });
    }

    static async Task Run(Func<Task> work)
    {
        try { await work(); }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { }
    }

    public void Dispose()
    {
        lock (all) all.Remove(this);
        gone.Cancel();
        pipe.Dispose();
    }
}

/// <summary>Stands in for the app's Native. The app prefers the cable, so that is the one it has opened.</summary>
static class Native
{
    public const int BufferTooSmall = 0x1A, SharingViolation = unchecked((int)0x80070020);
    public struct Caps { public ushort InputReportByteLength, OutputReportByteLength; }

    static string Paths => string.Concat(Connection.All.Select(connection => connection.Path + '\0')) + '\0';
    static Connection? Opened => Connection.All.MinBy(connection => connection.Bluetooth);

    public static int CM_Get_Device_Interface_List_SizeW(out uint length, ref Guid kind, string? device, uint flags)
    {
        length = (uint)Paths.Length;
        return 0;
    }

    public static int CM_Get_Device_Interface_ListW(ref Guid kind, string? device, char[] list, uint length, uint flags)
    {
        var paths = Paths;
        if (paths.Length > length) return BufferTooSmall;
        paths.CopyTo(list);
        return 0;
    }

    public static bool HidD_GetFeature(SafeFileHandle device, byte[] report, int length) => Opened != null;
    public static bool HidD_FlushQueue(SafeFileHandle device) => true;
    public static bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data) { data = 0; return true; }
    public static bool HidD_FreePreparsedData(IntPtr data) => true;

    public static int HidP_GetCaps(IntPtr data, out Caps caps)
    {
        bool bluetooth = Opened?.Bluetooth ?? false;
        caps = new() { InputReportByteLength = (ushort)(bluetooth ? 78 : 64), OutputReportByteLength = (ushort)(bluetooth ? 547 : 48) };
        return 0;
    }
}
