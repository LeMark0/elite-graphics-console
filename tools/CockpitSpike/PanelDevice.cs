using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class PanelDevice
{
    private const string HardwareId = "vid_06a3&pid_0d67#";
    private const uint PresentOnly = 0;
    private const uint BufferSmall = 0x1a;
    private const uint Success = 0;
    private const int HidSuccess = 0x00110000;

    internal static SafeFileHandle Open(string path, bool forLedTest = false)
    {
        const uint genericRead = 0x80000000;
        const uint genericWrite = 0x40000000;
        const uint shareReadWrite = 3;
        const uint openExisting = 3;
        const uint overlapped = 0x40000000;
        var access = forLedTest ? genericRead | genericWrite : genericRead;
        var handle = CreateFileW(path, access, shareReadWrite, 0, openExisting, forLedTest ? 0 : overlapped, 0);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new Win32Exception(error);
        }
        return handle;
    }

    internal static string[] Find()
    {
        HidD_GetHidGuid(out var hidGuid);
        while (true)
        {
            CheckConfigResult(CM_Get_Device_Interface_List_SizeW(out var chars, ref hidGuid, 0, PresentOnly));
            var buffer = new char[chars];
            var result = CM_Get_Device_Interface_ListW(ref hidGuid, 0, buffer, chars, PresentOnly);
            if (result == BufferSmall)
                continue;
            CheckConfigResult(result);
            return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries)
                .Where(path => path.Contains(HardwareId, StringComparison.OrdinalIgnoreCase)
                    || path.Contains("vid_06a3&pid_0d67&", StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
    }

    internal static (int Input, int Feature) ReportLengths(SafeFileHandle handle)
    {
        if (HidD_GetPreparsedData(handle, out var data) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        try
        {
            var result = HidP_GetCaps(data, out var caps);
            if (result != HidSuccess)
                throw new IOException($"HidP_GetCaps returned 0x{result:x8}.");
            return (caps.InputReportByteLength, caps.FeatureReportByteLength);
        }
        finally
        {
            HidD_FreePreparsedData(data);
        }
    }

    internal static void SetLeds(SafeFileHandle handle, int length, byte mask)
    {
        if (length < 2)
            throw new IOException("The HID descriptor has no compatible LED feature report.");
        var feature = new byte[length];
        feature[1] = mask;
        if (HidD_SetFeature(handle, feature, feature.Length) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    private static void CheckConfigResult(uint result)
    {
        if (result != Success)
            throw new IOException($"HID enumeration returned CONFIGRET 0x{result:x}.");
    }

    // Only the report lengths are consumed. The native HIDP_CAPS structure is 64 bytes.
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct HidCaps
    {
        [FieldOffset(4)] public ushort InputReportByteLength;
        [FieldOffset(8)] public ushort FeatureReportByteLength;
    }

    [DllImport("hid.dll")]
    private static extern void HidD_GetHidGuid(out Guid guid);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share,
        nint security, uint disposition, uint flags, nint template);

    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern uint CM_Get_Device_Interface_List_SizeW(out uint length, ref Guid guid,
        nint deviceId, uint flags);

    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_Device_Interface_ListW(ref Guid guid, nint deviceId,
        [Out] char[] buffer, uint length, uint flags);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern byte HidD_GetPreparsedData(SafeFileHandle handle, out nint data);

    [DllImport("hid.dll")]
    private static extern byte HidD_FreePreparsedData(nint data);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(nint data, out HidCaps caps);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern byte HidD_SetFeature(SafeFileHandle handle, byte[] report, int length);
}
