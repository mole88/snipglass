using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Snipglass.Interop;

namespace Snipglass.Views.Controls;

/// <summary>Commit the HWND position and the corresponding glass lighting in the same WPF frame.</summary>
internal sealed class SmoothWindowDrag(Window window, UIElement handle, Action? onFirstMove)
{
    private readonly IntPtr _hwnd = new WindowInteropHelper(window).Handle;
    private NativeMethods.POINT _cursorStart;
    private NativeMethods.POINT _lastCursor;
    private NativeMethods.RECT _windowStart;
    private bool _framePending;

    public static bool Start(Window window, UIElement handle, MouseButtonEventArgs e, Action? onFirstMove = null) =>
        new SmoothWindowDrag(window, handle, onFirstMove).Begin(e);

    private bool Begin(MouseButtonEventArgs e)
    {
        if (_hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out _windowStart))
        {
            return false;
        }

        // The system cursor can already be at the end of a quick drag when the
        // dispatcher handles the press. Anchor to the actual mouse-down event.
        var start = handle.PointToScreen(e.GetPosition(handle));
        _cursorStart = new NativeMethods.POINT { X = (int)Math.Round(start.X), Y = (int)Math.Round(start.Y) };
        if (!handle.CaptureMouse())
        {
            return false;
        }

        _lastCursor = _cursorStart;
        handle.MouseMove += OnMouseMove;
        handle.MouseLeftButtonUp += OnMouseUp;
        handle.LostMouseCapture += OnLostCapture;
        window.Closed += OnClosed;
        return true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            End();
        }
        else if (!_framePending)
        {
            _framePending = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        CompositionTarget.Rendering -= OnRendering;
        _framePending = false;
        MoveToCursor();
    }

    private void MoveToCursor()
    {
        if (!NativeMethods.GetCursorPos(out var cursor) ||
            (cursor.X == _lastCursor.X && cursor.Y == _lastCursor.Y))
        {
            return;
        }

        _lastCursor = cursor;
        // A monitor crossing can trigger synchronous DPI/placement callbacks inside SetWindowPos.
        onFirstMove?.Invoke();
        onFirstMove = null;
        var x = _windowStart.Left + cursor.X - _cursorStart.X;
        var y = _windowStart.Top + cursor.Y - _cursorStart.Y;
        NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, x, y, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        // A short drag can end before the next Rendering callback.
        MoveToCursor();
        End();
    }

    private void OnLostCapture(object sender, MouseEventArgs e) => End();

    private void OnClosed(object? sender, EventArgs e) => End();

    private void End()
    {
        CompositionTarget.Rendering -= OnRendering;
        handle.MouseMove -= OnMouseMove;
        handle.MouseLeftButtonUp -= OnMouseUp;
        handle.LostMouseCapture -= OnLostCapture;
        window.Closed -= OnClosed;
        if (handle.IsMouseCaptured)
        {
            handle.ReleaseMouseCapture();
        }
    }
}
