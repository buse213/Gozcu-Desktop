namespace Gozcu.Detection.Definitions;

/// <summary>İndirilen ham dosya: JSON baytları ve imza (Base64).</summary>
public sealed record DownloadedDefinitions(byte[] Json, string Signature);

/// <summary>Tanım dosyasının nereden geldiği. Hata durumunda exception fırlatabilir, güncelleyici yakalar.</summary>
public interface IDefinitionSource
{
    Task<DownloadedDefinitions> FetchAsync(CancellationToken cancellationToken);
}

/// <summary>Geliştirme sırasında: yerel dosyadan okur (definitions.json + definitions.json.sig).</summary>
public sealed class LocalFileDefinitionSource : IDefinitionSource
{
    private readonly string _jsonPath;

    public LocalFileDefinitionSource(string jsonPath) => _jsonPath = jsonPath;

    public async Task<DownloadedDefinitions> FetchAsync(CancellationToken cancellationToken)
    {
        byte[] json = await File.ReadAllBytesAsync(_jsonPath, cancellationToken);
        string signature = await File.ReadAllTextAsync(_jsonPath + ".sig", cancellationToken);
        return new DownloadedDefinitions(json, signature);
    }
}

/// <summary>Sunucudan indirir. Yalnızca HTTPS kabul edilir.</summary>
public sealed class HttpDefinitionSource : IDefinitionSource
{
    private readonly HttpClient _http;
    private readonly Uri _jsonUri;

    public HttpDefinitionSource(HttpClient http, Uri jsonUri)
    {
        if (jsonUri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Tanım adresi HTTPS olmalı.", nameof(jsonUri));
        _http = http;
        _jsonUri = jsonUri;
    }

    public async Task<DownloadedDefinitions> FetchAsync(CancellationToken cancellationToken)
    {
        byte[] json = await _http.GetByteArrayAsync(_jsonUri, cancellationToken);
        string signature = await _http.GetStringAsync(new Uri(_jsonUri + ".sig"), cancellationToken);
        return new DownloadedDefinitions(json, signature);
    }
}