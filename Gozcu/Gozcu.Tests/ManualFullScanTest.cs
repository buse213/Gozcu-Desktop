using Gozcu.Scanner.FullScan;
using Xunit;
using Xunit.Abstractions;

namespace Gozcu.Tests;

public class ManualFullScanTest
{
    private readonly ITestOutputHelper _out;
    public ManualFullScanTest(ITestOutputHelper output) => _out = output;

    [Fact(Skip = "Elle çalıştır")]
    public async Task Gercek_klasoru_tara()
    {
        var options = new FullScanOptions { Roots = { @"C:\Program Files" } };
        var result = await new FileSystemScanner(_out.WriteLine).ScanAsync(options);

        _out.WriteLine($"Dosya: {result.Files.Count}, atlanan klasör: {result.SkippedDirectories.Count}, süre: {result.Elapsed}");
        foreach (var f in result.Files.Take(10))
            _out.WriteLine($"{f.Path}  {f.Sha256 ?? f.HashError}");
    }
}