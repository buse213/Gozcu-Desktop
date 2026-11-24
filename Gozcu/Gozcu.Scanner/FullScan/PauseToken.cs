using System.Threading;
using System.Threading.Tasks;

namespace Gozcu.Scanner.FullScan;

/// <summary>
/// Duraklat / devam kontrolü. UI tarafı Source'u tutar, tarayıcıya Token verilir.
/// </summary>
public sealed class PauseTokenSource
{
    private readonly object _lock = new();
    private TaskCompletionSource<bool>? _paused; // null => çalışıyor

    public bool IsPaused
    {
        get { lock (_lock) return _paused != null; }
    }

    public PauseToken Token => new(this);

    public void Pause()
    {
        lock (_lock)
        {
            _paused ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public void Resume()
    {
        TaskCompletionSource<bool>? tcs;
        lock (_lock)
        {
            tcs = _paused;
            _paused = null;
        }
        tcs?.TrySetResult(true);
    }

    internal Task WaitWhilePausedAsync(CancellationToken ct)
    {
        Task waitTask;
        lock (_lock)
        {
            if (_paused == null) return Task.CompletedTask;
            waitTask = _paused.Task;
        }
        // Duraklatılmışken iptal edilirse beklemeden çık.
        return waitTask.WaitAsync(ct);
    }
}

public readonly struct PauseToken
{
    private readonly PauseTokenSource? _source;

    internal PauseToken(PauseTokenSource source) => _source = source;

    public static PauseToken None => default;

    public bool IsPaused => _source?.IsPaused ?? false;

    public Task WaitWhilePausedAsync(CancellationToken ct = default) =>
        _source?.WaitWhilePausedAsync(ct) ?? Task.CompletedTask;
}