using System.Windows;
using System.Windows.Threading;
using Snipglass.Models;
using Snipglass.Services;
using Snipglass.Tray;
using Snipglass.ViewModels;
using Snipglass.Views;

namespace Snipglass;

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
    private static readonly TimeSpan CopiedFeedbackDuration = TimeSpan.FromMilliseconds(420);

    private readonly TrayIconHost _tray;
    private readonly IOcrService _ocr;
    private readonly SettingsService _settings;

    private CaptureSession? _session;
    private ResultWindow? _resultWindow;
    private CapturedRegion? _lastRegion;
    private OcrOutcome? _lastOutcome;
    private Int32Rect? _lastSelection;
    private Int32Rect? _lastWorkArea;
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
        var languageTag = LocalOcrService.NormalizeLanguageTag(settings.OcrLanguage);
        var backdrop = CreateBackdrop(region);
        _lastSelection = region.GlobalRect;
        _lastWorkArea = region.Monitor.WorkArea;

        var viewModel = new ResultViewModel
        {
            MergeLines = settings.MergeLinesDefault,
            EnterCopies = settings.EnterCopies,
            SelectedLanguageTag = languageTag
        };

        if (settings.ShowResultWindow)
        {
            CreateResultWindow(region.GlobalRect, region.Monitor.WorkArea, viewModel, backdrop);
        }

        var outcome = await _ocr.RecognizeAsync(region.Fragment, languageTag, CancellationToken.None)
            .ConfigureAwait(true);

        if (session != _session)
        {
            return;
        }

        _lastOutcome = outcome;
        _lastRawText = outcome.IsSuccess ? RenderText(outcome, viewModel.MergeLines) : string.Empty;

        if (settings.ShowResultWindow)
        {
            ApplyOutcomeToWindow(outcome);
        }
        else
        {
            HandleWithoutResultWindow(region, viewModel, outcome, backdrop);
        }
    }

    private static GlassBackdrop? CreateBackdrop(CapturedRegion region)
    {
        try
        {
            return GlassBackdrop.FromSnapshot(region.Snapshot, region.Monitor.Bounds);
        }
        catch (Exception ex)
        {
            Log.Error("Failed to prepare glass backdrop", ex);
            return null;
        }
    }

    private void CreateResultWindow(Int32Rect selectionGlobal, Int32Rect workArea,
        ResultViewModel viewModel, GlassBackdrop? backdrop)
    {
        var window = new ResultWindow(_ocr, viewModel, selectionGlobal, workArea, backdrop);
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

        languageTag = string.IsNullOrWhiteSpace(languageTag) ? null : languageTag;

        var viewModel = _resultWindow.ViewModel;
        viewModel.State = ResultState.Loading;

        var outcome = await _ocr.RecognizeAsync(_lastRegion.Fragment, languageTag, CancellationToken.None)
            .ConfigureAwait(true);

        _lastOutcome = outcome;
        _lastRawText = outcome.IsSuccess ? RenderText(outcome, viewModel.MergeLines) : string.Empty;
        ApplyOutcomeToWindow(outcome);
        PersistDefaultLanguage(languageTag);
    }

    private void PersistDefaultLanguage(string? languageTag)
    {
        languageTag = LocalOcrService.NormalizeLanguageTag(languageTag);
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
        _resultWindow.FocusEditorToEnd();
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

    private void HandleWithoutResultWindow(CapturedRegion region, ResultViewModel viewModel, OcrOutcome outcome,
        GlassBackdrop? backdrop)
    {
        if (!outcome.HasText)
        {
            var title = outcome.IsError
                ? (outcome.ErrorMessage ?? Resources.Strings.CaptureErrorTitle)
                : Resources.Strings.Result_NotFound;
            ToastWindow.Show(region.GlobalRect, region.Monitor.WorkArea, title, null,
                outcome.IsError ? ToastKind.Error : ToastKind.Warning, backdrop);
            EndScenario();
            return;
        }

        var text = RenderText(outcome, viewModel.MergeLines);
        if (ClipboardService.TrySetText(text))
        {
            _tray.LastResultAvailable = true;
            var preview = text.Replace("\r\n", " ").Replace('\n', ' ').Trim();
            if (preview.Length > 48)
            {
                preview = preview[..48] + "…";
            }

            ToastWindow.Show(region.GlobalRect, region.Monitor.WorkArea,
                Resources.Strings.Toast_CopiedTitle, preview, ToastKind.Success, backdrop);
        }
        else
        {
            ToastWindow.Show(region.GlobalRect, region.Monitor.WorkArea,
                Resources.Strings.Result_CopyFailed, null, ToastKind.Error, backdrop);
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
            _resultWindow.ResetCopying();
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

        var mergeDefault = _settings.Settings.MergeLinesDefault;
        if (_lastOutcome is { IsSuccess: true })
        {
            _lastRawText = RenderText(_lastOutcome, mergeDefault);
        }

        var viewModel = new ResultViewModel
        {
            MergeLines = mergeDefault,
            EnterCopies = _settings.Settings.EnterCopies,
            SelectedLanguageTag = LocalOcrService.NormalizeLanguageTag(_settings.Settings.OcrLanguage),
            CanChangeLanguage = false,
            Outcome = _lastOutcome,
            Text = _lastRawText,
            State = string.IsNullOrEmpty(_lastRawText) ? ResultState.NotFound : ResultState.Text
        };

        var workArea = _lastWorkArea ?? PrimaryWorkArea();
        var selection = _lastSelection ?? workArea;
        CreateResultWindow(selection, workArea, viewModel, GlassBackdrop.TryCapture(selection));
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
