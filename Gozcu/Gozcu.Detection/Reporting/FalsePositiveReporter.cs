using System.Net.Http.Json;
using Gozcu.Detection.Models;

namespace Gozcu.Detection.Reporting;

/// <summary>GOZ-24 (US-020): yanlış alarm bildirimi ayarları.</summary>
public static class FalsePositiveReporting
{
    /// <summary>
    /// Bildirimlerin gönderileceği adres. Gerçek sunucu henüz yok; hazır olunca yalnızca bu satır değişir.
    /// Boşken hiçbir ağ isteği yapılmaz, kullanıcıya "adres tanımlı değil" denir.
    /// </summary>
    public const string EndpointUrl = "";
}

/// <summary>
/// Gönderilen verinin TAMAMI. Yalnızca yazılım bilgisi: dosya yolu, kullanıcı adı, bilgisayar adı vb. YOKTUR.
/// Alan eklemek gizlilik kararıdır; FalsePositiveReporterTests buradaki alan listesini sabitler.
/// </summary>
public sealed record FalsePositiveReportPayload(string Name, string Publisher, string FileHash);

public interface IFalsePositiveSender
{
    /// <summary>Gönderim adresi tanımlı mı? Değilse SendAsync hiç çağrılmaz.</summary>
    bool IsConfigured { get; }

    /// <summary>Bildirimi gönderir; başarılıysa true. Ağ hatasında istisna fırlatmaz, false döner.</summary>
    Task<bool> SendAsync(FalsePositiveReportPayload payload, CancellationToken cancellationToken = default);
}

public enum FalsePositiveSendResult
{
    NotConsented,   // kullanıcı paylaşmayı onaylamadı: hiçbir şey gönderilmedi
    NoEndpoint,     // onay var ama adres tanımlı değil: hiçbir şey gönderilmedi
    Sent,
    Failed
}

public sealed record FalsePositiveActionResult(FalsePositiveSendResult SendResult, string Message);

/// <summary>
/// Yanlış alarm işlemi: öğe HER durumda yerel güvenilir listeye eklenir (özetle eşleşir, GOZ-16).
/// Yalnızca kullanıcı onay verirse ve adres tanımlıysa yazılım bilgisi gönderilir.
/// </summary>
public sealed class FalsePositiveReporterService
{
    private readonly ITrustStore _trustStore;
    private readonly IFalsePositiveSender? _sender;

    public FalsePositiveReporterService(ITrustStore trustStore, IFalsePositiveSender? sender = null)
    {
        _trustStore = trustStore ?? throw new ArgumentNullException(nameof(trustStore));
        _sender = sender;
    }

    public async Task<FalsePositiveActionResult> ReportAsync(
        string name, string? publisher, string fileHash, string filePath, bool userConsented,
        CancellationToken cancellationToken = default)
    {
        // Güvenilir liste özetle eşleşir; özetsiz kayıt işe yaramaz, bulgu bir sonraki taramada yine çıkardı.
        if (string.IsNullOrWhiteSpace(fileHash))
            throw new ArgumentException("Dosya özeti gerekli.", nameof(fileHash));

        string cleanPublisher = publisher?.Trim() ?? "";

        // Dosya yolu yalnızca YEREL listeye yazılır, gönderilmez.
        await _trustStore.MarkAsTrustedAsync(
            new TrustedEntry(filePath?.Trim() ?? "", fileHash.Trim(), cleanPublisher, DateTime.UtcNow),
            cancellationToken);

        if (!userConsented)
            return new(FalsePositiveSendResult.NotConsented,
                "Güvenilir listeye eklendi. Paylaşım onaylanmadığı için hiçbir veri gönderilmedi.");

        if (_sender is null || !_sender.IsConfigured)
            return new(FalsePositiveSendResult.NoEndpoint,
                "Güvenilir listeye eklendi. Bildirim adresi henüz tanımlı olmadığı için veri gönderilmedi.");

        var payload = new FalsePositiveReportPayload(
            string.IsNullOrWhiteSpace(name) ? "Bilinmeyen" : name.Trim(),
            cleanPublisher,
            fileHash.Trim());

        bool sent = await _sender.SendAsync(payload, cancellationToken);
        return sent
            ? new(FalsePositiveSendResult.Sent,
                "Güvenilir listeye eklendi ve yalnızca yazılım bilgisi (ad, yayıncı, dosya özeti) gönderildi.")
            : new(FalsePositiveSendResult.Failed,
                "Güvenilir listeye eklendi, ancak bildirim gönderilemedi (bağlantı sorunu olabilir).");
    }
}

/// <summary>Bildirimi JSON olarak HTTPS/HTTP adresine POST eder. Adres geçersiz ya da boşsa hiçbir istek yapmaz.</summary>
public sealed class HttpFalsePositiveSender : IFalsePositiveSender
{
    private readonly HttpClient _httpClient;
    private readonly Uri? _endpoint;

    public HttpFalsePositiveSender(HttpClient httpClient, string? endpointUrl)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));

        if (!string.IsNullOrWhiteSpace(endpointUrl)
            && Uri.TryCreate(endpointUrl.Trim(), UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            _endpoint = uri;
        }
    }

    public bool IsConfigured => _endpoint is not null;

    public async Task<bool> SendAsync(FalsePositiveReportPayload payload, CancellationToken cancellationToken = default)
    {
        if (_endpoint is null)
            return false;

        try
        {
            using HttpResponseMessage response = await _httpClient.PostAsJsonAsync(_endpoint, payload, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;   // bağlantı yok / zaman aşımı: yerel işlem zaten yapıldı
        }
    }
}
