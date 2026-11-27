using System.Diagnostics;
using System.Security.Cryptography;
using Gozcu.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gozcu.Data;

public sealed class QuarantineService
{
private static readonly HashSet<string> ProtectedProcessNames = new(StringComparer.OrdinalIgnoreCase)
{
    "svchost", "lsass", "csrss", "winlogon", "services", "explorer"
};

private readonly GozcuDbContext _dbContext;
private readonly string _quarantineDirectory;

public QuarantineService(GozcuDbContext dbContext, string? quarantineDirectory = null)
{
    _dbContext = dbContext;
    _quarantineDirectory = quarantineDirectory
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gozcu", "Quarantine");
    Directory.CreateDirectory(_quarantineDirectory);
}

public bool IsProtectedSystemProcess(string? processNameOrPath)
{
    if (string.IsNullOrWhiteSpace(processNameOrPath))
        return false;

    string name = Path.GetFileNameWithoutExtension(processNameOrPath);
    return ProtectedProcessNames.Contains(name);
}

public IReadOnlyList<Process> FindRunningProcessesForFile(string filePath)
{
    string baseName = Path.GetFileNameWithoutExtension(filePath);
    if (string.IsNullOrWhiteSpace(baseName))
        return Array.Empty<Process>();

    return Process.GetProcessesByName(baseName);
}

public async Task<QuarantineItem> QuarantineFileAsync(
    string sourcePath,
    string? processName = null,
    string? reason = null,
    CancellationToken cancellationToken = default)
{
    if (IsProtectedSystemProcess(processName) || IsProtectedSystemProcess(sourcePath))
        throw new InvalidOperationException("Kritik sistem süreçleri karantinaya alınamaz.");

    if (!File.Exists(sourcePath))
        throw new FileNotFoundException("Karantinaya alınacak dosya bulunamadı.", sourcePath);

    string fullSourcePath = Path.GetFullPath(sourcePath);
    string hash = await ComputeSha256Async(fullSourcePath, cancellationToken);
    string targetFileName = $"{Guid.NewGuid():N}.qtn";
    string targetPath = Path.Combine(_quarantineDirectory, targetFileName);

    File.Move(fullSourcePath, targetPath);

    var item = new QuarantineItem
    {
        OriginalPath = fullSourcePath,
        QuarantinePath = targetPath,
        FileHash = hash,
        QuarantinedAtUtc = DateTime.UtcNow,
        ProcessName = processName,
        Reason = reason
    };

    _dbContext.QuarantineItems.Add(item);
    await _dbContext.SaveChangesAsync(cancellationToken);
    return item;
}

public async Task<bool> RestoreFileAsync(int quarantineItemId, CancellationToken cancellationToken = default)
{
    QuarantineItem? item = await _dbContext.QuarantineItems
        .FirstOrDefaultAsync(x => x.Id == quarantineItemId, cancellationToken);

    if (item is null || !File.Exists(item.QuarantinePath))
        return false;

    string? originalDir = Path.GetDirectoryName(item.OriginalPath);
    if (!string.IsNullOrWhiteSpace(originalDir))
        Directory.CreateDirectory(originalDir);

    File.Move(item.QuarantinePath, item.OriginalPath, overwrite: true);
    _dbContext.QuarantineItems.Remove(item);
    await _dbContext.SaveChangesAsync(cancellationToken);
    return true;
}

private static async Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken)
{
    await using FileStream stream = File.OpenRead(filePath);
    byte[] hashBytes = await SHA256.HashDataAsync(stream, cancellationToken);
    return Convert.ToHexString(hashBytes);
}
}
