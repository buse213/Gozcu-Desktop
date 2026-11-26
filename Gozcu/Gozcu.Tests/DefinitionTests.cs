using System.Security.Cryptography;
using System.Text;
using Gozcu.Detection.Definitions;
using Xunit;

namespace Gozcu.Tests;

/// <summary>GOZ-21 (US-018): imzalı tanım güncelleme testleri. Her test kendi anahtar çiftini üretir.</summary>
public class DefinitionTests
{
    // ---------- yardımcılar ----------

    /// <summary>Test için anahtar çifti: özel anahtarla imzalarız, açık anahtarı doğrulayıcıya veririz.</summary>
    private sealed class TestKeys : IDisposable
    {
        public ECDsa Key { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        public string PublicPem => Key.ExportSubjectPublicKeyInfoPem();

        public string Sign(byte[] data) => Convert.ToBase64String(Key.SignData(data, HashAlgorithmName.SHA256));

        public void Dispose() => Key.Dispose();
    }

    private static byte[] Json(string version = "2026.11.26.1", string createdAt = "2026-11-26T09:00:00Z",
        int schemaVersion = 1, string sha256 = "0000000000000000000000000000000000000000000000000000000000000000") =>
        Encoding.UTF8.GetBytes($$"""
        {
          "schemaVersion": {{schemaVersion}},
          "version": "{{version}}",
          "createdAtUtc": "{{createdAt}}",
          "definitions": [
            { "id": "GZ-0001", "name": "Test", "sha256": "{{sha256}}",
              "category": "Keyboard", "level": "Critical", "description": "Test" }
          ]
        }
        """);

    private sealed class InMemoryStore : IDefinitionStore
    {
        public StoredDefinitions? Current { get; set; }
        public int SaveCount { get; private set; }

        public Task<StoredDefinitions?> GetCurrentAsync(CancellationToken ct = default) => Task.FromResult(Current);

        public Task SaveAsync(StoredDefinitions definitions, CancellationToken ct = default)
        {
            Current = definitions;
            SaveCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSource : IDefinitionSource
    {
        private readonly Func<DownloadedDefinitions> _fetch;
        public FakeSource(Func<DownloadedDefinitions> fetch) => _fetch = fetch;
        public Task<DownloadedDefinitions> FetchAsync(CancellationToken ct) => Task.FromResult(_fetch());
    }

    private static FakeSource Offline() =>
        new(() => throw new HttpRequestException("İnternet yok"));

    private static StoredDefinitions Stored(TestKeys keys, byte[] json, string version = "2026.11.26.1") =>
        new(version, json, keys.Sign(json), DateTime.UtcNow);

    // ---------- DefinitionVerifier ----------

    [Fact]
    public void Valid_signed_file_is_accepted()
    {
        using var keys = new TestKeys();
        byte[] json = Json();

        var result = new DefinitionVerifier(keys.PublicPem).Verify(json, keys.Sign(json));

        Assert.True(result.IsValid, result.Error);
        Assert.Equal("2026.11.26.1", result.File!.Version);
        Assert.Single(result.File.Definitions);
    }

    [Fact]
    public void Tampered_file_is_rejected()
    {
        using var keys = new TestKeys();
        byte[] json = Json();
        string signature = keys.Sign(json);

        json[^5] ^= 0x01;   // tek bir bit değiştir

        var result = new DefinitionVerifier(keys.PublicPem).Verify(json, signature);

        Assert.False(result.IsValid);
        Assert.Contains("İmza geçersiz", result.Error);
    }

    [Fact]
    public void File_signed_with_another_key_is_rejected()
    {
        using var realKeys = new TestKeys();
        using var attackerKeys = new TestKeys();
        byte[] json = Json();

        var result = new DefinitionVerifier(realKeys.PublicPem).Verify(json, attackerKeys.Sign(json));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Garbage_signature_is_rejected_without_exception()
    {
        using var keys = new TestKeys();

        var result = new DefinitionVerifier(keys.PublicPem).Verify(Json(), "bu-base64-degil!!");

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Unknown_schema_version_is_rejected_even_if_signed()
    {
        using var keys = new TestKeys();
        byte[] json = Json(schemaVersion: 2);

        var result = new DefinitionVerifier(keys.PublicPem).Verify(json, keys.Sign(json));

        Assert.False(result.IsValid);
        Assert.Contains("şema", result.Error);
    }

    [Fact]
    public void Invalid_sha256_is_rejected_even_if_signed()
    {
        using var keys = new TestKeys();
        byte[] json = Json(sha256: "kisa");

        var result = new DefinitionVerifier(keys.PublicPem).Verify(json, keys.Sign(json));

        Assert.False(result.IsValid);
    }

    // ---------- DefinitionUpdater ----------

    [Fact]
    public async Task Offline_keeps_current_definitions_without_error()
    {
        using var keys = new TestKeys();
        var store = new InMemoryStore { Current = Stored(keys, Json()) };
        var updater = new DefinitionUpdater(Offline(), store, new DefinitionVerifier(keys.PublicPem));

        var result = await updater.UpdateAsync();

        Assert.Equal(DefinitionUpdateStatus.SourceUnavailable, result.Status);
        Assert.Equal("2026.11.26.1", result.Version);
    }

    [Fact]
    public async Task Offline_with_no_definitions_reports_no_definitions()
    {
        using var keys = new TestKeys();
        var updater = new DefinitionUpdater(Offline(), new InMemoryStore(), new DefinitionVerifier(keys.PublicPem));

        var result = await updater.UpdateAsync();

        Assert.Null(result.Definitions);
        Assert.Equal(DefinitionUpdateResult.NoDefinitionsVersion, result.Version);
    }

    [Fact]
    public async Task New_valid_definitions_are_saved()
    {
        using var keys = new TestKeys();
        var store = new InMemoryStore { Current = Stored(keys, Json()) };
        byte[] newJson = Json(version: "2026.11.27.1", createdAt: "2026-11-27T09:00:00Z");
        var source = new FakeSource(() => new DownloadedDefinitions(newJson, keys.Sign(newJson)));
        var updater = new DefinitionUpdater(source, store, new DefinitionVerifier(keys.PublicPem));

        var result = await updater.UpdateAsync();

        Assert.Equal(DefinitionUpdateStatus.Updated, result.Status);
        Assert.Equal("2026.11.27.1", result.Version);
        Assert.Equal("2026.11.27.1", store.Current!.Version);
    }

    [Fact]
    public async Task Tampered_download_is_rejected_and_current_is_kept()
    {
        using var keys = new TestKeys();
        var store = new InMemoryStore { Current = Stored(keys, Json()) };
        byte[] newJson = Json(version: "2026.11.27.1", createdAt: "2026-11-27T09:00:00Z");
        string signature = keys.Sign(newJson);
        newJson[^5] ^= 0x01;
        var source = new FakeSource(() => new DownloadedDefinitions(newJson, signature));
        var updater = new DefinitionUpdater(source, store, new DefinitionVerifier(keys.PublicPem));

        var result = await updater.UpdateAsync();

        Assert.Equal(DefinitionUpdateStatus.Rejected, result.Status);
        Assert.Equal("2026.11.26.1", result.Version);   // eski tanımlarla devam
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task Older_definitions_are_rejected()
    {
        using var keys = new TestKeys();
        var store = new InMemoryStore { Current = Stored(keys, Json()) };
        byte[] oldJson = Json(version: "2026.11.01.1", createdAt: "2026-11-01T09:00:00Z");
        var source = new FakeSource(() => new DownloadedDefinitions(oldJson, keys.Sign(oldJson)));
        var updater = new DefinitionUpdater(source, store, new DefinitionVerifier(keys.PublicPem));

        var result = await updater.UpdateAsync();

        Assert.Equal(DefinitionUpdateStatus.Rejected, result.Status);
        Assert.Equal("2026.11.26.1", result.Version);
    }

    [Fact]
    public async Task Same_version_is_up_to_date_and_not_saved_again()
    {
        using var keys = new TestKeys();
        byte[] json = Json();
        var store = new InMemoryStore { Current = Stored(keys, json) };
        var source = new FakeSource(() => new DownloadedDefinitions(json, keys.Sign(json)));
        var updater = new DefinitionUpdater(source, store, new DefinitionVerifier(keys.PublicPem));

        var result = await updater.UpdateAsync();

        Assert.Equal(DefinitionUpdateStatus.UpToDate, result.Status);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task Tampered_database_copy_is_not_used()
    {
        using var keys = new TestKeys();
        byte[] json = Json();
        string signature = keys.Sign(json);
        byte[] tampered = (byte[])json.Clone();
        tampered[^5] ^= 0x01;
        var store = new InMemoryStore { Current = new StoredDefinitions("2026.11.26.1", tampered, signature, DateTime.UtcNow) };
        var updater = new DefinitionUpdater(Offline(), store, new DefinitionVerifier(keys.PublicPem));

        Assert.Null(await updater.LoadCurrentAsync());
    }
}