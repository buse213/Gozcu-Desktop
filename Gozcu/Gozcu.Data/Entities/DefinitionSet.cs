namespace Gozcu.Data.Entities;

/// <summary>Şu an kullanılan tanım dosyası (tek satır, Id = 1).</summary>
public sealed class DefinitionSet
{
    public int Id { get; set; }
    public string Version { get; set; } = string.Empty;
    public byte[] JsonContent { get; set; } = Array.Empty<byte>();   // imzalanan baytlar, değiştirilmeden
    public string Signature { get; set; } = string.Empty;            // Base64
    public DateTime ImportedAtUtc { get; set; }
}