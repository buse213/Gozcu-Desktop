using Gozcu.Detection;

namespace Gozcu.Data;

/// <summary>Tamamlanan taramaları ScanHistory tablosuna yazar (GOZ-20, Geçmiş ekranı buradan okuyacak).</summary>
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
}