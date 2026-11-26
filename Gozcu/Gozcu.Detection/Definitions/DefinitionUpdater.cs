namespace Gozcu.Detection.Definitions;

public enum DefinitionUpdateStatus
{
    Updated,            // yeni tanımlar indirildi ve kaydedildi
    UpToDate,           // zaten en güncel
    SourceUnavailable,  // indirilemedi (internet yok vb.), mevcutlarla devam
    Rejected            // indirilen dosya reddedildi (imza bozuk, eski sürüm...), mevcutlarla devam
}

/// <summary>Güncellemenin sonucu. Definitions null ise elde hiç geçerli tanım yok.</summary>
public sealed record DefinitionUpdateResult(
    DefinitionUpdateStatus Status,
    DefinitionFile? Definitions,
    string Message)
{
    public const string NoDefinitionsVersion = "tanım yok";

    /// <summary>Rapora yazılacak sürüm.</summary>
    public string Version => Definitions?.Version ?? NoDefinitionsVersion;
}

/// <summary>Tanım güncelleme akışı (GOZ-21, US-018). Hiçbir durumda exception fırlatmaz.</summary>
public sealed class DefinitionUpdater
{
    private readonly IDefinitionSource _source;
    private readonly IDefinitionStore _store;
    private readonly DefinitionVerifier _verifier;

    public DefinitionUpdater(IDefinitionSource source, IDefinitionStore store, DefinitionVerifier verifier)
    {
        _source = source;
        _store = store;
        _verifier = verifier;
    }

    /// <summary>Kaydedilmiş tanımları okuyup yeniden doğrular (indirme yapmaz).</summary>
    public async Task<DefinitionFile?> LoadCurrentAsync(CancellationToken cancellationToken = default)
    {
        StoredDefinitions? stored = await _store.GetCurrentAsync(cancellationToken);
        if (stored is null)
            return null;

        // Veritabanı elle değiştirildiyse burada yakalanır.
        var check = _verifier.Verify(stored.Json, stored.Signature);
        return check.IsValid ? check.File : null;
    }

    public async Task<DefinitionUpdateResult> UpdateAsync(CancellationToken cancellationToken = default)
    {
        DefinitionFile? current = null;
        try
        {
            current = await LoadCurrentAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Veritabanı okunamadı: indirmeyi yine de deneriz.
        }

        DownloadedDefinitions downloaded;
        try
        {
            downloaded = await _source.FetchAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return new DefinitionUpdateResult(DefinitionUpdateStatus.SourceUnavailable, current,
                "Tanım güncellemesi indirilemedi, mevcut tanımlarla devam ediliyor. (" + ex.Message + ")");
        }

        var check = _verifier.Verify(downloaded.Json, downloaded.Signature);
        if (!check.IsValid)
            return new DefinitionUpdateResult(DefinitionUpdateStatus.Rejected, current,
                "İndirilen tanım dosyası reddedildi: " + check.Error);

        DefinitionFile incoming = check.File!;

        if (current is not null && incoming.CreatedAtUtc < current.CreatedAtUtc)
            return new DefinitionUpdateResult(DefinitionUpdateStatus.Rejected, current,
                "İndirilen tanımlar mevcut olanlardan eski, reddedildi.");

        if (current is not null && incoming.Version == current.Version)
            return new DefinitionUpdateResult(DefinitionUpdateStatus.UpToDate, current, "Tanımlar güncel.");

        try
        {
            await _store.SaveAsync(
                new StoredDefinitions(incoming.Version, downloaded.Json, downloaded.Signature, DateTime.UtcNow),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Kaydedilemese de bu oturumda yeni tanımları kullanabiliriz.
            return new DefinitionUpdateResult(DefinitionUpdateStatus.Updated, incoming,
                "Yeni tanımlar indirildi ama kaydedilemedi: " + ex.Message);
        }

        return new DefinitionUpdateResult(DefinitionUpdateStatus.Updated, incoming,
            $"Tanımlar güncellendi: {incoming.Version}");
    }
}