using System.Runtime.InteropServices;
using System.Text;

namespace Gozcu.Scanner;

internal static class NativeProcess
{
    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW",
        SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(
        IntPtr process, int flags, StringBuilder name, ref int size);

    // Düşük yetkiyle yolu okur; Process.MainModule'ün erişemediği çoğu süreçte çalışır.
    public static string? TryGetPath(int pid)
    {
        IntPtr handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero)
            return null;

        try
        {
            var builder = new StringBuilder(1024);
            int size = builder.Capacity;
            return QueryFullProcessImageName(handle, 0, builder, ref size)
                ? builder.ToString(0, size)
                : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }
}