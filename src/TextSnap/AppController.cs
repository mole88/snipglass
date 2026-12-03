using System.Windows;
using System.Windows.Threading;
using TextSnap.Models;
using TextSnap.Services;
using TextSnap.Tray;
using TextSnap.ViewModels;
using TextSnap.Views;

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
    private static readonly TimeSpan LoadingWindowDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan CopiedFeedbackDuration = TimeSpan.FromMilliseconds(300);

    private readonly TrayIconHost _tray;
    private readonly IOcrService _ocr;
    private readonly SettingsService _settings;

    private CaptureSession? _session;
    private ResultWindow? _resultWindow;
    private CapturedRegion? _lastRegion;
    private string _lastRawText = string.Empty;
    private bool _disposed;

    public AppController(TrayIconHost tray, IOcrService ocr, SettingsService settings)
    {
        _tray = tray;
        _ocr = ocr;
        _settings = settings;
    }

    public AppState State { get; private set; } = AppState.Idle;

    public void StartCapture(bool fromTrayMenu = false)
    {
        switch (State)
        {
            case AppState.Capturing:
                return;
            case AppState.Recognizing:
            case AppState.Reviewing:
                CloseResultWindow(saveLast: true);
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

            await RecognizeAndShowAsync(session, region).ConfigureAwait(true);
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

    private async Task RecognizeAndShowAsync(CaptureSession session, CapturedRegion region)
    {
        SetState(AppState.Recognizing);
        session.CloseOverlays();
        _lastRegion = region;

#if DEBUG
        DebugFragmentSaver.Save(region, enabled: true);
#endif

        var settings = _settings.Settings;
        var languageTag = settings.OcrLanguage;

        var viewModel = new ResultViewModel
        {
            MergeLines = settings.MergeLinesDefault,
            EnterCopies = settings.EnterCopies,
            SelectedLanguageTag = languageTag
        };

        if (settings.ShowResultWindow)
        {
            OpenResultWindow(region, viewModel, languageTag);
        }

        var outcome = await _ocr.RecognizeAsync(region.Fragment, languageTag, CancellationToken.None)
            .ConfigureAwait(true);

        if (session != _session)
        {
            return;
        }

        _lastRawText = outcome.IsSuccess ? RenderText(outcome, viewModel.MergeLines) : string.Empty;

        if (settings.ShowResultWindow)
        {
            ApplyOutcomeToWindow(outcome);
        }
        else
        {
            HandleWithoutResultWindow(region, viewModel, outcome);
        }
    }

    private void OpenResultWindow(CapturedRegion region, ResultViewModel viewModel, string? languageTag)
    {
        CreateResultWindow(region.GlobalRect, region.Monitor.WorkArea, viewModel, languageTag);
    }

    private void CreateResultWindow(Int32Rect selectionGlobal, Int32Rect workArea,
        ResultViewModel viewModel, string? languageTag)
    {
        var window = new ResultWindow(_ocr, viewModel, selectionGlobal, workArea);
        window.CopyRequested += (_, _) => CopyAndClose();
        window.CloseRequested += (_, _) => CloseResultWindow(saveLast: true);
        window.CaptureAgainRequested += (_, _) =>
        {
            CloseResultWindow(saveLast: true);
            StartCapture();
        };
        window.LanguageChanged += async (_, tag) => await RerunWithLanguageAsync(tag).ConfigureAwait(true);
        window.MergeToggled += (_, _) => RebuildText();
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_resultWindow, window))
            {
                _resultWindow = null;
            }
        };

        _resultWindow = window;
        SetState(AppState.Reviewing);
        window.ShowWithAnimation();
    }

    private async Task RerunWithLanguageAsync(string? languageTag)
    {
        if (_resultWindow is null || _lastRegion is null)
        {
            return;
        }

        var viewModel = _resultWindow.ViewModel;
        viewModel.State = ResultState.Loading;

        var outcome = await _ocr.RecognizeAsync(_lastRegion.Fragment, languageTag, CancellationToken.None)
            .ConfigureAwait(true);

        _lastRawText = outcome.IsSuccess ? RenderText(outcome, viewModel.MergeLines) : string.Empty;
        ApplyOutcomeToWindow(outcome);
        PersistDefaultLanguage(languageTag);
    }

    private void PersistDefaultLanguage(string? languageTag)
    {
        if (!string.Equals(_settings.Settings.OcrLanguage, languageTag, StringComparison.OrdinalIgnoreCase))
        {
            _settings.Update(s => s.OcrLanguage = languageTag);
        }
    }

    private void ApplyOutcomeToWindow(OcrOutcome outcome)
    {
        if (_resultWindow is null)
        {
            return;
        }

        var viewModel = _resultWindow.ViewModel;
        viewModel.Outcome = outcome;

        if (outcome.IsError)
        {
            viewModel.State = ResultState.Error;
            viewModel.ErrorMessage = outcome.ErrorMessage ?? string.Empty;
            return;
        }

        if (!outcome.HasText)
        {
            viewModel.State = ResultState.NotFound;
            return;
        }

        viewModel.State = ResultState.Text;
        viewModel.Text = _lastRawText;
        _resultWindow.ApplyRebuiltText(_lastRawText);
        _tray.LastResultAvailable = true;
    }

    private void RebuildText()
    {
        if (_resultWindow?.ViewModel.Outcome is not { IsSuccess: true } outcome)
        {
            return;
        }

        var merge = _resultWindow.ViewModel.MergeLines;
        _lastRawText = RenderText(outcome, merge);
        _resultWindow.ApplyRebuiltText(_lastRawText);
    }

    private static string RenderText(OcrOutcome outcome, bool merge) =>
        TextFormatter.Format(outcome.Lines,
            merge ? TextLayoutMode.MergeLines : TextLayoutMode.AsOnScreen);

    private void HandleWithoutResultWindow(CapturedRegion region, ResultViewModel viewModel, OcrOutcome outcome)
    {
        if (!outcome.HasText)
        {
            var message = outcome.IsError ? outcome.ErrorMessage : Resources.Strings.Result_NotFound;
            ToastWindow.Show(region.GlobalRect, region.Monitor.WorkArea, message ?? string.Empty);
            EndScenario();
            return;
        }

        var text = RenderText(outcome, viewModel.MergeLines);
        if (ClipboardService.TrySetText(text))
        {
            _tray.LastResultAvailable = true;
            var preview = text.Length > 40 ? text[..40] + "…" : text;
            ToastWindow.Show(region.GlobalRect, region.Monitor.WorkArea, $"✓ Скопировано · {preview}");
        }
        else
        {
            ToastWindow.Show(region.GlobalRect, region.Monitor.WorkArea, Resources.Strings.Result_CopyFailed);
        }

        EndScenario();
    }

    private void CopyAndClose()
    {
        if (_resultWindow is null)
        {
            return;
        }

        var text = _resultWindow.ViewModel.Text;
        if (!ClipboardService.TrySetText(text))
        {
            MessageBox.Show(Resources.Strings.Result_CopyFailed, Resources.Strings.Result_Title,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _tray.LastResultAvailable = true;
        _resultWindow.ShowCopiedState();

        var timer = new DispatcherTimer { Interval = CopiedFeedbackDuration };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (_resultWindow is { } window)
            {
                window.CloseWithAnimation();
            }

            EndScenario();
        };
        timer.Start();
    }

    public void ShowLastResult()
    {
        if (!_tray.LastResultAvailable)
        {
            return;
        }

        if (_resultWindow is { } existing)
        {
            existing.Activate();
            return;
        }

        var viewModel = new ResultViewModel
        {
            MergeLines = _settings.Settings.MergeLinesDefault,
            EnterCopies = _settings.Settings.EnterCopies,
            SelectedLanguageTag = _settings.Settings.OcrLanguage,
            Text = _lastRawText,
            State = string.IsNullOrEmpty(_lastRawText) ? ResultState.NotFound : ResultState.Text
        };

        var workArea = _lastRegion?.Monitor.WorkArea ?? PrimaryWorkArea();
        var selection = _lastRegion?.GlobalRect ?? workArea;
        CreateResultWindow(selection, workArea, viewModel, _settings.Settings.OcrLanguage);
        _resultWindow?.ApplyRebuiltText(_lastRawText);
    }

    private static Int32Rect PrimaryWorkArea() => new(0, 0,
        (int)SystemParameters.WorkArea.Right, (int)SystemParameters.WorkArea.Bottom);

    private void CloseResultWindow(bool saveLast)
    {
        _resultWindow?.Close();
        _resultWindow = null;
        if (saveLast && !string.IsNullOrEmpty(_lastRawText))
        {
            _tray.LastResultAvailable = true;
        }

        if (State is AppState.Reviewing or AppState.Recognizing)
        {
            EndScenario();
        }
    }

    private void EndScenario()
    {
        _session?.Dispose();
        _session = null;
        _lastRegion = null;
        // 4K snapshots are tens of MB; compact the LOH right after a scenario completes.
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode =
            System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect();
        SetState(AppState.Idle);
    }

    private void SetState(AppState state)
    {
        if (State == AppState.Idle && state != AppState.Idle)
        {
            PowerThrottling.DisableEfficiency();
        }
        else if (state == AppState.Idle && State != AppState.Idle)
        {
            PowerThrottling.EnableEfficiency();
        }

        State = state;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _resultWindow?.Close();
        _resultWindow = null;
        _session?.Dispose();
        _session = null;
    }
}
