using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DualSenseUtility;

/// <summary>The Windows calls behind ControllerLink that .NET has no version of.</summary>
static class Native
{
    /// <summary>From CM_Get_Device_Interface_ListW: a device was added after the size was asked.</summary>
    public const int BufferTooSmall = 0x1A;

    /// <summary>The HResult of an IOException when another program has the file for itself alone.</summary>
    public const int SharingViolation = unchecked((int)0x80070020);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    public static extern int CM_Get_Device_Interface_List_SizeW(out uint length, ref Guid kind, string? device, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    public static extern int CM_Get_Device_Interface_ListW(ref Guid kind, string? device, [Out] char[] list, uint length, uint flags);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_GetFeature(SafeFileHandle device, byte[] report, int length);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_FlushQueue(SafeFileHandle device);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data);

    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_FreePreparsedData(IntPtr data);

    [DllImport("hid.dll")]
    public static extern int HidP_GetCaps(IntPtr data, out Caps caps);

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct Caps
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
    }
}
