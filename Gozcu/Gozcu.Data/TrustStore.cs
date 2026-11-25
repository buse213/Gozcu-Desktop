using Gozcu.Data.Entities;
using Gozcu.Detection;
using Gozcu.Detection.Models;
using Microsoft.EntityFrameworkCore;

namespace Gozcu.Data;

public sealed class TrustStore : ITrustStore
{
private readonly GozcuDbContext _dbContext;

public TrustStore(GozcuDbContext dbContext)
{
    _dbContext = dbContext;
}

public async Task<bool> IsTrustedAsync(
    string? filePath,
    string? fileHash,
    string? publisher,
    CancellationToken cancellationToken = default)
{
    string? normalizedPath = string.IsNullOrWhiteSpace(filePath) ? null : filePath.Trim();
    string? normalizedHash = string.IsNullOrWhiteSpace(fileHash) ? null : fileHash.Trim();
    string? normalizedPublisher = string.IsNullOrWhiteSpace(publisher) ? null : publisher.Trim();

    if (normalizedPath is null && normalizedHash is null && normalizedPublisher is null)
        return false;

    return await _dbContext.TrustedItems
        .AsNoTracking()
        .AnyAsync(item =>
            (normalizedHash != null && item.FileHash != "" && item.FileHash.ToLower() == normalizedHash.ToLower()) ||
            (normalizedPath != null && item.FilePath != "" && item.FilePath.ToLower() == normalizedPath.ToLower()) ||
            (normalizedPublisher != null && item.Publisher != "" && item.Publisher.ToLower() == normalizedPublisher.ToLower()),
            cancellationToken);
}

public async Task MarkAsTrustedAsync(TrustedEntry entry, CancellationToken cancellationToken = default)
{
    string path = entry.FilePath?.Trim() ?? string.Empty;
    string hash = entry.FileHash?.Trim() ?? string.Empty;
    string publisher = entry.Publisher?.Trim() ?? string.Empty;

    var existing = await _dbContext.TrustedItems
        .FirstOrDefaultAsync(item =>
            (!string.IsNullOrEmpty(hash) && item.FileHash.ToLower() == hash.ToLower()) ||
            (!string.IsNullOrEmpty(path) && item.FilePath.ToLower() == path.ToLower()),
            cancellationToken);

    if (existing is null)
    {
        _dbContext.TrustedItems.Add(new TrustedItem
        {
            FilePath = path,
            FileHash = hash,
            Publisher = publisher,
            TrustedAtUtc = entry.TrustedAtUtc == default ? DateTime.UtcNow : entry.TrustedAtUtc
        });
    }
    else
    {
        if (!string.IsNullOrEmpty(path)) existing.FilePath = path;
        if (!string.IsNullOrEmpty(hash)) existing.FileHash = hash;
        if (!string.IsNullOrEmpty(publisher)) existing.Publisher = publisher;
        existing.TrustedAtUtc = entry.TrustedAtUtc == default ? DateTime.UtcNow : entry.TrustedAtUtc;
    }

    await _dbContext.SaveChangesAsync(cancellationToken);
}

public async Task RemoveTrustedAsync(
    string filePath,
    string? fileHash = null,
    CancellationToken cancellationToken = default)
{
    string path = filePath?.Trim() ?? string.Empty;
    string hash = fileHash?.Trim() ?? string.Empty;

    var matches = await _dbContext.TrustedItems
        .Where(item =>
            (!string.IsNullOrEmpty(hash) && item.FileHash.ToLower() == hash.ToLower()) ||
            (!string.IsNullOrEmpty(path) && item.FilePath.ToLower() == path.ToLower()))
        .ToListAsync(cancellationToken);

    if (matches.Count > 0)
    {
        _dbContext.TrustedItems.RemoveRange(matches);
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
        .Select(item => new TrustedEntry(
            item.FilePath,
            item.FileHash,
            item.Publisher,
            item.TrustedAtUtc))
        .ToList();
}
}
