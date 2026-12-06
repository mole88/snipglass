using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Snipglass.Interop;

namespace Snipglass.Views.Controls;

/// <summary>
/// Moves a window with the mouse, at most once per rendered frame.
/// </summary>
/// <remarks>
/// <see cref="Window.DragMove"/> lets the system move the window on every mouse message, while WPF
/// repaints the window contents later. A glass backdrop that follows the screen then lags one frame
/// behind and visibly jitters. Moving from <see cref="CompositionTarget.Rendering"/> keeps the move and
/// the matching repaint in the same frame.
/// </remarks>
internal sealed class SmoothWindowDrag
{
    private readonly Window _window;
    private readonly UIElement _handle;
    private readonly IntPtr _hwnd;
    private NativeMethods.POINT _cursorStart;
    private NativeMethods.POINT _lastCursor;
    private NativeMethods.RECT _windowStart;
    private bool _active;

    private SmoothWindowDrag(Window window, UIElement handle)
    {
        _window = window;
        _handle = handle;
        _hwnd = new WindowInteropHelper(window).Handle;
    }

    public event EventHandler? Moved;

    public static SmoothWindowDrag? Start(Window window, UIElement handle, EventHandler? moved = null)
    {
        var drag = new SmoothWindowDrag(window, handle);
        if (moved is not null)
        {
            drag.Moved += moved;
        }

        return drag.Begin() ? drag : null;
    }

    private bool Begin()
    {
        if (_hwnd == IntPtr.Zero ||
            !NativeMethods.GetCursorPos(out _cursorStart) ||
            !NativeMethods.GetWindowRect(_hwnd, out _windowStart) ||
            !_handle.CaptureMouse())
        {
            return false;
        }

        _lastCursor = _cursorStart;
        _active = true;
        _handle.MouseLeftButtonUp += OnMouseUp;
        _handle.LostMouseCapture += OnLostCapture;
        CompositionTarget.Rendering += OnRendering;
        return true;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (!_active)
        {
            return;
        }

        if (Mouse.LeftButton != MouseButtonState.Pressed)
        {
            End();
            return;
        }

        if (!NativeMethods.GetCursorPos(out var cursor) ||
            (cursor.X == _lastCursor.X && cursor.Y == _lastCursor.Y))
        {
            return;
        }

        _lastCursor = cursor;
        var x = _windowStart.Left + cursor.X - _cursorStart.X;
        var y = _windowStart.Top + cursor.Y - _cursorStart.Y;
        NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, x, y, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);

        // WM_MOVE has already been handled synchronously, so the window knows its new position here.
        Moved?.Invoke(_window, EventArgs.Empty);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e) => End();

    private void OnLostCapture(object sender, MouseEventArgs e) => End();

    private void End()
    {
        if (!_active)
        {
            return;
        }

        _active = false;
        CompositionTarget.Rendering -= OnRendering;
        _handle.MouseLeftButtonUp -= OnMouseUp;
        _handle.LostMouseCapture -= OnLostCapture;
        if (_handle.IsMouseCaptured)
        {
            _handle.ReleaseMouseCapture();
        }
    }
}
