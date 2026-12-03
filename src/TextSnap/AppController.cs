using System.Diagnostics;
using System.Windows;
using TextSnap.Models;
using TextSnap.Services;

namespace TextSnap;

public enum AppState
{
    Idle,
    Capturing,
    Recognizing,
    Reviewing
}

public sealed class AppController : IDisposable
{
    private readonly IOcrService _ocr;
    private CaptureSession? _session;
    private bool _disposed;

    public AppController(IOcrService ocr)
    {
        _ocr = ocr;
    }

    public AppState State { get; private set; } = AppState.Idle;

    public event EventHandler<AppState>? StateChanged;

    public void StartCapture(bool fromTrayMenu = false)
    {
        switch (State)
        {
            case AppState.Capturing:
                return;
            case AppState.Recognizing:
            case AppState.Reviewing:
                EndScenario();
                break;
        }

        SetState(AppState.Capturing);
        var session = new CaptureSession();
        _session = session;
        session.Start(fromTrayMenu);
        _ = AwaitSelectionAsync(session, session.Completion);
    }

    private async Task AwaitSelectionAsync(CaptureSession session, Task<CapturedRegion?> task)
    {
        try
        {
            var region = await task.ConfigureAwait(true);
            if (session != _session)
            {
                return;
            }

            if (region is null)
            {
                EndScenario();
                return;
            }

            SetState(AppState.Recognizing);
            await HandleRegionAsync(session, region).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            // F3.9: never leave the user with a frozen screen.
            Log.Error("Capture scenario failed", ex);
            session.Dispose();
            if (ReferenceEquals(session, _session))
            {
                _session = null;
            }

            SetState(AppState.Idle);
            MessageBox.Show(ex.Message, Resources.Strings.CaptureErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task HandleRegionAsync(CaptureSession session, CapturedRegion region)
    {
        var path = DebugFragmentSaver.Save(region, enabled: true);
        session.CloseOverlays();

        var outcome = await _ocr.RecognizeAsync(region.Fragment, languageTag: null, CancellationToken.None)
            .ConfigureAwait(true);
        SetState(AppState.Reviewing);

        if (path is not null)
        {
            Process.Start(new ProcessStartInfo("explorer.exe",
                $"/select,\"{path}\"") { UseShellExecute = true });
        }

        var body = outcome.IsError
            ? outcome.ErrorMessage
            : outcome.HasText ? outcome.Text : "Текст не найден";
        MessageBox.Show(body ?? string.Empty, "TextSnap", MessageBoxButton.OK, MessageBoxImage.Information);
        EndScenario();
    }

    private void EndScenario()
    {
        _session?.Dispose();
        _session = null;
        SetState(AppState.Idle);
    }

    private void SetState(AppState state)
    {
        if (State == state)
        {
            return;
        }

        State = state;
        StateChanged?.Invoke(this, state);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _session?.Dispose();
        _session = null;
    }
}
