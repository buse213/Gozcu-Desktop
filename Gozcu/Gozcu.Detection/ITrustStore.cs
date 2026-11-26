using Gozcu.Detection.Models;

namespace Gozcu.Detection;

/// <summary>
/// Kullanıcının "Güvenilir İşaretle" dediği öğeler. Detection'da tanımlı, Gozcu.Data uygular, App bağlar.
/// Eşleşme yalnızca dosya özeti (SHA-256) ile yapılır: yol veya yayıncı tek başına yeterli değildir.
/// </summary>
public interface ITrustStore
{
    Task<bool> IsTrustedAsync(string? fileHash, CancellationToken cancellationToken = default);
    Task MarkAsTrustedAsync(TrustedEntry entry, CancellationToken cancellationToken = default);
    Task RemoveTrustedAsync(string fileHash, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TrustedEntry>> GetAllAsync(CancellationToken cancellationToken = default);
}
