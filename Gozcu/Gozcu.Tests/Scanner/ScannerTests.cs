using Gozcu.Scanner;
using Gozcu.Scanner.Models;

namespace Gozcu.Tests.Scanner;

public class ProcessScannerTests
{
    [Fact]
    public async Task ProcessListIncludesCurrentProcess()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var processes = await new ProcessScanner().GetProcessInfosAsync(timeout.Token);

        Assert.Contains(processes, process => process.Pid == Environment.ProcessId);
    }

    [Fact]
    public async Task ProcessListHonorsCancellation()
    {
        var token = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new ProcessScanner().GetProcessInfosAsync(token));
    }

    [Fact]
    public async Task CurrentProcessHasPath()
    {
        var processes = await new ProcessScanner().GetProcessInfosAsync();
        var self = processes.Single(p => p.Pid == Environment.ProcessId);

        Assert.False(string.IsNullOrWhiteSpace(self.Path));
    }

    [Fact]
    public async Task ScanReportsResultsBeforeCancellation()
    {
        using var cts = new CancellationTokenSource();
        var collected = new List<ProcessScanResult>();
        var progress = new SyncProgress<ProcessScanResult>(result =>
        {
            collected.Add(result);
            if (collected.Count == 5) cts.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new ProcessScanner().ScanAsync(progress, cts.Token));

        Assert.True(collected.Count >= 5);
    }

    [Fact]
    public void KernelProcessesAreDetected()
    {
        Assert.True(new ProcessInfo(0, "Idle", null).IsKernelProcess());
        Assert.False(new ProcessInfo(1234, "notepad", null).IsKernelProcess());
        Assert.False(new ProcessInfo(0, "Idle", @"C:\x.exe").IsKernelProcess());
    }
}

public class AuthenticodeVerifierTests
{
    private readonly AuthenticodeVerifier verifier = new();

    [Fact]
    public void WindowsCatalogSignatureIsValid()
    {
        string path = Path.Combine(Environment.SystemDirectory, "kernel32.dll");

        SignatureResult result = verifier.Verify(path);

        Assert.Equal(SignatureStatus.Valid, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.Publisher));
    }

    [Fact]
    public void UnsignedBuildIsNotSigned()
    {
        string path = typeof(AuthenticodeVerifierTests).Assembly.Location;

        SignatureResult result = verifier.Verify(path);

        Assert.Equal(SignatureStatus.NotSigned, result.Status);
        Assert.Null(result.Publisher);
    }

    [Fact]
    public void MissingFileIsUnknown()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exe");

        Assert.Equal(SignatureStatus.Unknown, verifier.Verify(path).Status);
    }

    [Fact]
    public void UnreadableFileIsUnknown()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exe");
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            bufferSize: 4096, FileOptions.DeleteOnClose);

        Assert.Equal(SignatureStatus.Unknown, verifier.Verify(path).Status);
    }
}

internal sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
{
    public void Report(T value) => handler(value);
}