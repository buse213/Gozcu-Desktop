using System.Net;
using System.Text.Json;
using Gozcu.Detection;
using Gozcu.Detection.Models;
using Gozcu.Detection.Reporting;
using Xunit;

namespace Gozcu.Tests;

/// <summary>
/// GOZ-24 (US-020): "Onay verilmeden hiçbir veri gönderilmiyor" ve "gönderilen veri yalnızca yazılım bilgisi"
/// maddelerinin testleri. Ağ katmanı sahte bir HttpMessageHandler ile dinlenir: çıkan her istek kaydedilir.
/// </summary>
public class FalsePositiveReporterTests
{
    private const string Hash = "abc123";
    private const string Path = @"C:\Users\ali\AppData\Local\Tool\tool.exe";

    private sealed class FakeTrustStore : ITrustStore
    {
        public List<TrustedEntry> Entries { get; } = new();
        public Task<bool> IsTrustedAsync(string? fileHash, CancellationToken ct = default) =>
            Task.FromResult(Entries.Any(e => e.FileHash == fileHash));
        public Task MarkAsTrustedAsync(TrustedEntry entry, CancellationToken ct = default) { Entries.Add(entry); return Task.CompletedTask; }
        public Task RemoveTrustedAsync(string fileHash, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<TrustedEntry>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TrustedEntry>>(Entries);
    }

    /// <summary>Ağa çıkan her isteği kaydeder; gerçek bağlantı yapılmaz.</summary>
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string> Bodies { get; } = new();
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct));
            return new HttpResponseMessage(Status);
        }
    }

    private static (FalsePositiveReporterService service, FakeTrustStore store, RecordingHandler net) Create(
        string? endpoint = "https://example.test/report", HttpStatusCode status = HttpStatusCode.OK)
    {
        var store = new FakeTrustStore();
        var net = new RecordingHandler { Status = status };
        var sender = new HttpFalsePositiveSender(new HttpClient(net), endpoint);
        return (new FalsePositiveReporterService(store, sender), store, net);
    }

    [Fact]
    public async Task Without_consent_nothing_is_sent_but_item_is_trusted_locally()
    {
        var (service, store, net) = Create();

        var result = await service.ReportAsync("tool.exe", "Tool Ltd", Hash, Path, userConsented: false);

        Assert.Empty(net.Bodies);                                   // ağa hiç istek çıkmadı
        Assert.Equal(FalsePositiveSendResult.NotConsented, result.SendResult);
        Assert.Single(store.Entries);
        Assert.Equal(Hash, store.Entries[0].FileHash);
    }

    [Fact]
    public async Task With_consent_but_no_endpoint_nothing_is_sent()
    {
        var (service, store, net) = Create(endpoint: FalsePositiveReporting.EndpointUrl);

        var result = await service.ReportAsync("tool.exe", "Tool Ltd", Hash, Path, userConsented: true);

        Assert.Empty(net.Bodies);
        Assert.Equal(FalsePositiveSendResult.NoEndpoint, result.SendResult);
        Assert.Single(store.Entries);
    }

    [Fact]
    public async Task With_consent_only_name_publisher_and_hash_are_sent()
    {
        var (service, _, net) = Create();

        var result = await service.ReportAsync("tool.exe", "Tool Ltd", Hash, Path, userConsented: true);

        Assert.Equal(FalsePositiveSendResult.Sent, result.SendResult);
        string body = Assert.Single(net.Bodies);

        using JsonDocument json = JsonDocument.Parse(body);
        var fields = json.RootElement.EnumerateObject().Select(p => p.Name.ToLowerInvariant()).OrderBy(n => n).ToArray();
        Assert.Equal(new[] { "filehash", "name", "publisher" }, fields);   // başka alan yok
        Assert.DoesNotContain("AppData", body);                              // dosya yolu gönderilmedi
    }

    [Fact]
    public void Payload_has_exactly_three_fields()
    {
        // Gönderilen modele alan eklenirse bu test kırılır: gizlilik kararı bilinçli verilsin.
        var names = typeof(FalsePositiveReportPayload).GetProperties().Select(p => p.Name).OrderBy(n => n);
        Assert.Equal(new[] { "FileHash", "Name", "Publisher" }, names);
    }

    [Fact]
    public async Task Server_error_is_reported_as_failed_and_item_stays_trusted()
    {
        var (service, store, _) = Create(status: HttpStatusCode.InternalServerError);

        var result = await service.ReportAsync("tool.exe", "", Hash, Path, userConsented: true);

        Assert.Equal(FalsePositiveSendResult.Failed, result.SendResult);
        Assert.Single(store.Entries);
    }

    [Fact]
    public async Task Empty_hash_is_rejected_and_nothing_is_stored()
    {
        var (service, store, net) = Create();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ReportAsync("tool.exe", "Tool Ltd", "", Path, userConsented: true));

        Assert.Empty(store.Entries);
        Assert.Empty(net.Bodies);
    }

    [Fact]
    public void Evaluator_passes_signature_publisher_to_finding()
    {
        var scan = TestData.StartupItem("Tool", Path, Gozcu.Scanner.Models.SignatureStatus.Valid, "Tool Ltd");

        var finding = new FindingEvaluator().EvaluateStartupItem(scan);

        Assert.Equal("Tool Ltd", finding.Publisher);
    }
}
