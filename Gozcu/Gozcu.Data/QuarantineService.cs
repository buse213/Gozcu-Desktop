using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Gozcu.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gozcu.Data;

/// <summary>Çalışan bir sürecin kısa bilgisi (Process nesnesi dışarı sızmasın, kapatılması unutulmasın diye).</summary>
public sealed record RunningProcessInfo(int Id, string Name);

public enum RestoreResult
{
    Restored,       // dosya özgün yoluna döndü
    NotFound,       // kayıt ya da karantinadaki dosya yok
    TargetExists,   // özgün yolda başka bir dosya var; kullanıcı onaylarsa overwrite: true ile tekrar çağrılır
    HashMismatch    // karantinadaki dosya değiştirilmiş, geri yüklenmedi
}

/// <summary>
/// GOZ-17 (US-013): Karantina. Dosya silinmez; yetkileri kısıtlanmış bir klasöre taşınır,
/// özgün yolu, özeti ve tarihi QuarantineItems tablosunda saklanır, istenince geri yüklenir.
/// </summary>
public sealed class QuarantineService
{
    private readonly GozcuDbContext _dbContext;
    private readonly string _quarantineDirectory;

    public QuarantineService(GozcuDbContext dbContext, string? quarantineDirectory = null)
    {
        _dbContext = dbContext;
        _quarantineDirectory = quarantineDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gozcu", "Quarantine");
        Directory.CreateDirectory(_quarantineDirectory);
        IsDirectoryRestricted = TryRestrictDirectory(_quarantineDirectory);
    }

    /// <summary>Klasör yetkileri kısıtlanabildi mi? (Kısıtlanamazsa karantina yine çalışır.)</summary>
    public bool IsDirectoryRestricted { get; }

    /// <summary>
    /// Windows klasörünün altındaki dosyalar korunur. Konuma bakılır, ada DEĞİL:
    /// AppData'daki sahte bir svchost.exe (ad taklidi, GOZ-30) karantinaya alınabilmeli.
    /// </summary>
    public static bool IsProtectedSystemFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        string fullPath;
        try { fullPath = Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return false; }

        string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
        return fullPath.StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Bu dosyadan çalışan süreçler. Yalnızca ada değil yola bakılır (aynı adlı başka programlar karışmasın).</summary>
    public IReadOnlyList<RunningProcessInfo> FindRunningProcessesForFile(string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);
        string baseName = Path.GetFileNameWithoutExtension(fullPath);
        var result = new List<RunningProcessInfo>();

        foreach (Process process in Process.GetProcessesByName(baseName))
        {
            using (process)
            {
                string? processPath;
                try { processPath = process.MainModule?.FileName; }
                catch { processPath = null; }   // erişim yoksa (ör. yönetici süreci) bu süreci atla

                if (processPath is not null && string.Equals(processPath, fullPath, StringComparison.OrdinalIgnoreCase))
                    result.Add(new RunningProcessInfo(process.Id, process.ProcessName));
            }
        }

        return result;
    }

    /// <param name="stopRunningProcesses">
    /// Dosyadan çalışan süreç varsa kapatılsın mı? Arayüz önce kullanıcıya sorar.
    /// false iken çalışan süreç varsa işlem yapılmaz: çalışan bir program taşınsa bile çalışmaya devam ederdi.
    /// </param>
    public async Task<QuarantineItem> QuarantineFileAsync(
        string sourcePath,
        string? processName = null,
        string? reason = null,
        bool stopRunningProcesses = false,
        CancellationToken cancellationToken = default)
    {
        if (IsProtectedSystemFile(sourcePath))
            throw new InvalidOperationException("Windows klasöründeki sistem dosyaları karantinaya alınamaz.");

        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Karantinaya alınacak dosya bulunamadı.", sourcePath);

        string fullSourcePath = Path.GetFullPath(sourcePath);

        var running = FindRunningProcessesForFile(fullSourcePath);
        if (running.Count > 0)
        {
            if (!stopRunningProcesses)
                throw new InvalidOperationException("Dosya şu anda çalışıyor. Önce ilgili süreçlerin kapatılması gerekiyor.");
            StopProcesses(running);
        }

        string hash = Gozcu.Detection.FileHash.TryComputeSha256(fullSourcePath)
            ?? throw new IOException("Dosya okunamadı, özeti hesaplanamadı.");

        string targetPath = Path.Combine(_quarantineDirectory, $"{Guid.NewGuid():N}.qtn");

        try
        {
            File.Move(fullSourcePath, targetPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InvalidOperationException("Dosya taşınamadı: yönetici izni gerekebilir.", ex);
        }
        catch (IOException ex)
        {
            throw new InvalidOperationException("Dosya taşınamadı: başka bir program kullanıyor olabilir.", ex);
        }

        var item = new QuarantineItem
        {
            OriginalPath = fullSourcePath,
            QuarantinePath = targetPath,
            FileHash = hash,
            QuarantinedAtUtc = DateTime.UtcNow,
            ProcessName = processName,
            Reason = reason
        };

        try
        {
            _dbContext.QuarantineItems.Add(item);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Kayıt yazılamadıysa dosyayı yerine geri koy: kaydı olmayan dosya geri yüklenemezdi.
            _dbContext.Entry(item).State = EntityState.Detached;
            File.Move(targetPath, fullSourcePath);
            throw;
        }

        return item;
    }

    /// <param name="overwrite">Özgün yolda başka bir dosya varsa üzerine yazılsın mı (kullanıcı onayıyla).</param>
    public async Task<RestoreResult> RestoreFileAsync(
        int quarantineItemId,
        bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        QuarantineItem? item = await _dbContext.QuarantineItems
            .FirstOrDefaultAsync(x => x.Id == quarantineItemId, cancellationToken);

        if (item is null || !File.Exists(item.QuarantinePath))
            return RestoreResult.NotFound;

        // Karantinadaki dosya değiştirildiyse geri yüklemeyiz.
        string? currentHash = Gozcu.Detection.FileHash.TryComputeSha256(item.QuarantinePath);
        if (!string.Equals(currentHash, item.FileHash, StringComparison.OrdinalIgnoreCase))
            return RestoreResult.HashMismatch;

        if (File.Exists(item.OriginalPath) && !overwrite)
            return RestoreResult.TargetExists;

        string? originalDir = Path.GetDirectoryName(item.OriginalPath);
        if (!string.IsNullOrWhiteSpace(originalDir))
            Directory.CreateDirectory(originalDir);

        File.Move(item.QuarantinePath, item.OriginalPath, overwrite);

        try
        {
            _dbContext.QuarantineItems.Remove(item);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Kayıt silinemediyse dosyayı karantinaya geri koy, kayıt ile dosya tutarlı kalsın.
            _dbContext.Entry(item).State = EntityState.Unchanged;
            File.Move(item.OriginalPath, item.QuarantinePath);
            throw;
        }

        return RestoreResult.Restored;
    }

    /// <summary>Karantinadaki öğeler (geri yükleme ekranı için), en yenisi üstte.</summary>
    public async Task<IReadOnlyList<QuarantineItem>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.QuarantineItems
            .AsNoTracking()
            .OrderByDescending(x => x.QuarantinedAtUtc)
            .ToListAsync(cancellationToken);

    private static void StopProcesses(IEnumerable<RunningProcessInfo> processes)
    {
        foreach (var info in processes)
        {
            try
            {
                using Process process = Process.GetProcessById(info.Id);
                process.Kill();
                if (!process.WaitForExit(5000))
                    throw new InvalidOperationException($"{info.Name} (PID {info.Id}) kapatılamadı.");
            }
            catch (ArgumentException)
            {
                // Süreç bu arada zaten kapanmış.
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                throw new InvalidOperationException($"{info.Name} (PID {info.Id}) kapatılamadı: yönetici izni gerekebilir.", ex);
            }
        }
    }

    /// <summary>
    /// Karantina klasörünü yalnızca SYSTEM, Yöneticiler ve geçerli kullanıcı erişebilecek şekilde kısıtlar.
    /// Kullanıcıya çalıştırma (Execute) yetkisi verilmez. Başarısız olursa karantina yine çalışır.
    /// </summary>
    private static bool TryRestrictDirectory(string directory)
    {
        try
        {
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);

            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

            security.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));

            var currentUser = WindowsIdentity.GetCurrent().User;
            if (currentUser is not null)
                security.AddAccessRule(new FileSystemAccessRule(
                    currentUser,
                    FileSystemRights.Modify & ~FileSystemRights.ExecuteFile,
                    inherit, PropagationFlags.None, AccessControlType.Allow));

            new DirectoryInfo(directory).SetAccessControl(security);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException
                                       or PlatformNotSupportedException or IOException)
        {
            return false;
        }
    }
}
