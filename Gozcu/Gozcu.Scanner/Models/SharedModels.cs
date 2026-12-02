namespace Gozcu.Scanner.Models;

public record ProcessInfo(int Pid, string Name, string? Path);

public enum SignatureStatus { Valid, NotSigned, Invalid, Unknown }

public record SignatureResult(SignatureStatus Status, string? Publisher);

/// <summary>
/// GOZ-29: Programın import tablosunda bulunan klavye dinleme ve ekran yakalama işlevleri.
/// Tek başına kanıt değildir; FindingEvaluator başka belirtilerle birlikte puanlar.
/// </summary>
public sealed record ImportSignals(IReadOnlyList<string> KeyboardApis, IReadOnlyList<string> ScreenCaptureApis)
{
    public static readonly ImportSignals None = new(Array.Empty<string>(), Array.Empty<string>());

    public bool HasKeyboard => KeyboardApis.Count > 0;
    public bool HasScreenCapture => ScreenCaptureApis.Count > 0;
}

/// <param name="Imports">GOZ-29: import tablosu sinyalleri (okunamadıysa null ya da None).</param>
public record ProcessScanResult(ProcessInfo Process, SignatureResult Signature, ImportSignals? Imports = null);
