using System.Text.Json;
using Gozcu.Detection;
using Microsoft.EntityFrameworkCore;

namespace Gozcu.Data;

/// <summary>Geçmiş listesindeki bir satır (rapor JSON'u olmadan, liste hızlı açılsın).</summary>
public sealed record ScanHistoryEntry(int Id, DateTime StartedAtUtc, ScanType ScanType, bool HasFindings);

/// <summary>Taramaları ScanHistory tablosuna yazar ve okur (GOZ-20 kayıt, GOZ-18 Geçmiş ekranı).</summary>
public sealed class ScanHistoryStore
{
    private readonly GozcuDbContext _dbContext;

    public ScanHistoryStore(GozcuDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> SaveAsync(ScanReport report, CancellationToken cancellationToken = default)
    {
        var row = new ScanHistory
        {
            StartedAtUtc = report.StartedAt.UtcDateTime,
            FinishedAtUtc = (report.StartedAt + report.Duration).UtcDateTime,
            // Detection ve Data'da ayrı ScanType enum'ları var, burada birini diğerine çeviriyoruz.
            ScanType = report.ScanType == Gozcu.Detection.ScanType.Full
                ? Gozcu.Data.ScanType.Full
                : Gozcu.Data.ScanType.Quick,
            HasFindings = report.Findings.Count > 0,
            ReportJson = ScanReportSerializer.ToJson(report)
        };

        _dbContext.ScanHistories.Add(row);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return row.Id;
    }

    /// <summary>Tüm taramalar, en yenisi üstte.</summary>
    public async Task<IReadOnlyList<ScanHistoryEntry>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.ScanHistories
            .AsNoTracking()
            .OrderByDescending(h => h.StartedAtUtc)
            .Select(h => new ScanHistoryEntry(h.Id, h.StartedAtUtc, h.ScanType, h.HasFindings))
            .ToListAsync(cancellationToken);

    /// <summary>Bir taramanın raporu. Kayıt yoksa ya da JSON bozuksa null (uygulama çökmesin).</summary>
    public async Task<ScanReport?> GetReportAsync(int id, CancellationToken cancellationToken = default)
    {
        string? json = await _dbContext.ScanHistories
            .AsNoTracking()
            .Where(h => h.Id == id)
            .Select(h => h.ReportJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return ScanReportSerializer.FromJson(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Tüm geçmişi siler, silinen kayıt sayısını döner. (Onay arayüzde alınır.)</summary>
    public Task<int> DeleteAllAsync(CancellationToken cancellationToken = default) =>
        _dbContext.ScanHistories.ExecuteDeleteAsync(cancellationToken);
}