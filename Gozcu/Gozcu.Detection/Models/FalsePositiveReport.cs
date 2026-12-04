using Gozcu.Detection.Models;
using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Gozcu.Detection.Models
{
    public sealed record FalsePositiveReportPayload(
        string Name,
        string Publisher,
        string FileHash
    );

    public interface IFalsePositiveSender
    {
        Task<bool> SendAsync(FalsePositiveReportPayload payload, CancellationToken cancellationToken = default);
    }

    public sealed record FalsePositiveActionResult(
     bool AddedToLocalTrust,
     bool SentToRemote,
     string Message
 );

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
            string name,
            string publisher,
            string fileHash,
            string filePath,
            bool userConsented,
            CancellationToken cancellationToken = default)
        {
            var normalizedName = string.IsNullOrWhiteSpace(name) ? "Bilinmeyen" : name.Trim();
            var normalizedPublisher = string.IsNullOrWhiteSpace(publisher) ? "Bilinmeyen" : publisher.Trim();
            var normalizedHash = fileHash?.Trim() ?? string.Empty;
            var normalizedPath = filePath?.Trim() ?? string.Empty;

            var entry = new TrustedEntry(
                FilePath: normalizedPath,
                FileHash: normalizedHash,
                Publisher: normalizedPublisher,
                TrustedAtUtc: DateTime.UtcNow
            );

            await _trustStore.MarkAsTrustedAsync(entry, cancellationToken);

            if (!userConsented)
            {
                return new FalsePositiveActionResult(
                    AddedToLocalTrust: true,
                    SentToRemote: false,
                    Message: "Yerel güvenilir listeye eklendi; onay verilmediği için veri gönderilmedi."
                );
            }

            if (_sender is null)
            {
                return new FalsePositiveActionResult(
                    AddedToLocalTrust: true,
                    SentToRemote: false,
                    Message: "Yerel güvenilir listeye eklendi; gönderici bağlı değil."
                );
            }

            var payload = new FalsePositiveReportPayload(
                Name: normalizedName,
                Publisher: normalizedPublisher,
                FileHash: normalizedHash
            );

            var sent = await _sender.SendAsync(payload, cancellationToken);

            return new FalsePositiveActionResult(
                AddedToLocalTrust: true,
                SentToRemote: sent,
                Message: sent
                    ? "Yerel güvenilir listeye eklendi ve yalnızca yazılım bilgisi gönderildi."
                    : "Yerel güvenilir listeye eklendi ancak bildirim gönderilemedi."
            );
        }
    }

    public sealed class HttpFalsePositiveSender : IFalsePositiveSender
    {
        private readonly HttpClient _httpClient;
        private readonly Uri? _endpointUri;

        public HttpFalsePositiveSender(HttpClient httpClient, string? endpointUrl)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));

            if (!string.IsNullOrWhiteSpace(endpointUrl) &&
                Uri.TryCreate(endpointUrl.Trim(), UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                _endpointUri = uri;
            }
        }

        public async Task<bool> SendAsync(FalsePositiveReportPayload payload, CancellationToken cancellationToken = default)
        {
            if (_endpointUri is null)
            {
                return false;
            }

            using var response = await _httpClient.PostAsJsonAsync(_endpointUri, payload, cancellationToken);
            return response.IsSuccessStatusCode;
        }

    }
}