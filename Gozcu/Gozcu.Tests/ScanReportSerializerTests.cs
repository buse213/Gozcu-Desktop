using System.Text.Json;
using Gozcu.Detection;
using Xunit;

namespace Gozcu.Tests;

public class ScanReportSerializerTests
{
    private static ScanReport CreateReport() => new()
    {
        ScanType = ScanType.Quick,
        StartedAt = new DateTimeOffset(2026, 11, 19, 13, 0, 0, TimeSpan.FromHours(3)),
        Duration = TimeSpan.FromSeconds(12.5),
        Result = OverallResult.ThreatFound,
        IsLimitedScan = true,
        WasCancelled = false,
        DefinitionVersion = "2026.11.1",
        ReviewedCount = 40,
        CleanCount = 39,
        Findings = new List<Finding>
        {
            new Finding
            {
                Name = "rec.exe",
                Path = @"C:\Users\ali\AppData\Local\rec\rec.exe",
                Category = FindingCategory.Camera,
                Level = RiskLevel.High,
                Score = 6,
                Reason = "Kamerayı şu anda kullanıyor. şüğiöç",
                RecommendedAction = "Karantinaya alın."
            }
        }
    };

    [Fact]
    public void Report_survives_a_json_round_trip()
    {
        var original = CreateReport();

        var json = ScanReportSerializer.ToJson(original);
        var copy = ScanReportSerializer.FromJson(json);

        Assert.Equal(original.ScanType, copy.ScanType);
        Assert.Equal(original.StartedAt, copy.StartedAt);
        Assert.Equal(original.Duration, copy.Duration);
        Assert.Equal(original.Result, copy.Result);
        Assert.Equal(original.IsLimitedScan, copy.IsLimitedScan);
        Assert.Equal(original.DefinitionVersion, copy.DefinitionVersion);
        Assert.Equal(original.ReviewedCount, copy.ReviewedCount);
        Assert.Equal(original.CleanCount, copy.CleanCount);

        var finding = Assert.Single(copy.Findings);
        var expected = original.Findings[0];
        Assert.Equal(expected.Name, finding.Name);
        Assert.Equal(expected.Path, finding.Path);
        Assert.Equal(expected.Category, finding.Category);
        Assert.Equal(expected.Level, finding.Level);
        Assert.Equal(expected.Score, finding.Score);
        Assert.Equal(expected.Reason, finding.Reason);
        Assert.Equal(expected.RecommendedAction, finding.RecommendedAction);
    }

    [Fact]
    public void Enums_are_written_as_readable_text()
    {
        var json = ScanReportSerializer.ToJson(CreateReport());

        Assert.Contains("\"ThreatFound\"", json);
        Assert.Contains("\"Camera\"", json);
    }

    [Fact]
    public void Turkish_characters_are_not_escaped()
    {
        var json = ScanReportSerializer.ToJson(CreateReport());

        Assert.Contains("şüğiöç", json);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("bu json değil")]
    public void Invalid_json_throws(string json) =>
        Assert.ThrowsAny<JsonException>(() => ScanReportSerializer.FromJson(json));
}