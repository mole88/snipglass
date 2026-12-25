using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Snipglass.Interop;
using Snipglass.Models;

namespace Snipglass.Services;

/// <summary>Desktop textures stay in physical screen space, independent of the window's DPI.</summary>
internal sealed class DesktopGlass : IDisposable
{
    private const int Padding = 144;

    // The magnification controls share a single native message queue. They must be
    // created, filtered, read and destroyed on the same thread that initialized them.
    private static readonly Lazy<Dispatcher> Worker = new(() =>
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            ready.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        }) { IsBackground = true, Name = "Snipglass.Glass" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    });

    private readonly WriteableBitmap _detail;
    private readonly WriteableBitmap _frost;
    private readonly IntPtr _hwnd;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private BackgroundCapture? _reader;
    private GlassPatch? _patch;
    private Rect _viewport = Rect.Empty;
    private Int32Rect _previous;
    private bool _closed;
    private bool _pending;
    private Rect _requested = Rect.Empty;

    private DesktopGlass(Window window, GlassBackdrop initial)
    {
        _hwnd = new WindowInteropHelper(window).Handle;
        _timer.Tick += (_, _) => Refresh();
        _detail = new WriteableBitmap(initial.Image);
        _frost = new WriteableBitmap(initial.Blurred);
        Backdrop = new GlassBackdrop(_detail, _frost, initial.ScreenBounds);
    }

    public GlassBackdrop Backdrop { get; }

    public static DesktopGlass? TryCreate(Window window, CapturedRegion? capture)
    {
        try
        {
            using var screen = new ScreenCaptureService();
            var monitors = screen.GetMonitors();
            var left = monitors.Min(m => m.Bounds.X);
            var top = monitors.Min(m => m.Bounds.Y);
            var width = monitors.Max(m => m.Bounds.X + m.Bounds.Width) - left;
            var height = monitors.Max(m => m.Bounds.Y + m.Bounds.Height) - top;
            var bounds = new Int32Rect(left, top, width, height);
            // Seed before Show. The shader can pan across the entire desktop immediately,
            // including across monitor boundaries, without waiting for a capture.
            if ((long)width * height > 64_000_000)
            {
                return null;
            }

            var snapshot = capture?.Monitor.Bounds == bounds ? capture.Snapshot : screen.CaptureBounds(bounds);
            const int scale = GlassPatch.DetailScale;
            return new DesktopGlass(window, GlassBackdrop.FromSnapshot(snapshot, bounds, (width + scale - 1) / scale));
        }
        catch (Exception ex)
        {
            Log.Error("Unable to initialize the glass background", ex);
            return null;
        }
    }

    public void SetViewport(Rect rect)
    {
        if (_closed || _viewport == rect)
        {
            return;
        }

        _viewport = rect;
        // Pan freely inside the prefetched border. Request another screen patch
        // before the edge becomes visible, even during continuous rendering.
        if (!_pending && !_requested.IsEmpty && (_requested.Size != rect.Size ||
            Math.Abs(_requested.X - rect.X) >= Padding / 2 || Math.Abs(_requested.Y - rect.Y) >= Padding / 2))
        {
            Refresh();
        }
        else if (!_pending && !_timer.IsEnabled)
        {
            _timer.Interval = TimeSpan.Zero;
            _timer.Start();
        }
    }

    // Round outwards to keep both textures on the same pixel grid. The extra
    // border supplies blur samples and room to pan between background frames.
    internal static Int32Rect CaptureArea(Rect viewport, Int32Rect desktop)
    {
        const int block = GlassBackdrop.BlurDownscale;
        static (int Start, int Length) Range(double start, double size, int origin, int extent)
        {
            var length = Math.Min(extent / block, (int)Math.Ceiling((size + 2 * Padding) / block)) * block;
            var offset = (int)Math.Floor((start - origin + (size - length) / 2) / block);
            return (origin + Math.Clamp(offset, 0, (extent - length) / block) * block, length);
        }

        var (x, w) = Range(viewport.X, viewport.Width, desktop.X, desktop.Width);
        var (y, h) = Range(viewport.Y, viewport.Height, desktop.Y, desktop.Height);
        return new Int32Rect(x, y, w, h);
    }

    private async void Refresh()
    {
        _timer.Stop();
        if (_closed || _pending)
        {
            return;
        }

        _pending = true;
        try
        {
            var desktop = Backdrop.ScreenBounds;
            _requested = _viewport;
            var area = CaptureArea(_requested, desktop);
            // Only one patch in flight. Its screen origin remains valid if a drag
            // has moved the glass elsewhere by the time the read completes.
            var changed = await Worker.Value.InvokeAsync(() => ReadPatch(area));
            if (_closed)
            {
                return;
            }

            if (changed)
            {
                _patch!.Upload(_detail, _frost, area.X - desktop.X, area.Y - desktop.Y);
            }

            // Screen coordinates are updated synchronously on every move, even
            // while this independent refresh of changing desktop content backs off.
            _timer.Interval = TimeSpan.FromMilliseconds(_requested != _viewport ? 8 :
                changed ? 20 : Math.Min(160, _timer.Interval.TotalMilliseconds + 40));
            _timer.Start();
        }
        catch (Exception ex)
        {
            Log.Error("Live glass unavailable. Keeping the last desktop textures.", ex);
            Dispose();
        }
        finally
        {
            _pending = false;
        }
    }

    private bool ReadPatch(Int32Rect area)
    {
        _reader ??= new BackgroundCapture(_hwnd);
        if (_patch is null || area.Width != _previous.Width || area.Height != _previous.Height)
        {
            _patch = new GlassPatch(area.Width, area.Height);
        }

        if (!_reader.Read(area, _patch.Pixels))
        {
            throw new InvalidOperationException("The capture control did not return a background frame.");
        }

        var changed = _patch.Prepare(area != _previous);
        _previous = area;
        return changed;
    }

    public void Dispose()
    {
        if (!_closed)
        {
            _closed = true;
            _timer.Stop();
            if (Worker.IsValueCreated)
            {
                Worker.Value.InvokeAsync(() => _reader?.Dispose());
            }
        }
    }
}
