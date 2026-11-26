using Gozcu.Data.Entities;
using Gozcu.Detection.Definitions;

namespace Gozcu.Data;

public sealed class DefinitionStore : IDefinitionStore
{
    private const int CurrentId = 1;
    private readonly GozcuDbContext _dbContext;

    public DefinitionStore(GozcuDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<StoredDefinitions?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.DefinitionSets.FindAsync(new object[] { CurrentId }, cancellationToken);
        return row is null
            ? null
            : new StoredDefinitions(row.Version, row.JsonContent, row.Signature, row.ImportedAtUtc);
    }

    public async Task SaveAsync(StoredDefinitions definitions, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.DefinitionSets.FindAsync(new object[] { CurrentId }, cancellationToken);
        if (row is null)
        {
            row = new DefinitionSet { Id = CurrentId };
            _dbContext.DefinitionSets.Add(row);
        }

        row.Version = definitions.Version;
        row.JsonContent = definitions.Json;
        row.Signature = definitions.Signature;
        row.ImportedAtUtc = definitions.ImportedAtUtc;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}