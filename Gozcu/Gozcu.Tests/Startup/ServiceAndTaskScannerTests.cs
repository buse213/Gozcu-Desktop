using Gozcu.Scanner;

namespace Gozcu.Tests.Startup;

public class ServiceAndTaskScannerTests
{
    [Theory]
    [InlineData(@"C:\Windows\System32\svchost.exe", @"C:\Windows", true)]
    [InlineData(@"c:\windows\system32\svchost.exe", @"C:\Windows\", true)]
    [InlineData(@"C:\WindowsApps\app\app.exe", @"C:\Windows", false)]
    [InlineData(@"C:\Windows.old\x.exe", @"C:\Windows", false)]
    [InlineData(@"C:\Program Files\App\app.exe", @"C:\Windows", false)]
    [InlineData("", @"C:\Windows", false)]
    [InlineData(null, @"C:\Windows", false)]
    public void IsUnderDirectory_matches_only_real_subpaths(string? path, string directory, bool expected)
    {
        Assert.Equal(expected, ServiceAndTaskScanner.IsUnderDirectory(path, directory));
    }

    [Theory]
    [InlineData(@"\Microsoft\Windows\Defrag\ScheduledDefrag", true, true)]
    [InlineData(@"\microsoft\windows\defrag\scheduleddefrag", true, true)]
    [InlineData(@"\Microsoft\Windows\Defrag\ScheduledDefrag", false, false)]
    [InlineData(@"\Microsoft\Office\Office Automatic Updates 2.0", true, false)]
    [InlineData(@"\GoogleUpdater\GoogleUpdaterTaskUser", true, false)]
    [InlineData(null, true, false)]
    public void ShouldSkipTask_skips_only_windows_tasks_when_asked(
        string? taskPath, bool skipWindowsTasks, bool expected)
    {
        Assert.Equal(expected, ServiceAndTaskScanner.ShouldSkipTask(taskPath, skipWindowsTasks));
    }

    [Theory]
    [InlineData(@"""C:\Program Files\NVIDIA\nvcontainer.exe"" -s NvContainerLocalSystem", @"C:\Program Files\NVIDIA\nvcontainer.exe")]
    [InlineData(@"C:\Program Files\Microsoft SQL Server\sqlservr.exe -sMSSQLSERVER", @"C:\Program Files\Microsoft SQL Server\sqlservr.exe")]
    public void Service_path_names_are_parsed_with_the_shared_extractor(string pathName, string expected)
    {
        Assert.Equal(expected, StartupScanner.ExtractExePath(pathName));
    }

    [Fact]
    public void ScanPersistentItems_does_not_throw_and_tags_every_item()
    {
        // Gerçek görev zamanlayıcıyı ve WMI'yi okur, birkaç saniye sürebilir
        var scanner = new ServiceAndTaskScanner();

        List<StartupItemInfo> items = scanner.ScanPersistentItems();

        Assert.NotNull(items);
        Assert.All(items, item => Assert.Contains(
            item.LocationType,
            new[] { ServiceAndTaskScanner.ScheduledTaskTag, ServiceAndTaskScanner.ServiceTag }));
    }
}