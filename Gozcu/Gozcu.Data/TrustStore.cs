using Gozcu.Data.Entities;
using Gozcu.Detection;
using Gozcu.Detection.Models;
using Microsoft.EntityFrameworkCore;

namespace Gozcu.Data;

/// <summary>
/// ITrustStore'un SQLite uygulaması. Özetler küçük harfle saklanır, böylece sorguda ToLower gerekmez
/// ve FileHash üzerindeki benzersiz index kullanılabilir.
/// </summary>
public sealed class TrustStore : ITrustStore
{
    private readonly GozcuDbContext _dbContext;

    public TrustStore(GozcuDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> IsTrustedAsync(string? fileHash, CancellationToken cancellationToken = default)
    {
        string? hash = FileHash.Normalize(fileHash);
        if (hash is null)
            return false;

        return await _dbContext.TrustedItems
            .AsNoTracking()
            .AnyAsync(item => item.FileHash == hash, cancellationToken);
    }

    public async Task MarkAsTrustedAsync(TrustedEntry entry, CancellationToken cancellationToken = default)
    {
        string hash = FileHash.Normalize(entry.FileHash)
            ?? throw new ArgumentException("Güvenilir işaretlemek için dosya özeti gerekli.", nameof(entry));

        DateTime trustedAt = entry.TrustedAtUtc == default ? DateTime.UtcNow : entry.TrustedAtUtc;

        var existing = await _dbContext.TrustedItems
            .FirstOrDefaultAsync(item => item.FileHash == hash, cancellationToken);

        if (existing is null)
        {
            _dbContext.TrustedItems.Add(new TrustedItem
            {
                FileHash = hash,
                FilePath = entry.FilePath?.Trim() ?? string.Empty,     // bilgi amaçlı (listede göstermek için)
                Publisher = entry.Publisher?.Trim() ?? string.Empty,   // bilgi amaçlı, eşleşmede kullanılmaz
                TrustedAtUtc = trustedAt
            });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(entry.FilePath)) existing.FilePath = entry.FilePath.Trim();
            if (!string.IsNullOrWhiteSpace(entry.Publisher)) existing.Publisher = entry.Publisher.Trim();
            existing.TrustedAtUtc = trustedAt;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveTrustedAsync(string fileHash, CancellationToken cancellationToken = default)
    {
        string? hash = FileHash.Normalize(fileHash);
        if (hash is null)
            return;

        var existing = await _dbContext.TrustedItems
            .FirstOrDefaultAsync(item => item.FileHash == hash, cancellationToken);

        if (existing is not null)
        {
            _dbContext.TrustedItems.Remove(existing);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<TrustedEntry>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var items = await _dbContext.TrustedItems
            .AsNoTracking()
            .OrderByDescending(item => item.TrustedAtUtc)
            .ToListAsync(cancellationToken);

        return items
            .Select(item => new TrustedEntry(item.FilePath, item.FileHash, item.Publisher, item.TrustedAtUtc))
            .ToList();
    }
}
