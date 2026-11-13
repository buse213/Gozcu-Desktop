using Gozcu.Scanner;

namespace Gozcu.Tests.Startup;

public class StartupScannerTests
{
    [Theory]
    [InlineData(@"""C:\Program Files\App\app.exe"" /start", @"C:\Program Files\App\app.exe")]
    [InlineData(@"""C:\Tools\app.exe""", @"C:\Tools\app.exe")]
    [InlineData(@"C:\Tools\app.exe /silent", @"C:\Tools\app.exe")]
    [InlineData(@"C:\Tools\app.exe", @"C:\Tools\app.exe")]
    [InlineData(@"C:\Program Files\App\app.exe /silent", @"C:\Program Files\App\app.exe")]
    [InlineData(@"C:\TOOLS\APP.EXE /x", @"C:\TOOLS\APP.EXE")]
    [InlineData("rundll32.exe shell32.dll,Control_RunDLL", "rundll32.exe")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void ExtractExePath_returns_only_the_exe_path(string? rawCommand, string expected)
    {
        Assert.Equal(expected, StartupScanner.ExtractExePath(rawCommand));
    }

    [Fact]
    public void ExtractExePath_expands_environment_variables()
    {
        string result = StartupScanner.ExtractExePath(@"%SystemRoot%\system32\notepad.exe -x");

        Assert.DoesNotContain("%", result);
        Assert.EndsWith(@"system32\notepad.exe", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ScanStartupItems_does_not_throw_and_tags_every_item()
    {
        List<StartupItemInfo> items = new StartupScanner().ScanStartupItems();

        Assert.NotNull(items);
        Assert.All(items, item => Assert.False(string.IsNullOrEmpty(item.LocationType)));
    }
}