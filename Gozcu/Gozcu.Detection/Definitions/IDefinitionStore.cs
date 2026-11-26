namespace Gozcu.Detection.Definitions;

/// <summary>Kaydedilmiş tanım dosyası: baytlar olduğu gibi, imzasıyla birlikte (yeniden doğrulanabilsin diye).</summary>
public sealed record StoredDefinitions(string Version, byte[] Json, string Signature, DateTime ImportedAtUtc);

/// <summary>Detection'da tanımlı, Gozcu.Data uygular.</summary>
public interface IDefinitionStore
{
    Task<StoredDefinitions?> GetCurrentAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(StoredDefinitions definitions, CancellationToken cancellationToken = default);
}