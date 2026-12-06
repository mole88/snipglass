using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Snipglass.Interop;
using Snipglass.Models;
using Snipglass.Resources;
using Snipglass.Services;
using Snipglass.ViewModels;
using Snipglass.Views.Controls;
using Wpf.Ui.Controls;

namespace Snipglass.Views;

public partial class ResultWindow : Window
{
    private const double ShadowMargin = 20;

    private readonly IOcrService _ocr;
    private readonly ResultViewModel _vm;
    private readonly Int32Rect _selectionGlobal;
    private readonly Int32Rect _workArea;
    private bool _userMoved;
    private bool _copying;

    public ResultWindow(IOcrService ocr, ResultViewModel viewModel, Int32Rect selectionGlobal, Int32Rect workArea,
        GlassBackdrop? backdrop = null)
    {
        InitializeComponent();

        _ocr = ocr;
        _vm = viewModel;
        _selectionGlobal = selectionGlobal;
        _workArea = workArea;
        DataContext = _vm;
        Glass.Backdrop = backdrop;

        PopulateLanguages();
        LanguagePicker.SelectionChanged += OnLanguagePicked;

        _vm.PropertyChanged += OnViewModelPropertyChanged;

        SourceInitialized += (_, _) => ApplyPlacement();
        Loaded += OnLoaded;
        SizeChanged += (_, _) => ApplyPlacement();
    }

    public event EventHandler? CopyRequested;
    public event EventHandler? CaptureAgainRequested;
    public event EventHandler? CloseRequested;
    public event EventHandler<string?>? LanguageChanged;
    public event EventHandler<bool>? MergeToggled;

    public ResultViewModel ViewModel => _vm;

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResultViewModel.State) && _vm.HasText)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, FocusEditorToEnd);
        }
    }

    public void ShowWithAnimation()
    {
        Opacity = 0;
        Show();
        Activate();
        FocusEditorToEnd();
        if (!SystemParameters.ClientAreaAnimation)
        {
            Opacity = 1;
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });

        var scale = new ScaleTransform(0.97, 0.97);
        RootGrid.RenderTransformOrigin = new Point(0.5, 0);
        RootGrid.RenderTransform = scale;
        var grow = new DoubleAnimation(0.97, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease };
        // The scale shifts the glass on screen; re-align the backdrop once it settles.
        grow.Completed += (_, _) => Glass.RefreshBackdrop();
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
    }

    public void CloseWithAnimation(Action? afterClose = null)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            afterClose?.Invoke();
            Close();
            return;
        }

        var fade = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(130));
        fade.Completed += (_, _) =>
        {
            afterClose?.Invoke();
            Close();
        };
        BeginAnimation(OpacityProperty, fade);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyPlacement();
        FocusEditorToEnd();
    }

    public void FocusEditorToEnd()
    {
        if (!_vm.HasText)
        {
            return;
        }

        TextEditor.Focus();
        TextEditor.CaretIndex = TextEditor.Text.Length;
        TextEditor.SelectionStart = TextEditor.Text.Length;
        TextEditor.SelectionLength = 0;
    }

    private void ApplyPlacement()
    {
        if (_userMoved)
        {
            return;
        }

        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        TextEditor.MaxHeight = _workArea.Height * 0.5 / dpi.DpiScaleY;

        // Place the visible panel, not the transparent shadow margin around it.
        var marginX = ShadowMargin * dpi.DpiScaleX;
        var marginY = ShadowMargin * dpi.DpiScaleY;
        var panel = new Size(
            Math.Max(1, ActualWidth * dpi.DpiScaleX - marginX * 2),
            Math.Max(1, ActualHeight * dpi.DpiScaleY - marginY * 2));
        var placement = ResultPlacementCalculator.Place(_selectionGlobal, panel, _workArea);

        NativeMethods.SetWindowPos(handle, NativeMethods.HWND_TOPMOST,
            (int)Math.Round(placement.X - marginX), (int)Math.Round(placement.Y - marginY),
            0, 0, NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
    }

    private void OnRootMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        if (SmoothWindowDrag.Start(this, RootGrid, (_, _) => Glass.RefreshBackdrop()) is not null)
        {
            _userMoved = true;
            e.Handled = true;
        }
    }

    private void PopulateLanguages()
    {
        var options = new List<PickerOption>
        {
            new(Strings.Settings_AutoLanguageFull, null, Strings.Settings_AutoLanguage)
        };
        options.AddRange(_ocr.GetAvailableLanguages()
            .Select(l => new PickerOption(l.DisplayName, l.Tag, ShortTag(l.Tag))));
        LanguagePicker.Options = options;
        LanguagePicker.SelectedValue = options.Any(o => Equals(o.Value, _vm.SelectedLanguageTag))
            ? _vm.SelectedLanguageTag
            : null;
    }

    private static string ShortTag(string tag)
    {
        var dash = tag.IndexOf('-');
        return (dash > 0 ? tag[..dash] : tag).ToUpperInvariant();
    }

    private void OnLanguagePicked(object? sender, object? value)
    {
        _vm.SelectedLanguageTag = value as string;
        LanguageChanged?.Invoke(this, _vm.SelectedLanguageTag);
    }

    private void OnMergeToggled(object sender, RoutedEventArgs e) => SetMerge(!_vm.MergeLines);

    public void SetMerge(bool merge)
    {
        _vm.MergeLines = merge;
        MergeToggled?.Invoke(this, merge);
    }

    public void ApplyRebuiltText(string text)
    {
        // Undoable replacement so Ctrl+Z restores manual edits (F5.4).
        var previous = _vm.Text;
        TextEditor.BeginChange();
        TextEditor.SelectAll();
        TextEditor.SelectedText = text;
        TextEditor.EndChange();

        if (text.Length == 0 && previous.Length == 0)
        {
            return;
        }

        TextEditor.CaretIndex = text.Length;
    }

    private void RequestCopy()
    {
        if (_copying || !_vm.HasText)
        {
            return;
        }

        _copying = true;
        CopyRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.ImeProcessed)
        {
            return;
        }

        var enter = e.Key is Key.Enter or Key.Return;
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        if (enter && (ctrl || (_vm.EnterCopies && !shift)))
        {
            e.Handled = true;
            RequestCopy();
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (!_vm.HasText || e.Key is not (Key.Enter or Key.Return))
        {
            return;
        }

        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (ctrl || (_vm.EnterCopies && !shift && !IsInteractiveControlFocused()))
        {
            e.Handled = true;
            RequestCopy();
        }
    }

    private static bool IsInteractiveControlFocused()
    {
        if (Keyboard.FocusedElement is not DependencyObject focused)
        {
            return false;
        }

        for (var current = focused; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is ButtonBase or ComboBox or ComboBoxItem)
            {
                return true;
            }
        }

        return false;
    }

    private void OnCloseClicked(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void OnCopyClicked(object sender, RoutedEventArgs e) => RequestCopy();

    private void OnCaptureAgainClicked(object sender, RoutedEventArgs e) =>
        CaptureAgainRequested?.Invoke(this, EventArgs.Empty);

    private void OnOpenLanguageSettingsClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:regionlanguage") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Error("Failed to open language settings", ex);
        }
    }

    public void ShowCopiedState()
    {
        CopyButton.SetResourceReference(BackgroundProperty, "GlassSuccessBrush");
        CopyIcon.Symbol = SymbolRegular.Checkmark16;
        CopyLabel.Text = Strings.Result_Copied;
    }

    public void ResetCopying() => _copying = false;

    public void SelectLanguageByTag(string? tag) => LanguagePicker.SelectedValue = tag;
}
