using System.Security.Cryptography;
using System.Text.Json;

namespace Gozcu.Detection.Definitions;

/// <summary>Doğrulamanın sonucu: geçerliyse File dolu, değilse Error neden reddedildiğini söyler.</summary>
public sealed record DefinitionVerificationResult(bool IsValid, DefinitionFile? File, string? Error)
{
    public static DefinitionVerificationResult Fail(string error) => new(false, null, error);
}

/// <summary>
/// Tanım dosyasının imzasını ve içeriğini doğrular (GOZ-21, US-018).
/// İmza: ECDSA P-256 + SHA-256, definitions.json baytları üzerinde.
/// </summary>
public sealed class DefinitionVerifier
{
    // definitions-public.pem dosyasının içeriği. ÖZEL anahtar buraya ASLA yazılmaz.
    private const string EmbeddedPublicKeyPem = """
        -----BEGIN PUBLIC KEY-----
        MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEnpp4aKm+2AJ5hjkhZu7OLKf3kMXc
        3jb9VC0CE407ZCdC1VwJNi7Hjbs3LByyAW0F3r3SqH84UBNnqIgdr35cyQ==
        -----END PUBLIC KEY-----
        """;

    private readonly string _publicKeyPem;

    /// <param name="publicKeyPem">Testler için; null ise koda gömülü anahtar kullanılır.</param>
    public DefinitionVerifier(string? publicKeyPem = null)
    {
        _publicKeyPem = publicKeyPem ?? EmbeddedPublicKeyPem;
    }

    public DefinitionVerificationResult Verify(byte[] jsonBytes, string signatureBase64)
    {
        // 1) İmza
        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(signatureBase64.Trim());
        }
        catch (FormatException)
        {
            return DefinitionVerificationResult.Fail("İmza dosyası okunamadı (Base64 değil).");
        }

        try
        {
            using var key = ECDsa.Create();
            key.ImportFromPem(_publicKeyPem);
            if (!key.VerifyData(jsonBytes, signature, HashAlgorithmName.SHA256))
                return DefinitionVerificationResult.Fail("İmza geçersiz: dosya değiştirilmiş veya başka bir anahtarla imzalanmış.");
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            return DefinitionVerificationResult.Fail("İmza doğrulanamadı: " + ex.Message);
        }

        // 2) Şema ve içerik (imza geçerli olsa bile)
        DefinitionFile? file;
        try
        {
            file = JsonSerializer.Deserialize<DefinitionFile>(jsonBytes, DefinitionFile.JsonOptions);
        }
        catch (JsonException ex)
        {
            return DefinitionVerificationResult.Fail("Tanım dosyası okunamadı: " + ex.Message);
        }

        if (file is null)
            return DefinitionVerificationResult.Fail("Tanım dosyası boş.");

        if (file.SchemaVersion != DefinitionFile.SupportedSchemaVersion)
            return DefinitionVerificationResult.Fail($"Desteklenmeyen şema sürümü: {file.SchemaVersion}.");

        if (string.IsNullOrWhiteSpace(file.Version))
            return DefinitionVerificationResult.Fail("Tanım sürümü boş.");

        var badEntry = file.Definitions.FirstOrDefault(d => !IsValidSha256(d.Sha256));
        if (badEntry is not null)
            return DefinitionVerificationResult.Fail($"Geçersiz SHA-256: {badEntry.Id}.");

        return new DefinitionVerificationResult(true, file, null);
    }

    private static bool IsValidSha256(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);
}