using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TextSnap.Interop;
using TextSnap.Models;
using TextSnap.Resources;
using TextSnap.Services;
using TextSnap.ViewModels;

namespace TextSnap.Views;

public partial class ResultWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly IOcrService _ocr;
    private readonly ResultViewModel _vm;
    private readonly Int32Rect _selectionGlobal;
    private readonly Int32Rect _workArea;
    private bool _suppressLanguageChange;

    public ResultWindow(IOcrService ocr, ResultViewModel viewModel, Int32Rect selectionGlobal, Int32Rect workArea)
    {
        InitializeComponent();

        _ocr = ocr;
        _vm = viewModel;
        _selectionGlobal = selectionGlobal;
        _workArea = workArea;
        DataContext = _vm;

        PopulateLanguages();
        MergeButton.Background = _vm.MergeLines
            ? (Brush)FindResource("AccentFillColorDefaultBrush")
            : Brushes.Transparent;

        _vm.PropertyChanged += OnViewModelPropertyChanged;
        UpdateStatusFromText();

        SourceInitialized += (_, _) => ApplyPlacement();
        Loaded += OnLoaded;
        SizeChanged += (_, _) => ApplyPlacement();
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResultViewModel.Text))
        {
            UpdateStatusFromText();
        }
    }

    private void UpdateStatusFromText()
    {
        var text = _vm.Text ?? string.Empty;
        var lines = text.Length == 0 ? 0 : text.Replace("\r\n", "\n").Split('\n').Length;
        UpdateStatus(lines, text.Length);
    }

    public event EventHandler? CopyRequested;
    public event EventHandler? CaptureAgainRequested;
    public event EventHandler? CloseRequested;

    public ResultViewModel ViewModel => _vm;

    public void ShowWithAnimation()
    {
        Opacity = 0;
        Show();
        Activate();
        FocusEditorToEnd();
        if (SystemParameters.ClientAreaAnimation)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };
            BeginAnimation(OpacityProperty, fade);

            if (Content is FrameworkElement root)
            {
                var offset = new TranslateTransform(0, 6);
                root.RenderTransform = offset;
                offset.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
            }
        }
        else
        {
            Opacity = 1;
        }
    }

    public void CloseWithAnimation(Action? afterClose = null)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            afterClose?.Invoke();
            Close();
            return;
        }

        var fade = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(120));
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
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        TextEditor.MaxHeight = _workArea.Height * 0.5 / dpi.DpiScaleY;

        var physical = new Size(ActualWidth * dpi.DpiScaleX, Math.Max(ActualHeight, 1) * dpi.DpiScaleY);
        var placement = ResultPlacementCalculator.Place(_selectionGlobal, physical, _workArea);
        NativeMethods.SetWindowPos(handle, NativeMethods.HWND_TOPMOST, placement.X, placement.Y,
            0, 0, NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
    }

    private void PopulateLanguages()
    {
        _suppressLanguageChange = true;
        LanguageCombo.Items.Clear();

        var auto = new ComboBoxItem { Content = "Авто (язык ОС)", Tag = null };
        LanguageCombo.Items.Add(auto);

        foreach (var language in _ocr.GetAvailableLanguages())
        {
            LanguageCombo.Items.Add(new ComboBoxItem { Content = language.DisplayName, Tag = language.Tag });
        }

        ComboBoxItem? selected = auto;
        if (_vm.SelectedLanguageTag is not null)
        {
            selected = LanguageCombo.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(i => Equals(i.Tag, _vm.SelectedLanguageTag)) ?? auto;
        }

        LanguageCombo.SelectedItem = selected;
        _suppressLanguageChange = false;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguageChange || LanguageCombo.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        _vm.SelectedLanguageTag = item.Tag as string;
        LanguageChanged?.Invoke(this, _vm.SelectedLanguageTag ?? string.Empty);
    }

    public event EventHandler<string?>? LanguageChanged;

    public event EventHandler<bool>? MergeToggled;

    private void OnMergeToggled(object sender, RoutedEventArgs e) => SetMerge(!_vm.MergeLines);

    public void SetMerge(bool merge)
    {
        _vm.MergeLines = merge;
        MergeButton.Background = merge
            ? (Brush)FindResource("AccentFillColorDefaultBrush")
            : Brushes.Transparent;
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

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.ImeProcessed)
        {
            return;
        }

        var enter = e.Key is Key.Enter or Key.Return;
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        if (enter && ctrl)
        {
            e.Handled = true;
            CopyRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (enter && !ctrl)
        {
            if (_vm.EnterCopies && !shift)
            {
                e.Handled = true;
                CopyRequested?.Invoke(this, EventArgs.Empty);
            }
            else if (!_vm.EnterCopies && !shift)
            {
                // Enter inserts a newline by default when Enter does not copy.
            }
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnCloseClicked(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void OnCopyClicked(object sender, RoutedEventArgs e) => CopyRequested?.Invoke(this, EventArgs.Empty);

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
        CopyLabel.Text = Strings.Result_Copied;
        CopyHint.Visibility = Visibility.Collapsed;
    }

    public void UpdateStatus(int lines, int chars) => StatusText.Text = ResultStatus.Build(lines, chars);

    public void SelectLanguageByTag(string? tag)
    {
        _suppressLanguageChange = true;
        LanguageCombo.SelectedItem = LanguageCombo.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => Equals(i.Tag, tag)) ?? LanguageCombo.Items[0];
        _suppressLanguageChange = false;
    }
}
