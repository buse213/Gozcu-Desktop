using Gozcu.Scanner.Models;
using PeNet;

namespace Gozcu.Scanner;

/// <summary>
/// GOZ-29 (US-005, US-008): Bir .exe dosyasının import tablosunu (PeNet 5.1.0, Apache-2.0) okuyup
/// klavye dinleme ve ekran yakalama işlevlerini bulur. Liste GOZ-22 araştırmasının kararına göredir:
/// - GetKeyState hariç: neredeyse her program kullanıyor, sinyal değeri yok.
/// - LoadLibrary/GetProcAddress hariç: her programda var.
/// - Yalnızca exe'nin kendi import tablosuna bakılır; yüklediği DLL'ler bu kartın kapsamında değil.
/// Okunamayan, PE olmayan ya da çok büyük dosyalarda "sinyal yok" döner, hata fırlatmaz.
/// </summary>
public sealed class ImportSignalReader
{
    /// <summary>Daha büyük dosyalar okunmaz (PeNet dosyayı belleğe alır; tarama yavaşlamasın).</summary>
    public const long MaxFileSizeBytes = 64L * 1024 * 1024;

    private static readonly string[] KeyboardApiNames =
    {
        "SetWindowsHookExA", "SetWindowsHookExW",
        "GetAsyncKeyState", "GetKeyboardState",
        "RegisterRawInputDevices", "GetRawInputData"
    };

    private static readonly string[] ScreenCaptureApiNames =
    {
        "BitBlt", "PrintWindow", "CreateCompatibleBitmap",
        "CreateDXGIFactory", "CreateDXGIFactory1", "CreateDXGIFactory2"
    };

    private readonly Dictionary<string, ImportSignals> _cache = new(StringComparer.OrdinalIgnoreCase);

    public ImportSignals Read(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            return ImportSignals.None;

        if (_cache.TryGetValue(exePath, out var cached))
            return cached;

        ImportSignals result = ReadUncached(exePath);
        _cache[exePath] = result;
        return result;
    }

    private static ImportSignals ReadUncached(string exePath)
    {
        try
        {
            var info = new FileInfo(exePath);
            if (!info.Exists || info.Length > MaxFileSizeBytes || !PeFile.IsPeFile(exePath))
                return ImportSignals.None;

            var pe = new PeFile(exePath);
            return Classify(pe.ImportedFunctions?.Select(f => f.Name));
        }
        catch (Exception)
        {
            // Dosya kilitli, bozuk ya da erişim yok: tahmin yürütme, "sinyal yok" de.
            return ImportSignals.None;
        }
    }

    /// <summary>İşlev adlarını klavye ve ekran gruplarına ayırır (testlerde doğrudan kullanılır).</summary>
    public static ImportSignals Classify(IEnumerable<string?>? importNames)
    {
        var names = new HashSet<string>(
            (importNames ?? Enumerable.Empty<string?>()).OfType<string>(),
            StringComparer.OrdinalIgnoreCase);

        var keyboard = KeyboardApiNames.Where(names.Contains).ToList();
        var screen = ScreenCaptureApiNames.Where(names.Contains).ToList();

        return keyboard.Count == 0 && screen.Count == 0
            ? ImportSignals.None
            : new ImportSignals(keyboard, screen);
    }
}
