using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Snipglass.Models;
using Snipglass.Resources;
using Snipglass.Services;

namespace Snipglass.Views.Controls;

public partial class HotkeyBox : UserControl
{
    private static readonly (HotkeyModifiers Flag, string Label)[] ModifierChips =
    [
        (HotkeyModifiers.Win, "Win"),
        (HotkeyModifiers.Control, "Ctrl"),
        (HotkeyModifiers.Alt, "Alt"),
        (HotkeyModifiers.Shift, "Shift")
    ];

    private readonly DispatcherTimer _errorTimer;
    private readonly HotkeyRecorderState _recorder = new();
    private Hotkey _hotkey = Hotkey.Default;
    private HotkeyKeyboardHook? _keyboardHook;
    private Window? _hostWindow;
    private bool _isRecording;
    private bool _showingError;

    public HotkeyBox()
    {
        InitializeComponent();

        _errorTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
        _errorTimer.Tick += (_, _) => ClearError();

        RenderChips();
        UpdateVisualState();
        PreviewKeyDown += OnPreviewKeyDown;
        LostKeyboardFocus += (_, _) => StopRecording(cancel: true);
        Unloaded += (_, _) => StopRecording(cancel: true);
        MouseEnter += (_, _) => UpdateVisualState();
        MouseLeave += (_, _) => UpdateVisualState();
    }

    public event EventHandler<Hotkey>? HotkeyChanged;
    public event EventHandler? RecordingStarted;
    public event EventHandler? RecordingCancelled;

    public Hotkey Hotkey
    {
        get => _hotkey;
        set
        {
            _hotkey = value;
            RenderChips();
        }
    }

    /// <summary>Briefly shows a short error in place of the keys.</summary>
    public void ShowError(string message)
    {
        _showingError = true;
        ChipsPanel.Visibility = Visibility.Collapsed;
        PromptText.Visibility = Visibility.Visible;
        PromptText.Text = message;
        UpdateVisualState();
        _errorTimer.Stop();
        _errorTimer.Start();
    }

    private void ClearError()
    {
        _errorTimer.Stop();
        if (!_showingError)
        {
            return;
        }

        _showingError = false;
        if (!_isRecording)
        {
            PromptText.Visibility = Visibility.Collapsed;
            ChipsPanel.Visibility = Visibility.Visible;
        }

        UpdateVisualState();
    }

    private void OnClicked(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        StartRecording();
    }

    public void StartRecording()
    {
        if (_isRecording)
        {
            return;
        }

        ClearError();
        _isRecording = true;
        _hostWindow = Window.GetWindow(this);
        if (_hostWindow is not null)
        {
            _hostWindow.Deactivated += OnHostWindowDeactivatedOrClosed;
            _hostWindow.Closed += OnHostWindowDeactivatedOrClosed;
        }

        _recorder.Start();
        var hook = new HotkeyKeyboardHook(OnHookKeyEvent);
        if (hook.TryStart())
        {
            _keyboardHook = hook;
        }
        else
        {
            hook.Dispose();
        }

        Focus();
        Keyboard.Focus(this);
        ShowPrompt(Strings.Hotkey_Prompt);
        UpdateVisualState();
        RecordingStarted?.Invoke(this, EventArgs.Empty);
    }

    private void StopRecording(bool cancel)
    {
        if (!_isRecording)
        {
            return;
        }

        _isRecording = false;
        ReleaseHook();
        PromptText.Visibility = Visibility.Collapsed;
        ChipsPanel.Visibility = Visibility.Visible;
        RenderChips();
        UpdateVisualState();
        if (cancel)
        {
            RecordingCancelled?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnHostWindowDeactivatedOrClosed(object? sender, EventArgs e) =>
        StopRecording(cancel: true);

    private void ReleaseHook()
    {
        if (_hostWindow is not null)
        {
            _hostWindow.Deactivated -= OnHostWindowDeactivatedOrClosed;
            _hostWindow.Closed -= OnHostWindowDeactivatedOrClosed;
            _hostWindow = null;
        }

        _keyboardHook?.Dispose();
        _keyboardHook = null;
        _recorder.Stop();
    }

    private bool OnHookKeyEvent(int vkCode, bool isKeyDown)
    {
        var outcome = isKeyDown ? _recorder.OnKeyDown(vkCode) : _recorder.OnKeyUp(vkCode);
        switch (outcome.Action)
        {
            case HotkeyRecordAction.UpdateModifiers:
                Dispatcher.BeginInvoke(() =>
                {
                    if (_isRecording)
                    {
                        UpdateChipsFromModifiers(outcome.Modifiers);
                    }
                });
                break;
            case HotkeyRecordAction.Cancel:
                Dispatcher.BeginInvoke(() => StopRecording(cancel: true));
                break;
            case HotkeyRecordAction.Reject:
                Dispatcher.BeginInvoke(() =>
                {
                    if (_isRecording)
                    {
                        ShowPrompt(HotkeyFormatter.RequiresModifier(outcome.RejectedKey)
                            ? Strings.Hotkey_NeedModifier
                            : Strings.Hotkey_Invalid);
                    }
                });
                break;
            case HotkeyRecordAction.Commit:
                Dispatcher.BeginInvoke(() =>
                {
                    if (_isRecording)
                    {
                        Commit(outcome.Hotkey);
                    }
                });
                break;
        }

        return outcome.Swallow;
    }

    private void ShowPrompt(string text)
    {
        ChipsPanel.Visibility = Visibility.Collapsed;
        PromptText.Visibility = Visibility.Visible;
        PromptText.Text = text;
    }

    private void UpdateVisualState()
    {
        if (_showingError)
        {
            Root.SetResourceReference(Border.BorderBrushProperty, "GlassDangerBrush");
            Root.Background = System.Windows.Media.Brushes.Transparent;
            PromptText.SetResourceReference(TextBlock.ForegroundProperty, "GlassDangerBrush");
            return;
        }

        if (_isRecording)
        {
            Root.SetResourceReference(Border.BorderBrushProperty, "GlassAccentBrush");
            Root.Background = System.Windows.Media.Brushes.Transparent;
            PromptText.SetResourceReference(TextBlock.ForegroundProperty, "GlassAccentBrush");
            return;
        }

        Root.BorderBrush = System.Windows.Media.Brushes.Transparent;
        if (IsMouseOver)
        {
            Root.SetResourceReference(Border.BackgroundProperty, "GlassControlBrush");
        }
        else
        {
            Root.Background = System.Windows.Media.Brushes.Transparent;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isRecording)
        {
            if (e.Key is Key.Enter or Key.Return or Key.Space)
            {
                e.Handled = true;
                StartRecording();
            }

            return;
        }

        if (_keyboardHook is not null)
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            StopRecording(cancel: true);
            return;
        }

        // Alt combos arrive as Key.System; PrintScreen surfaces on KeyUp (handled in OnPreviewKeyUp).
        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key
        };
        if (IsModifierKey(key) || key is Key.System or Key.None)
        {
            e.Handled = true;
            UpdateChipsFromModifiers();
            return;
        }

        var candidate = new Hotkey(ReadModifiers(), key);
        e.Handled = true;
        if (!HotkeyFormatter.IsValid(candidate))
        {
            ShowPrompt(HotkeyFormatter.RequiresModifier(key) ? Strings.Hotkey_NeedModifier : Strings.Hotkey_Invalid);
            return;
        }

        Commit(candidate);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        if (!_isRecording || _keyboardHook is not null)
        {
            return;
        }

        if (e.Key == Key.Snapshot)
        {
            var candidate = new Hotkey(ReadModifiers(), Key.Snapshot);
            if (HotkeyFormatter.IsValid(candidate))
            {
                e.Handled = true;
                Commit(candidate);
                return;
            }
        }

        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key
        };
        if (IsModifierKey(key) || key == Key.System)
        {
            UpdateChipsFromModifiers();
        }
    }

    private static bool IsModifierKey(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private void Commit(Hotkey candidate)
    {
        _hotkey = candidate;
        StopRecording(cancel: false);
        HotkeyChanged?.Invoke(this, candidate);
    }

    private static HotkeyModifiers ReadModifiers()
    {
        var modifiers = HotkeyModifiers.None;
        var current = Keyboard.Modifiers;
        if (current.HasFlag(ModifierKeys.Control)) modifiers |= HotkeyModifiers.Control;
        if (current.HasFlag(ModifierKeys.Alt)) modifiers |= HotkeyModifiers.Alt;
        if (current.HasFlag(ModifierKeys.Shift)) modifiers |= HotkeyModifiers.Shift;
        if (current.HasFlag(ModifierKeys.Windows) ||
            Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin))
        {
            modifiers |= HotkeyModifiers.Win;
        }

        return modifiers;
    }

    private void UpdateChipsFromModifiers() => UpdateChipsFromModifiers(ReadModifiers());

    private void UpdateChipsFromModifiers(HotkeyModifiers modifiers)
    {
        var labels = GetModifierLabels(modifiers);
        if (labels.Count == 0)
        {
            ShowPrompt(Strings.Hotkey_Prompt);
            return;
        }

        labels.Add("…");
        BuildChips(labels);
        ChipsPanel.Visibility = Visibility.Visible;
        PromptText.Visibility = Visibility.Collapsed;
    }

    private void RenderChips()
    {
        var labels = GetModifierLabels(_hotkey.Modifiers);
        if (_hotkey.Key != Key.None)
        {
            labels.Add(HotkeyFormatter.FormatKey(_hotkey.Key));
        }

        BuildChips(labels);
    }

    private static List<string> GetModifierLabels(HotkeyModifiers modifiers)
    {
        var labels = new List<string>(5);
        foreach (var (flag, label) in ModifierChips)
        {
            if (modifiers.HasFlag(flag))
            {
                labels.Add(label);
            }
        }

        return labels;
    }

    private void BuildChips(IReadOnlyList<string> labels)
    {
        ChipsPanel.Children.Clear();
        for (var i = 0; i < labels.Count; i++)
        {
            ChipsPanel.Children.Add(CreateChip(labels[i], i > 0));
        }
    }

    private static Border CreateChip(string text, bool spaced)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        label.SetResourceReference(TextBlock.ForegroundProperty,
            text == "…" ? "GlassTextSecondaryBrush" : "GlassTextPrimaryBrush");
        label.SetResourceReference(EffectProperty, "GlassTextShadowEffect");

        var chip = new Border
        {
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(spaced ? 4 : 0, 0, 0, 0),
            BorderThickness = new Thickness(1),
            Child = label
        };
        chip.SetResourceReference(Border.BackgroundProperty, "GlassControlBrush");
        chip.SetResourceReference(Border.BorderBrushProperty, "GlassControlRimBrush");
        return chip;
    }
}
