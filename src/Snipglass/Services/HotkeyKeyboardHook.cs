using System.Runtime.InteropServices;
using Snipglass.Interop;

namespace Snipglass.Services;

/// <summary>Temporarily intercepts system-wide key events while recording a hotkey.</summary>
internal sealed class HotkeyKeyboardHook : IDisposable
{
    private readonly Func<int, bool, bool> _onKeyEvent;
    // Keep the delegate alive in a field so the GC cannot collect it while the native hook is installed.
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private IntPtr _hookHandle;
    private bool _disposed;

    public HotkeyKeyboardHook(Func<int, bool, bool> onKeyEvent)
    {
        ArgumentNullException.ThrowIfNull(onKeyEvent);
        _onKeyEvent = onKeyEvent;
        _proc = HookCallback;
    }

    public bool TryStart()
    {
        if (_disposed)
        {
            return false;
        }

        if (_hookHandle != IntPtr.Zero)
        {
            return true;
        }

        var moduleHandle = NativeMethods.GetModuleHandle(null);
        _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, moduleHandle, 0);
        if (_hookHandle == IntPtr.Zero)
        {
            Log.Error($"SetWindowsHookEx(WH_KEYBOARD_LL) failed (win32={Marshal.GetLastWin32Error()}).");
            return false;
        }

        return true;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_disposed)
        {
            var msg = wParam.ToInt32();
            bool? isDown = msg switch
            {
                NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN => true,
                NativeMethods.WM_KEYUP or NativeMethods.WM_SYSKEYUP => false,
                _ => null
            };

            if (isDown is { } down)
            {
                try
                {
                    var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                    if (_onKeyEvent((int)info.vkCode, down))
                    {
                        return (IntPtr)1;
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("Hotkey keyboard hook callback failed", ex);
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }
}
