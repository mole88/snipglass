using System.Windows;
using System.Windows.Media.Imaging;
using Snipglass.Interop;
using Snipglass.Models;
using Snipglass.Views;

namespace Snipglass.Services;

public sealed class CaptureSession : IDisposable
{
    private readonly List<OverlayWindow> _overlays = [];
    private readonly TaskCompletionSource<CapturedRegion?> _completion = new();
    private readonly ScreenCaptureService _capture = new();
    private CapturedRegion? _region;
    private bool _disposed;

    public Task<CapturedRegion?> Completion => _completion.Task;

    public void Start(bool fromTrayMenu)
    {
        try
        {
            if (fromTrayMenu)
            {
                Thread.Sleep(200);
            }

            NativeMethods.DwmFlush();

            var monitors = _capture.GetMonitors();
            if (monitors.Count == 0)
            {
                throw new InvalidOperationException("No monitors were found.");
            }

            var cursor = GetCursorPosition();
            var primary = monitors.FirstOrDefault(m => m.Contains((int)cursor.X, (int)cursor.Y)) ?? monitors[0];

            var snapshots = new List<(MonitorInfo Monitor, BitmapSource Snapshot)>(monitors.Count);
            foreach (var monitor in monitors)
            {
                snapshots.Add((monitor, _capture.CaptureMonitor(monitor)));
            }

            var allBounds = monitors.Select(m => m.Bounds).ToList();
            foreach (var (monitor, snapshot) in snapshots)
            {
                var overlay = new OverlayWindow(monitor, snapshot,
                    showHint: ReferenceEquals(monitor, primary),
                    windowBounds: OverlayBounds.Compute(monitor.Bounds, allBounds));
                overlay.SelectionCompleted += (_, rect) => OnSelectionCompleted(overlay, rect);
                overlay.SelectionCancelled += (_, _) => OnCancelled();
                _overlays.Add(overlay);
            }

            foreach (var overlay in _overlays)
            {
                overlay.ShowOnMonitor(ReferenceEquals(overlay.Monitor, primary));
            }
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    public static (int X, int Y) GetCursorPosition()
    {
        NativeMethods.GetCursorPos(out var pt);
        return (pt.X, pt.Y);
    }

    private void OnSelectionCompleted(OverlayWindow source, Int32Rect rect)
    {
        if (_completion.Task.IsCompleted)
        {
            return;
        }

        try
        {
            foreach (var overlay in _overlays)
            {
                overlay.IsInputFinished = true;
            }

            var snapshot = (BitmapSource)source.SnapshotImage.Source;
            var fragment = ScreenCaptureService.Crop(snapshot, rect);
            _region = new CapturedRegion(source.Monitor, rect, snapshot, fragment);
            _completion.TrySetResult(_region);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private void OnCancelled()
    {
        if (_completion.Task.IsCompleted)
        {
            return;
        }

        _completion.TrySetResult(null);
    }

    public void CloseOverlays()
    {
        foreach (var overlay in _overlays)
        {
            overlay.Close();
        }

        _overlays.Clear();
    }

    private void Fail(Exception ex)
    {
        Log.Error("Capture failed", ex);
        CloseOverlays();
        _completion.TrySetException(ex);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CloseOverlays();
        _capture.Dispose();
    }
}
