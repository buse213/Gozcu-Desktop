using System.Security.Cryptography;

namespace Gozcu.Detection;

/// <summary>
/// Dosya özeti tek yerde hesaplanır: "Güvenilir İşaretle" (kaydetme) ve tarama (karşılaştırma)
/// aynı biçimi (küçük harfli hex SHA-256) kullanmalı, yoksa eşleşmez.
/// </summary>
public static class FileHash
{
    /// <summary>Dosyanın SHA-256 özeti; dosya yoksa veya okunamıyorsa null.</summary>
    public static string? TryComputeSha256(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            return Normalize(Convert.ToHexString(SHA256.HashData(stream)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Kaydederken ve ararken aynı biçim: boşluksuz, küçük harf.</summary>
    public static string? Normalize(string? hash) =>
        string.IsNullOrWhiteSpace(hash) ? null : hash.Trim().ToLowerInvariant();
}
