namespace Gozcu.Detection;

/// <summary>Arayüze gönderilen ilerleme bilgisi (ilerleme çubuğu için).</summary>
public sealed record ScanProgress(int Percent, string Message);