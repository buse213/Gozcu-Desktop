using PeNet;

// GOZ-22 araştırma aracı: exe'lerin import tablosuna (kullandığı Windows API'leri) bakar,
// klavye dinleme ve ekran yakalama ile ilgili API'leri işaretler.
// Kullanım: dotnet run --project tools\Gozcu.ImportInspector -- <exe1> <exe2> ...

var signals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    // Klavye
    ["SetWindowsHookExA"] = "Klavye",
    ["SetWindowsHookExW"] = "Klavye",
    ["GetAsyncKeyState"] = "Klavye",
    ["GetKeyState"] = "Klavye",
    ["GetKeyboardState"] = "Klavye",
    ["RegisterRawInputDevices"] = "Klavye",
    ["GetRawInputData"] = "Klavye",
    // Ekran
    ["BitBlt"] = "Ekran",
    ["PrintWindow"] = "Ekran",
    ["CreateCompatibleBitmap"] = "Ekran",
    ["GetWindowDC"] = "Ekran",
    ["CreateDXGIFactory"] = "Ekran",
    ["CreateDXGIFactory1"] = "Ekran",
    ["CreateDXGIFactory2"] = "Ekran",
    // Gizleme ihtimali: API'yi çalışma anında yükleyen programlar listede görünmeyebilir
    ["LoadLibraryA"] = "Dinamik",
    ["LoadLibraryW"] = "Dinamik",
    ["GetProcAddress"] = "Dinamik",
};

if (args.Length == 0)
{
    Console.WriteLine("Kullanım: dotnet run --project tools\\Gozcu.ImportInspector -- <exe1> <exe2> ...");
    return 1;
}

var tableRows = new List<string>();

foreach (string raw in args)
{
    string path = Environment.ExpandEnvironmentVariables(raw);
    string name = Path.GetFileName(path);
    Console.WriteLine();
    Console.WriteLine($"=== {name}");

    if (!File.Exists(path))
    {
        Console.WriteLine("  Dosya bulunamadı, atlandı.");
        continue;
    }

    if (!PeFile.IsPeFile(path))
    {
        Console.WriteLine("  PE dosyası değil, atlandı.");
        continue;
    }

    var pe = new PeFile(path);
    var imports = pe.ImportedFunctions ?? Array.Empty<PeNet.Header.Pe.ImportFunction>();

    var found = imports
        .Where(i => i.Name != null && signals.ContainsKey(i.Name))
        .Select(i => (Api: i.Name!, Dll: i.DLL, Kind: signals[i.Name!]))
        .DistinctBy(x => x.Api)
        .OrderBy(x => x.Kind).ThenBy(x => x.Api)
        .ToList();

    Console.WriteLine($"  .NET programı: {(pe.IsDotNet ? "Evet (API'ler import tablosunda görünmeyebilir)" : "Hayır")}");
    Console.WriteLine($"  Toplam import: {imports.Length}");

    if (found.Count == 0)
        Console.WriteLine("  Sinyal API'si bulunamadı.");
    else
        foreach (var f in found)
            Console.WriteLine($"  [{f.Kind}] {f.Api}  ({f.Dll})");

    string Join(string kind)
    {
        var apis = found.Where(f => f.Kind == kind).Select(f => f.Api).ToList();
        return apis.Count == 0 ? "-" : string.Join(", ", apis);
    }

    tableRows.Add($"| {name} | {(pe.IsDotNet ? "Evet" : "Hayır")} | {imports.Length} | {Join("Klavye")} | {Join("Ekran")} | {Join("Dinamik")} |");
}

// Karar notuna doğrudan yapıştırılabilecek tablo
Console.WriteLine();
Console.WriteLine("| Program | .NET | Import sayısı | Klavye API'leri | Ekran API'leri | Dinamik yükleme |");
Console.WriteLine("|---|---|---|---|---|---|");
tableRows.ForEach(Console.WriteLine);
return 0;