using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TextSnap.Models;

namespace TextSnap.Views.Controls;

public partial class HotkeyBox : UserControl
{
    private static readonly (HotkeyModifiers Flag, string Label)[] ModifierChips =
    [
        (HotkeyModifiers.Win, "Win"),
        (HotkeyModifiers.Control, "Ctrl"),
        (HotkeyModifiers.Alt, "Alt"),
        (HotkeyModifiers.Shift, "Shift")
    ];

    private Hotkey _hotkey = Hotkey.Default;
    private bool _isRecording;

    public HotkeyBox()
    {
        InitializeComponent();
        RenderChips();
        PreviewKeyDown += OnPreviewKeyDown;
        LostKeyboardFocus += (_, _) => StopRecording(cancel: true);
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

    private void OnClicked(object sender, MouseButtonEventArgs e)    {
        e.Handled = true;
        StartRecording();
    }

    public void StartRecording()
    {
        if (_isRecording)
        {
            return;
        }

        _isRecording = true;
        Focus();
        Keyboard.Focus(this);
        ChipsPanel.Visibility = Visibility.Collapsed;
        PromptText.Visibility = Visibility.Visible;
        PromptText.Text = "Нажмите сочетание…";
        RecordingStarted?.Invoke(this, EventArgs.Empty);
    }

    private void StopRecording(bool cancel)
    {
        if (!_isRecording)
        {
            return;
        }

        _isRecording = false;
        PromptText.Visibility = Visibility.Collapsed;
        ChipsPanel.Visibility = Visibility.Visible;
        RenderChips();
        if (cancel)
        {
            RecordingCancelled?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isRecording)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            StopRecording(cancel: true);
            return;
        }

        // Alt combos arrive as Key.System; PrintScreen surfaces on KeyUp (handled in OnPreviewKeyUp).
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System or Key.None)
        {
            e.Handled = true;
            UpdateChipsFromModifiers();
            return;
        }

        var modifiers = ReadModifiers();
        var candidate = new Hotkey(modifiers, key);
        if (!HotkeyFormatter.IsValid(candidate))
        {
            PromptText.Text = HotkeyFormatter.RequiresModifier(key)
                ? "Добавьте модификатор (Ctrl, Alt, Shift или Win)"
                : "Недопустимое сочетание";
            e.Handled = true;
            return;
        }

        e.Handled = true;
        Commit(candidate);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        if (_isRecording && e.Key == Key.Snapshot)
        {
            var candidate = new Hotkey(ReadModifiers(), Key.Snapshot);
            if (HotkeyFormatter.IsValid(candidate))
            {
                e.Handled = true;
                Commit(candidate);
            }
        }
    }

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
        if (current.HasFlag(ModifierKeys.Windows)) modifiers |= HotkeyModifiers.Win;
        return modifiers;
    }

    private void UpdateChipsFromModifiers()
    {
        var modifiers = ReadModifiers();
        ChipsPanel.Children.Clear();
        foreach (var (flag, label) in ModifierChips)
        {
            if (modifiers.HasFlag(flag))
            {
                ChipsPanel.Children.Add(CreateChip(label));
            }
        }
    }

    private void RenderChips()
    {
        ChipsPanel.Children.Clear();
        foreach (var (flag, label) in ModifierChips)
        {
            if (_hotkey.Modifiers.HasFlag(flag))
            {
                ChipsPanel.Children.Add(CreateChip(label));
            }
        }

        if (_hotkey.Key != Key.None)
        {
            ChipsPanel.Children.Add(CreateChip(HotkeyFormatter.FormatKey(_hotkey.Key)));
        }
    }

    private static Border CreateChip(string text)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 4, 0),
            Background = (Brush)Application.Current.Resources["ControlFillColorSecondaryBrush"],
            Child = new TextBlock
            {
                Text = text,
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"]
            }
        };
        return border;
    }
}
