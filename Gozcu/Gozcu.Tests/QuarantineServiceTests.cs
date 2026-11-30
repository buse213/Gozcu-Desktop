using System.Diagnostics;
using System.Security.Cryptography;
using Gozcu.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Gozcu.Tests;

/// <summary>GOZ-17: karantina testleri. Her test geçici bir klasör ve bellekte bir veritabanı kullanır.</summary>
public sealed class QuarantineServiceTests : IAsyncLifetime
{
    private readonly string _rootTempDir;
    private readonly string _quarantineDir;
    private readonly SqliteConnection _connection;
    private readonly GozcuDbContext _dbContext;
    private readonly QuarantineService _service;

    public QuarantineServiceTests()
    {
        _rootTempDir = Path.Combine(Path.GetTempPath(), "GozcuTests_" + Guid.NewGuid().ToString("N"));
        _quarantineDir = Path.Combine(_rootTempDir, "Quarantine");
        Directory.CreateDirectory(_rootTempDir);

        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<GozcuDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new GozcuDbContext(options);
        _service = new QuarantineService(_dbContext, _quarantineDir);
    }

    public async Task InitializeAsync()
    {
        await _dbContext.Database.MigrateAsync();   // EnsureCreated değil: migration'ın kendisi de test edilsin
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();

        try
        {
            if (Directory.Exists(_rootTempDir))
                Directory.Delete(_rootTempDir, recursive: true);
        }
        catch
        {
            // Temizlik başarısız olursa testi düşürmeyelim.
        }
    }

    private async Task<(string Path, byte[] Content)> CreateSampleAsync(string fileName, string text = "MZ-test-payload")
    {
        string dir = Path.Combine(_rootTempDir, "Samples");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, fileName);
        byte[] content = System.Text.Encoding.UTF8.GetBytes(text);
        await File.WriteAllBytesAsync(path, content);
        return (path, content);
    }

    [Fact]
    public async Task Quarantine_and_restore_moves_file_and_preserves_hash()
    {
        var (sourceFile, content) = await CreateSampleAsync("sample.exe");
        string expectedHash = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

        var item = await _service.QuarantineFileAsync(sourceFile, "sample.exe", "Test nedeni");

        Assert.False(File.Exists(sourceFile));               // silinmedi, taşındı
        Assert.True(File.Exists(item.QuarantinePath));
        Assert.EndsWith(".qtn", item.QuarantinePath);
        Assert.Equal(expectedHash, item.FileHash);
        Assert.Single(await _dbContext.QuarantineItems.ToListAsync());

        var result = await _service.RestoreFileAsync(item.Id);

        Assert.Equal(RestoreResult.Restored, result);
        Assert.True(File.Exists(sourceFile));                // özgün yoluna döndü
        Assert.False(File.Exists(item.QuarantinePath));
        Assert.Equal(content, await File.ReadAllBytesAsync(sourceFile));
        Assert.Empty(await _dbContext.QuarantineItems.ToListAsync());
    }

    [Fact]
    public async Task Restore_recreates_the_original_folder_if_it_was_deleted()
    {
        var (sourceFile, _) = await CreateSampleAsync("sample.exe");
        var item = await _service.QuarantineFileAsync(sourceFile);
        Directory.Delete(Path.GetDirectoryName(sourceFile)!, recursive: true);

        var result = await _service.RestoreFileAsync(item.Id);

        Assert.Equal(RestoreResult.Restored, result);
        Assert.True(File.Exists(sourceFile));
    }

    [Fact]
    public async Task Impostor_svchost_outside_windows_folder_can_be_quarantined()
    {
        // GOZ-30'daki "ad taklidi": adı svchost.exe ama Windows klasöründe değil. Karantinaya alınabilmeli.
        var (fakeFile, _) = await CreateSampleAsync("svchost.exe");

        var item = await _service.QuarantineFileAsync(fakeFile, "svchost.exe", "Ad taklidi");

        Assert.True(File.Exists(item.QuarantinePath));
        Assert.False(File.Exists(fakeFile));
    }

    [Fact]
    public async Task File_inside_windows_folder_is_protected()
    {
        string realSvchost = Path.Combine(Environment.SystemDirectory, "svchost.exe");

        Assert.True(QuarantineService.IsProtectedSystemFile(realSvchost));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.QuarantineFileAsync(realSvchost));
        Assert.True(File.Exists(realSvchost));
    }

    [Fact]
    public async Task Restore_does_not_overwrite_a_new_file_without_permission()
    {
        var (sourceFile, content) = await CreateSampleAsync("sample.exe");
        var item = await _service.QuarantineFileAsync(sourceFile);
        await File.WriteAllTextAsync(sourceFile, "yeni dosya");

        var first = await _service.RestoreFileAsync(item.Id);
        Assert.Equal(RestoreResult.TargetExists, first);
        Assert.Equal("yeni dosya", await File.ReadAllTextAsync(sourceFile));

        var second = await _service.RestoreFileAsync(item.Id, overwrite: true);
        Assert.Equal(RestoreResult.Restored, second);
        Assert.Equal(content, await File.ReadAllBytesAsync(sourceFile));
    }

    [Fact]
    public async Task Tampered_quarantine_file_is_not_restored()
    {
        var (sourceFile, _) = await CreateSampleAsync("sample.exe");
        var item = await _service.QuarantineFileAsync(sourceFile);
        await File.WriteAllTextAsync(item.QuarantinePath, "degistirildi");

        var result = await _service.RestoreFileAsync(item.Id);

        Assert.Equal(RestoreResult.HashMismatch, result);
        Assert.False(File.Exists(sourceFile));
    }

    [Fact]
    public async Task If_database_save_fails_the_file_is_moved_back()
    {
        var (sourceFile, content) = await CreateSampleAsync("sample.exe");
        await _dbContext.Database.ExecuteSqlRawAsync("DROP TABLE QuarantineItems");   // kayıt hatasını taklit et

        await Assert.ThrowsAnyAsync<Exception>(() => _service.QuarantineFileAsync(sourceFile));

        Assert.True(File.Exists(sourceFile));                // dosya kayıtsız kalmadı, yerine döndü
        Assert.Equal(content, await File.ReadAllBytesAsync(sourceFile));
        Assert.Empty(Directory.GetFiles(_quarantineDir));
    }

    [Fact]
    public async Task Running_file_is_not_moved_without_permission_and_is_stopped_with_permission()
    {
        // Zararsız bir Windows aracının (ping) kopyasını geçici klasörden çalıştırıyoruz.
        string exe = Path.Combine(_rootTempDir, "gozcu_test_ping.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), exe);

        using var process = Process.Start(new ProcessStartInfo(exe, "-n 60 127.0.0.1")
        {
            CreateNoWindow = true,
            UseShellExecute = false
        })!;

        try
        {
            await Task.Delay(500);
            Assert.Contains(_service.FindRunningProcessesForFile(exe), p => p.Id == process.Id);

            // İzin yokken: çökmez, taşımaz, anlaşılır bir hata verir.
            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.QuarantineFileAsync(exe));
            Assert.True(File.Exists(exe));

            // İzin verilince: süreç kapatılır ve dosya karantinaya alınır.
            var item = await _service.QuarantineFileAsync(exe, stopRunningProcesses: true);

            Assert.True(process.HasExited);
            Assert.True(File.Exists(item.QuarantinePath));
        }
        finally
        {
            if (!process.HasExited)
                process.Kill();
        }
    }
}
