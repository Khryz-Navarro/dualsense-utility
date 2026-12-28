using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DualSenseUtility;

/// <summary>Locked means another program has opened the controller for itself alone.</summary>
public enum LinkStatus { Searching, Connected, Locked }

/// <summary>Finds the controller, keeps reading it, and sends it the profile. Use it from the UI thread.</summary>
public sealed class ControllerLink : IDisposable
{
    /// <summary>Parts of the paths Windows lists: DualSense and DualSense Edge, USB before Bluetooth.</summary>
    static readonly string[] Ids = ["vid_054c&pid_0ce6", "vid_054c&pid_0df2", "vid&0002054c_pid&0ce6", "vid&0002054c_pid&0df2"];

    // The UI thread and the loop share these.
    volatile LinkStatus status;
    volatile bool bluetooth, background, resend, buzz;
    volatile InputState? state;
    volatile Profile? profile;
    volatile int seen;

    readonly CancellationTokenSource stop = new();
    readonly SemaphoreSlim signal = new(0);
    SynchronizationContext? context;
    Task? loop;
    (LinkStatus, bool, int?, PowerState?) reported;

    /// <summary>Status, connection type, battery or charging changed. Raised on the thread that called Start.</summary>
    public event Action? Changed;

    public LinkStatus Status => status;
    public bool Bluetooth => bluetooth;

    /// <summary>The newest reading, or null when nothing is connected.</summary>
    public InputState? State => state;

    /// <summary>Every button pressed since the last ResetSeen, including taps too short to see.</summary>
    public Buttons Seen => (Buttons)seen;
    public void ResetSeen() => seen = 0;

    /// <summary>Sent now and again on every connect. Null means: never touch the controller's settings.</summary>
    public Profile? Profile
    {
        get => profile;
        set { profile = value; signal.Release(); }
    }

    /// <summary>Sends the whole profile once more, for example after Steam changed the lights.</summary>
    public void Resend() { resend = true; signal.Release(); }

    /// <summary>Windows reported that a device came or went: look again now instead of at the next check.</summary>
    public void Wake() => signal.Release();

    /// <summary>True while the window is hidden: one reading every few seconds is enough.</summary>
    public bool Background
    {
        get => background;
        set { background = value; if (!value) signal.Release(); }
    }

    // async void on purpose: a bug in the loop then ends the app with an error instead of freezing the picture.
    public async void Start()
    {
        context = SynchronizationContext.Current;
        await (loop = Task.Run(Run));
    }

    /// <summary>A short test vibration at the profile's strength.</summary>
    public void Buzz() { buzz = true; signal.Release(); }

    /// <summary>Puts triggers and vibration back to normal, then lets go of the controller. Takes a second at most.</summary>
    public void Dispose()
    {
        stop.Cancel();
        signal.Release();
        loop?.Wait(1000);
    }

    async Task Run()
    {
        while (!stop.IsCancellationRequested)
        {
            var result = LinkStatus.Searching;
            try
            {
                if (Find() is string path) await Session(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                if (e is UnauthorizedAccessException || e.HResult == Native.SharingViolation) result = LinkStatus.Locked;
            }
            bool wasConnected = status == LinkStatus.Connected;
            status = result;
            state = null;
            Notify();
            // Lost: cable or Bluetooth may have taken over already, so look at once. Never connected: probably asleep, so wait.
            if (!wasConnected) await Nap();
        }
    }

    // shortcut: only the first controller Windows lists is used, add a choice when people connect two.
    static string? Find()
    {
        var hid = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");
        char[] list;
        do
        {
            Native.CM_Get_Device_Interface_List_SizeW(out uint length, ref hid, null, 0);
            list = new char[length];
        }
        while (Native.CM_Get_Device_Interface_ListW(ref hid, null, list, (uint)list.Length, 0) == Native.BufferTooSmall);
        var paths = new string(list).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        return Ids.SelectMany(id => paths.Where(path => path.Contains(id, StringComparison.OrdinalIgnoreCase))).FirstOrDefault();
    }

    /// <summary>One connection. It returns or throws when the controller is gone or the app closes.</summary>
    async Task Session(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, 0, FileOptions.Asynchronous);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); // reads hang when the controller falls asleep
        CancellationToken TwoSeconds() { limit.CancelAfter(2000); return limit.Token; }

        var device = stream.SafeFileHandle;
        if (!Native.HidD_GetPreparsedData(device, out var description)) throw new IOException("Windows cannot describe the controller.");
        Native.HidP_GetCaps(description, out var caps);
        Native.HidD_FreePreparsedData(description);

        bluetooth = path.Contains("vid&", StringComparison.OrdinalIgnoreCase);
        // Over Bluetooth, full reports only start once a feature was read, so this comes before the first reading.
        bool newVibration = BinaryPrimitives.ReadUInt16LittleEndian(Feature(device, 0x20, 64).AsSpan(44)) >= 0x0215;
        var motion = MotionScale.Parse(Feature(device, 0x05, 41));

        var input = new byte[caps.InputReportByteLength];
        long connectedAt = 0, buzzUntil = 0; // buzzUntil is 0 when there is no buzz
        Profile? sent = null;
        int sequence = 0;
        ValueTask Write(Profile? next, Profile? previous, CancellationToken token, bool releaseLights = false) => stream.WriteAsync(
            OutputReport.Build(next, previous, buzzUntil != 0, releaseLights, newVibration, bluetooth, sequence++, caps.OutputReportByteLength), token);

        try
        {
            while (true)
            {
                var token = TwoSeconds(); // for all tries together: a controller that sends only nonsense is as good as gone
                InputState? reading;
                do
                {
                    int length = await stream.ReadAsync(input, token);
                    if (length == 0) return;
                    reading = InputReport.Parse(input.AsSpan(0, length), bluetooth, motion);
                }
                while (reading is null);

                long now = Environment.TickCount64;
                if (status != LinkStatus.Connected)
                {
                    connectedAt = now;
                    buzz = false; // asked for before there was a controller
                }
                state = reading;
                status = LinkStatus.Connected;
                Interlocked.Or(ref seen, (int)reading.Buttons);
                Notify();

                bool startBuzz = Interlocked.Exchange(ref buzz, false);
                if (startBuzz || (buzzUntil != 0 && now >= buzzUntil))
                {
                    buzzUntil = startBuzz ? now + 600 : 0;
                    await Write(null, null, TwoSeconds());
                }

                // The controller ignores lights until its Bluetooth light animation is over, and Steam sets its own right
                // after a connect. Four seconds let both go first.
                if (profile is Profile wanted && now - connectedAt >= 4000)
                {
                    bool all = Interlocked.Exchange(ref resend, false) || sent is null;
                    if (all || wanted != sent)
                    {
                        if (sent is null && bluetooth) await Write(null, null, TwoSeconds(), releaseLights: true);
                        var previous = all ? null : sent;
                        sent = wanted; // before the write, because one that is cut short may still have arrived
                        await Write(wanted, previous, TwoSeconds());
                    }
                }

                if (background && buzzUntil == 0 && (profile is null || profile == sent))
                {
                    limit.CancelAfter(Timeout.Infinite); // left running, it would end the next read
                    await Nap();
                    Native.HidD_FlushQueue(device); // the reports Windows kept meanwhile are old
                }
            }
        }
        finally
        {
            // Without this the triggers stay stiff, or the buzz goes on, after the app closes.
            if (stop.IsCancellationRequested && sequence > 0)
            {
                buzzUntil = 0;
                using var last = new CancellationTokenSource(500); // the usual limit is already cancelled
                await Write(sent is null ? null : sent with { L2 = new(), R2 = new(), VibrationStrength = 8 }, sent, last.Token);
            }
        }
    }

    /// <summary>Reads a feature report. A sleeping controller takes seconds to fail.</summary>
    static byte[] Feature(SafeFileHandle device, byte id, int length)
    {
        var report = new byte[length];
        report[0] = id;
        if (!Native.HidD_GetFeature(device, report, length)) throw new IOException($"Feature {id:X2}: error {Marshal.GetLastPInvokeError()}");
        return report;
    }

    /// <summary>Waits for a signal, 10 seconds at most.</summary>
    async Task Nap()
    {
        await signal.WaitAsync(10_000);
        while (signal.Wait(0)) { } // one look answers every signal so far
    }

    void Notify()
    {
        var current = (status, bluetooth, state?.Battery, state?.Power);
        if (current == reported) return;
        reported = current;
        context?.Post(_ => { if (!stop.IsCancellationRequested) Changed?.Invoke(); }, null);
    }
}
