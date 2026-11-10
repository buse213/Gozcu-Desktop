using Gozcu.Scanner.Models;

namespace Gozcu.Scanner;

public static class ProcessInfoExtensions
{
    private static readonly HashSet<string> KernelNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle", "System", "Registry", "Secure System", "Memory Compression"
    };

    // Çekirdeğin kendi süreçleri: diskte bir exe dosyası yok.
    public static bool IsKernelProcess(this ProcessInfo process)
        => process.Path is null && KernelNames.Contains(process.Name);
}