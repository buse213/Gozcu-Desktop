using System.Security.Cryptography;
using Gozcu.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Gozcu.Tests;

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
    await _dbContext.Database.EnsureCreatedAsync();
}

public async Task DisposeAsync()
{
    await _dbContext.DisposeAsync();
    await _connection.DisposeAsync();

    if (Directory.Exists(_rootTempDir))
    {
        Directory.Delete(_rootTempDir, recursive: true);
    }
}

[Fact]
public async Task Quarantine_and_restore_moves_file_and_preserves_hash()
{
    string sourceDir = Path.Combine(_rootTempDir, "Samples");
    Directory.CreateDirectory(sourceDir);
    string sourceFile = Path.Combine(sourceDir, "sample.exe");
    byte[] content = "MZ-test-payload"u8.ToArray();
    await File.WriteAllBytesAsync(sourceFile, content);

    string expectedHash = Convert.ToHexString(SHA256.HashData(content));

    var item = await _service.QuarantineFileAsync(sourceFile, "sample.exe", "Test nedeni");

    Assert.False(File.Exists(sourceFile));
    Assert.True(File.Exists(item.QuarantinePath));
    Assert.Equal(expectedHash, item.FileHash);
    Assert.Single(await _dbContext.QuarantineItems.ToListAsync());

    bool restored = await _service.RestoreFileAsync(item.Id);

    Assert.True(restored);
    Assert.True(File.Exists(sourceFile));
    Assert.False(File.Exists(item.QuarantinePath));
    Assert.Equal(content, await File.ReadAllBytesAsync(sourceFile));
    Assert.Empty(await _dbContext.QuarantineItems.ToListAsync());
}

[Fact]
public async Task Protected_system_process_cannot_be_quarantined()
{
    string fakeFile = Path.Combine(_rootTempDir, "svchost.exe");
    await File.WriteAllTextAsync(fakeFile, "dummy");

    await Assert.ThrowsAsync<InvalidOperationException>(() =>
        _service.QuarantineFileAsync(fakeFile, "svchost.exe", "Sistem süreci"));
}
}
