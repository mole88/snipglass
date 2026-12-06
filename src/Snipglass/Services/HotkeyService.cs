using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Snipglass.Interop;
using Snipglass.Models;
using Snipglass.Services;

namespace Snipglass.Services;

public sealed class HotkeyService : IDisposable
{
    private const int HotkeyId = 0x5453;

    private HwndSource? _source;
    private Hotkey? _registered;
    private bool _disposed;

    public event EventHandler? HotkeyPressed;

    public Hotkey? RegisteredHotkey => _registered;

    public bool TryRegister(Hotkey hotkey)
    {
        EnsureMessageWindow();

        if (_registered is { } current)
        {
            UnregisterInternal();
            if (TryRegisterCore(hotkey))
            {
                return true;
            }

            TryRegisterCore(current);
            return false;
        }

        return TryRegisterCore(hotkey);
    }

    public void Unregister()
    {
        if (_registered is not null)
        {
            UnregisterInternal();
        }
    }

    private bool TryRegisterCore(Hotkey hotkey)
    {
        var mods = ToNativeModifiers(hotkey.Modifiers) | NativeMethods.MOD_NOREPEAT;
        var vk = (uint)KeyInterop.VirtualKeyFromKey(hotkey.Key);
        if (!NativeMethods.RegisterHotKey(_source!.Handle, HotkeyId, mods, vk))
        {
            Log.Error($"RegisterHotKey failed for {hotkey} (win32={Marshal.GetLastWin32Error()}).");
            return false;
        }

        _registered = hotkey;
        return true;
    }

    private void UnregisterInternal()
    {
        NativeMethods.UnregisterHotKey(_source!.Handle, HotkeyId);
        _registered = null;
    }

    private void EnsureMessageWindow()
    {
        if (_source is not null)
        {
            return;
        }

        _source = new HwndSource(new HwndSourceParameters("Snipglass.HotkeyWindow")
        {
            ParentWindow = NativeMethods.HWND_MESSAGE,
            Width = 0,
            Height = 0,
            WindowStyle = 0
        });
        _source.AddHook(WndProcHook);
    }

    private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }

        return IntPtr.Zero;
    }

    public static uint ToNativeModifiers(HotkeyModifiers modifiers)
    {
        uint result = 0;
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) result |= NativeMethods.MOD_ALT;
        if (modifiers.HasFlag(HotkeyModifiers.Control)) result |= NativeMethods.MOD_CONTROL;
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) result |= NativeMethods.MOD_SHIFT;
        if (modifiers.HasFlag(HotkeyModifiers.Win)) result |= NativeMethods.MOD_WIN;
        return result;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_registered is not null)
        {
            UnregisterInternal();
        }

        _source?.RemoveHook(WndProcHook);
        _source?.Dispose();
        _source = null;
    }
}
