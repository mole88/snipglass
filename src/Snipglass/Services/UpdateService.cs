using Velopack;
using Velopack.Sources;

namespace Snipglass.Services;

public sealed class UpdateService : IDisposable
{
    public const string RepoUrl = "https://github.com/mole88/snipglass";

    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

    private readonly UpdateManager? _manager;
    private readonly CancellationTokenSource _cts = new();
    private UpdateInfo? _pendingUpdate;
    private Task? _backgroundTask;
    private bool _disposed;

    public UpdateService()
    {
        try
        {
            _manager = new UpdateManager(new GithubSource(RepoUrl, accessToken: null, prerelease: false));
        }
        catch (Exception ex)
        {
            Log.Error("Failed to initialize UpdateManager", ex);
        }
    }

    public event Action<string>? UpdateReady;

    public void StartBackgroundChecks()
    {
        if (_disposed || _manager is not { IsInstalled: true } || _backgroundTask is not null)
        {
            return;
        }

        _backgroundTask = RunBackgroundLoopAsync(_cts.Token);
    }

    public void ApplyAndRestart()
    {
        if (_manager is not { IsInstalled: true } || Volatile.Read(ref _pendingUpdate) is not { } info)
        {
            return;
        }

        try
        {
            _manager.ApplyUpdatesAndRestart(info.TargetFullRelease);
            Volatile.Write(ref _pendingUpdate, null);
        }
        catch (Exception ex)
        {
            Log.Error("Failed to apply updates and restart", ex);
        }
    }

    public void ApplyOnExitIfPending()
    {
        if (_manager is not { IsInstalled: true })
        {
            return;
        }

        var info = Interlocked.Exchange(ref _pendingUpdate, null);
        if (info is null)
        {
            return;
        }

        try
        {
            _manager.WaitExitThenApplyUpdates(info.TargetFullRelease, silent: true, restart: false);
        }
        catch (Exception ex)
        {
            Log.Error("Failed to schedule updates on exit", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
    }

    private async Task RunBackgroundLoopAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(InitialDelay, token).ConfigureAwait(false);
            if (await CheckOnceAsync(token).ConfigureAwait(false))
            {
                return;
            }

            using var timer = new PeriodicTimer(CheckInterval);
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                if (await CheckOnceAsync(token).ConfigureAwait(false))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            Log.Error("Update background loop failed", ex);
        }
    }

    private async Task<bool> CheckOnceAsync(CancellationToken token)
    {
        if (_manager is not { IsInstalled: true } || token.IsCancellationRequested)
        {
            return false;
        }

        try
        {
            var info = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (info is null || token.IsCancellationRequested)
            {
                return false;
            }

            await _manager.DownloadUpdatesAsync(info, cancelToken: token).ConfigureAwait(false);
            if (token.IsCancellationRequested)
            {
                return false;
            }

            Volatile.Write(ref _pendingUpdate, info);
            UpdateReady?.Invoke(info.TargetFullRelease.Version.ToString());
            return true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            Log.Error("Failed to check or download updates", ex);
            return false;
        }
    }
}
