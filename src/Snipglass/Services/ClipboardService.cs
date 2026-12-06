using System.Runtime.InteropServices;
using System.Windows;

namespace Snipglass.Services;

public static class ClipboardService
{
    private const int ClipbrdECantOpen = unchecked((int)0x800401D0);
    private const int RetryCount = 10;
    private const int RetryDelayMs = 50;

    public static bool TrySetText(string text)
    {
        for (var attempt = 0; attempt < RetryCount; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(text, copy: true);
                return true;
            }
            catch (COMException ex) when (ex.HResult == ClipbrdECantOpen)
            {
                Thread.Sleep(RetryDelayMs);
            }
            catch (Exception ex)
            {
                Log.Error("Clipboard write failed", ex);
                return false;
            }
        }

        return false;
    }
}
