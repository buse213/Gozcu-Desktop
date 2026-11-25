using Gozcu.Detection.Models;

namespace Gozcu.Detection;

public interface ITrustStore
{
Task<bool> IsTrustedAsync(string? filePath, string? fileHash, string? publisher, CancellationToken cancellationToken = default);
Task MarkAsTrustedAsync(TrustedEntry entry, CancellationToken cancellationToken = default);
Task RemoveTrustedAsync(string filePath, string? fileHash = null, CancellationToken cancellationToken = default);
Task<IReadOnlyList<TrustedEntry>> GetAllAsync(CancellationToken cancellationToken = default);
}
