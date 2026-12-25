using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Snipglass.Interop;
using Snipglass.Models;
using Snipglass.Resources;
using Snipglass.Services;
using Snipglass.Tray;
using Snipglass.ViewModels;
using Snipglass.Views;
using Snipglass.Views.Controls;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace Snipglass.Tests;

[Collection("Localization")]
public class UiSmokeTests
{
    private static readonly string[] RequiredGlassKeys =
    [
        "GlassTintBrush",
        "GlassFallbackBrush",
        "GlassSheenBrush",
        "GlassRimBrush",
        "GlassWindowTintBrush",
        "GlassCardBrush",
        "GlassCardRimBrush",
        "GlassTextPrimaryBrush",
        "GlassTextSecondaryBrush",
        "GlassAccentBrush",
        "GlassSuccessBrush",
        "GlassWarningBrush",
        "GlassDangerBrush",
        "GlassControlBrush",
        "GlassControlHoverBrush",
        "GlassControlPressedBrush",
        "GlassControlRimBrush",
        "GlassSeparatorBrush",
        "GlassSwitchOffBrush",
        "GlassSegmentSelectedBrush",
        "GlassButtonSheenBrush",
        "GlassTextShadowEffect",
        "GlassIconButton",
        "GlassIconToggle",
        "GlassAccentButton",
        "GlassPickerButton",
        "GlassSwitch",
        "GlassSegment",
        "GlassCard",
        "GlassSeparator",
        "GlassRowLabel"
    ];

    // WPF's Application belongs to one thread, so every UI test runs on the same STA dispatcher.
    private static readonly Lazy<System.Windows.Threading.Dispatcher> UiDispatcher = new(() =>
    {
        System.Windows.Threading.Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            EnsureApplication();
            ready.Set();
            System.Windows.Threading.Dispatcher.Run();
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return dispatcher!;
    });

    private static void RunOnSta(Action action) => UiDispatcher.Value.Invoke(action);

    private static void EnsureApplication()
    {
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (app.Resources.MergedDictionaries.Count == 0)
        {
            app.Resources.MergedDictionaries.Add(new ThemesDictionary());
            app.Resources.MergedDictionaries.Add(new ControlsDictionary());
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/Snipglass;component/Themes/Glass.xaml")
            });
        }
    }

    [Fact]
    public void Glass_palette_defines_every_key_in_both_themes()
    {
        RunOnSta(() =>
        {
            var resources = Application.Current.Resources;
            foreach (var dark in new[] { true, false })
            {
                ApplicationThemeManager.Apply(dark ? ApplicationTheme.Dark : ApplicationTheme.Light);
                GlassPalette.Apply(dark);
                var missing = RequiredGlassKeys.Where(k => resources[k] is null).ToList();
                Assert.Empty(missing);
            }
        });
    }

    [Fact]
    public void Windows_instantiate_and_lay_out_in_every_state()
    {
        RunOnSta(() =>
        {
            GlassPalette.Apply(false);
            var ocr = new StubOcrService();
            var work = new Int32Rect(0, 0, 1920, 1040);
            var backdrop = new GlassBackdrop(SolidBitmap(192, 108), new Int32Rect(0, 0, 1920, 1080));

            var hotkeyBox = new HotkeyBox();
            hotkeyBox.Measure(new Size(400, 100));
            Assert.True(hotkeyBox.DesiredSize.Height >= 32);
            hotkeyBox.ShowError("Занято");

            var settingsVm = new SettingsViewModel(new SettingsService(), ocr, new AutostartService());
            var hotkeys = new HotkeyService();
            using var theme = new ThemeService();
            var settingsWindow = new SettingsWindow(settingsVm, hotkeys, theme);
            Assert.NotNull(settingsWindow.Icon);
            var settingsContent = Assert.IsAssignableFrom<FrameworkElement>(settingsWindow.Content);
            settingsContent.Measure(new Size(settingsWindow.Width, 900));
            Assert.InRange(settingsContent.DesiredSize.Height, 250, 660);
            settingsWindow.Close();
            hotkeys.Dispose();

            var resultVm = new ResultViewModel { State = ResultState.Loading, Text = "Hello\r\nWorld", MergeLines = true };
            var resultWindow = new ResultWindow(ocr, resultVm, new Int32Rect(100, 100, 300, 150), work);
            var resultContent = Assert.IsAssignableFrom<FrameworkElement>(resultWindow.Content);
            foreach (var state in new[] { ResultState.Loading, ResultState.NotFound, ResultState.Error, ResultState.Text })
            {
                resultVm.State = state;
                resultContent.Measure(new Size(resultWindow.Width, 800));
                Assert.True(resultContent.DesiredSize.Height > 80);
            }

            resultWindow.ShowCopiedState();
            resultWindow.Close();

            foreach (var kind in new[] { ToastKind.Success, ToastKind.Warning, ToastKind.Error })
            {
                var toast = new ToastWindow("Скопировано", "Пример текста", kind, backdrop);
                var toastContent = Assert.IsAssignableFrom<FrameworkElement>(toast.Content);
                toastContent.Measure(new Size(500, 200));
                Assert.True(toastContent.DesiredSize.Width > 0 && toastContent.DesiredSize.Height > 0);
                toast.Close();
            }
        });
    }

    [Fact]
    public void Theme_switch_keeps_main_window_transparent()
    {
        RunOnSta(() =>
        {
            var window = new Window
            {
                AllowsTransparency = true,
                WindowStyle = WindowStyle.None,
                Background = Brushes.Transparent,
                Width = 100,
                Height = 100,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };
            var previousMain = Application.Current.MainWindow;
            window.Show();
            Application.Current.MainWindow = window;
            try
            {
                var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                var source = System.Windows.Interop.HwndSource.FromHwnd(hwnd);
                Assert.NotNull(source?.CompositionTarget);

                using var theme = new ThemeService();
                theme.Apply(AppThemeMode.Dark);
                Assert.Same(Brushes.Transparent, window.Background);
                Assert.Equal(Colors.Transparent, source!.CompositionTarget!.BackgroundColor);

                theme.Apply(AppThemeMode.Light);
                Assert.Same(Brushes.Transparent, window.Background);
                Assert.Equal(Colors.Transparent, source.CompositionTarget.BackgroundColor);

                theme.Apply(AppThemeMode.Dark);
                Assert.Same(Brushes.Transparent, window.Background);
                Assert.Equal(Colors.Transparent, source.CompositionTarget.BackgroundColor);
            }
            finally
            {
                Application.Current.MainWindow = previousMain;
                window.Close();
            }
        });
    }

    [Fact]
    public void Moving_a_glass_window_updates_reflections_synchronously_without_rebuilding_the_tint()
    {
        RunOnSta(() =>
        {
            GlassPalette.Apply(false);
            var glass = new GlassSurface { CornerRadius = 24 };
            var window = new Window
            {
                Content = glass, WindowStyle = WindowStyle.None, AllowsTransparency = true,
                ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false,
                Width = 320, Height = 120, Left = -10000, Top = -10000
            };
            var backdrop = new GlassBackdrop(SolidBitmap(192, 108), new Int32Rect(-11000, -11000, 3000, 3000));
            glass.Backdrop = backdrop;
            try
            {
                window.Show();
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Loaded);
                var edge = Assert.Single(glass.Children.OfType<GlassEdge>());
                var mask = glass.Tint.OpacityMask;
                var before = RenderEdge(edge);
                var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                Assert.True(NativeMethods.GetWindowRect(hwnd, out var bounds));
                Assert.True(NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, bounds.Left + 210, bounds.Top + 85, 0, 0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE));

                // No dispatcher pump or delay between WM_MOVE and sampling the new lighting.
                Assert.False(before.SequenceEqual(RenderEdge(edge)));
                Assert.Same(mask, glass.Tint.OpacityMask);
                Assert.Same(backdrop, glass.Backdrop);
            }
            finally
            {
                window.Close();
            }
        });

        static byte[] RenderEdge(GlassEdge edge)
        {
            var bitmap = new RenderTargetBitmap(320, 120, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(edge);
            var pixels = new byte[320 * 120 * 4];
            bitmap.CopyPixels(pixels, 320 * 4, 0);
            return pixels;
        }
    }

    [Fact]
    public void Live_patch_updates_both_textures_at_the_original_screen_position()
    {
        RunOnSta(() =>
        {
            var detail = new WriteableBitmap(16, 8, 96, 96, PixelFormats.Bgra32, null);
            var frost = new WriteableBitmap(8, 4, 96, 96, PixelFormats.Bgra32, null);
            var patch = new GlassPatch(12, 12);
            Array.Fill(patch.Pixels, 0x00FF0000);
            Assert.True(patch.Prepare(false));
            Assert.False(patch.Prepare(false));
            Assert.True(patch.Prepare(true));
            patch.Upload(detail, frost, 12, 6);

            var pixel = new byte[4];
            foreach (var (texture, x, y) in new[] { (detail, 4, 2), (frost, 2, 1) })
            {
                texture.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
                Assert.Equal(new byte[] { 0, 0, 255, 255 }, pixel);
                texture.CopyPixels(new Int32Rect(x - 1, y, 1, 1), pixel, 4, 0);
                Assert.Equal(0, pixel[3]);
            }
        });
    }

    [Theory]
    [InlineData(-3100, -400)]
    [InlineData(-110, 30)]
    [InlineData(1760, 960)]
    public void Capture_patch_stays_aligned_on_a_virtual_desktop(int left, int top)
    {
        var desktop = new Int32Rect(-2560, -225, 4480, 1440);
        var area = DesktopGlass.CaptureArea(new Rect(left, top, 550, 688), desktop);
        Assert.InRange(area.X, desktop.X, desktop.X + desktop.Width - area.Width);
        Assert.InRange(area.Y, desktop.Y, desktop.Y + desktop.Height - area.Height);
        Assert.Equal(0, (area.X - desktop.X) % 6);
        Assert.Equal(0, (area.Y - desktop.Y) % 6);
        Assert.Equal(0, area.Width % 6);
        Assert.Equal(0, area.Height % 6);
    }

    [Fact]
    public void Lens_bends_a_stripe_near_the_edge_and_tracks_screen_position()
    {
        RunOnSta(() =>
        {
            const int width = 240, height = 100;
            var pixels = new int[width * height];
            for (var y = 0; y < height; y++)
            {
                Array.Fill(pixels, 0xFFFF00, y * width + 13, 18);
            }

            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
            var bounds = new Int32Rect(-240, 100, width, height);
            var lens = new GlassRefraction();
            lens.SetSource(new GlassBackdrop(image, image, bounds));
            lens.SetShape(new Size(140, height), 26);
            var panel = new Rectangle { Fill = Brushes.White, Effect = lens };
            panel.Measure(new Size(140, height));
            panel.Arrange(new Rect(0, 0, 140, height));

            byte RedAt(int offset, int x)
            {
                lens.SetScreen(new Rect(bounds.X + offset, bounds.Y, 140, height), bounds);
                var frame = new RenderTargetBitmap(140, height, 96, 96, PixelFormats.Pbgra32);
                frame.Render(panel);
                var pixel = new byte[4];
                frame.CopyPixels(new Int32Rect(x, 50, 1, 1), pixel, 4, 0);
                return pixel[2];
            }

            // x=3 is black in the source. Refraction brings the yellow stripe
            // into this pixel, but the centre remains undistorted.
            Assert.True(RedAt(0, 3) > 200);
            Assert.True(RedAt(0, 70) < 10);
            Assert.True(RedAt(60, 3) < 10);
        });
    }

    [Fact]
    public void Glass_clip_tracks_the_current_layout_when_the_result_grows_and_shrinks()
    {
        RunOnSta(() =>
        {
            var glass = new GlassSurface { CornerRadius = 26 };
            var root = new Grid { Children = { glass } };
            glass.Backdrop = new GlassBackdrop(SolidBitmap(420, 400), new Int32Rect(0, 0, 420, 400));
            foreach (var height in new[] { 108, 208, 142 })
            {
                var size = new Size(420, height);
                root.Measure(size);
                root.Arrange(new Rect(size));
                root.UpdateLayout();
                var clip = Assert.IsType<RectangleGeometry>(glass.Clip);
                Assert.Equal(new Rect(size), clip.Rect);
                Assert.True(clip.FillContains(new Point(210, height - 2)));
                Assert.False(clip.FillContains(new Point(2, height - 2)));
                Assert.False(clip.FillContains(new Point(210, height + 1)));
            }
        });
    }

    [Fact]
    public void Transparency_changes_tint_brushes_live()
    {
        RunOnSta(() =>
        {
            var resources = Application.Current.Resources;
            var ocr = new StubOcrService();
            var resultVm = new ResultViewModel { State = ResultState.Text, Text = "Hello" };
            var resultWindow = new ResultWindow(ocr, resultVm, new Int32Rect(0, 0, 200, 100), new Int32Rect(0, 0, 1920, 1040));
            var windowTint = Assert.IsType<GlassSurface>(resultWindow.Content).Tint;
            try
            {
                foreach (var dark in new[] { false, true })
                {
                    GlassPalette.Apply(dark);

                    GlassPalette.SetTransparency(0);
                    var opaqueWin = ((SolidColorBrush)resources["GlassWindowTintBrush"]).Color.A;
                    var opaqueSurf = ((SolidColorBrush)resources["GlassTintBrush"]).Color.A;
                    var opaqueResultBorder = ((SolidColorBrush)windowTint.Background).Color.A;

                    GlassPalette.SetTransparency(1);
                    var clearWin = ((SolidColorBrush)resources["GlassWindowTintBrush"]).Color.A;
                    var clearSurf = ((SolidColorBrush)resources["GlassTintBrush"]).Color.A;
                    var clearResultBorder = ((SolidColorBrush)windowTint.Background).Color.A;

                    Assert.True(clearWin < opaqueWin);
                    Assert.True(clearSurf < opaqueSurf);
                    Assert.Equal(opaqueSurf, opaqueResultBorder);
                    Assert.Equal(clearSurf, clearResultBorder);
                }
            }
            finally
            {
                resultWindow.Close();
                GlassPalette.SetTransparency(GlassPalette.DefaultTransparency);
            }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Tint_alpha_decreases_as_transparency_grows(bool dark)
    {
        var previous = GlassPalette.TintAlphas(dark, 0);
        for (var t = 0.1; t <= 1.0001; t += 0.1)
        {
            var current = GlassPalette.TintAlphas(dark, t);
            Assert.True(current.Surface < previous.Surface);
            Assert.True(current.Window < previous.Window);
            Assert.True(current.Card <= previous.Card);
            Assert.InRange(current.Window, 0.05, 1);
            previous = current;
        }
    }

    [Fact]
    public void Overlay_dim_layer_always_covers_the_whole_window()
    {
        RunOnSta(() =>
        {
            var snapshot = SolidBitmap(1920, 1080);
            var monitor = new MonitorInfo(IntPtr.Zero, "DISPLAY1", new Int32Rect(0, 0, 1920, 1080),
                new Int32Rect(0, 0, 1920, 1040), 96, 96);
            var overlay = new OverlayWindow(monitor, snapshot, showHint: true);
            Assert.True(overlay.AllowsTransparency);
            var hintGlass = Assert.IsType<GlassSurface>(overlay.FindName("HintGlass"));
            Assert.NotNull(hintGlass.Backdrop);
            var root = Assert.IsAssignableFrom<FrameworkElement>(overlay.Content);

            // Lay out at two different sizes: the dim layer must follow without any code updating it.
            foreach (var size in new[] { new Size(800, 600), new Size(1920, 1080) })
            {
                root.Measure(size);
                root.Arrange(new Rect(size));
                var dim = Assert.IsType<Rectangle>(overlay.FindName("DimRect"));
                Assert.Equal(size, dim.RenderSize);
                Assert.Null(dim.Clip);
            }

            overlay.Close();
        });
    }

    [Fact]
    public void Glass_backdrop_downscales_and_keeps_screen_mapping()
    {
        RunOnSta(() =>
        {
            var bounds = new Int32Rect(-1920, 0, 3840, 2160);
            var backdrop = GlassBackdrop.FromSnapshot(SolidBitmap(3840, 2160), bounds, maxWidth: 960);

            Assert.Equal(960, backdrop.Image.PixelWidth);
            Assert.Equal(540, backdrop.Image.PixelHeight);
            Assert.Equal(bounds, backdrop.ScreenBounds);
            Assert.Equal(0.25, backdrop.ScaleX, 3);
            Assert.True(backdrop.Image.IsFrozen);

            // Pre-blurred copy: about a sixth of the screen width, frozen, same screen mapping.
            var blurred = backdrop.Blurred;
            Assert.Equal(640, blurred.PixelWidth);
            Assert.True(blurred.IsFrozen);
            Assert.Same(blurred, backdrop.Blurred);

            var mapped = backdrop.ToImageRect(new Rect(-1920, 0, 1920, 1080), blurred);
            Assert.Equal(0, mapped.X, 3);
            Assert.Equal(320, mapped.Width, 3);
        });
    }

    [Fact]
    public void Tray_icon_and_app_icon_load_from_embedded_resource()
    {
        using var trayIcon = TrayIconFactory.Create(false);
        Assert.True(trayIcon.Width > 0 && trayIcon.Height > 0);

        RunOnSta(() =>
        {
            var appIcon = TrayIconFactory.CreateAppIcon();
            Assert.NotNull(appIcon);
            Assert.True(appIcon.Width > 0 && appIcon.Height > 0);
        });
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    [InlineData("pt")]
    [InlineData("zh-Hans")]
    [InlineData("ja")]
    [InlineData("ko")]
    public void Windows_lay_out_cleanly_in_every_ui_language(string uiLanguage)
    {
        RunOnSta(() =>
        {
            var prevStringsCulture = Strings.Culture;
            var prevThreadCulture = Thread.CurrentThread.CurrentUICulture;
            var prevDefaultCulture = CultureInfo.DefaultThreadCurrentUICulture;

            try
            {
                LocalizationService.Apply(uiLanguage);
                GlassPalette.Apply(false);
                var ocr = new StubOcrService();
                var work = new Int32Rect(0, 0, 1920, 1040);

                var settingsVm = new SettingsViewModel(new SettingsService(), ocr, new AutostartService());
                var hotkeys = new HotkeyService();
                using var theme = new ThemeService();
                var settingsWindow = new SettingsWindow(settingsVm, hotkeys, theme);
                var settingsContent = Assert.IsAssignableFrom<FrameworkElement>(settingsWindow.Content);
                settingsContent.Measure(new Size(settingsWindow.Width, 900));
                Assert.InRange(settingsContent.DesiredSize.Width, 250, settingsWindow.Width + 1);
                Assert.InRange(settingsContent.DesiredSize.Height, 250, 680);
                settingsWindow.Close();
                hotkeys.Dispose();

                var resultVm = new ResultViewModel { State = ResultState.Text, Text = "Sample text" };
                var resultWindow = new ResultWindow(ocr, resultVm, new Int32Rect(100, 100, 300, 150), work);
                var resultContent = Assert.IsAssignableFrom<FrameworkElement>(resultWindow.Content);
                resultContent.Measure(new Size(resultWindow.Width, 800));
                Assert.InRange(resultContent.DesiredSize.Width, 150, resultWindow.Width + 1);
                Assert.InRange(resultContent.DesiredSize.Height, 80, 400);
                resultWindow.Close();
            }
            finally
            {
                Strings.Culture = prevStringsCulture;
                Thread.CurrentThread.CurrentUICulture = prevThreadCulture;
                CultureInfo.DefaultThreadCurrentUICulture = prevDefaultCulture;
            }
        });
    }

    private static BitmapSource SolidBitmap(int width, int height)
    {
        var stride = width * 4;
        var pixels = new byte[stride * height];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 0xC0;
            pixels[i + 1] = 0x80;
            pixels[i + 2] = 0x40;
            pixels[i + 3] = 0xFF;
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        bitmap.Freeze();
        return bitmap;
    }

    private sealed class StubOcrService : IOcrService
    {
        public IReadOnlyList<OcrLanguage> GetAvailableLanguages() =>
            [new OcrLanguage("en-US", "English (United States)"), new OcrLanguage("ru-RU", "Русский (Россия)")];

        public Task<OcrOutcome> RecognizeAsync(BitmapSource fragment, string? languageTag, CancellationToken cancellationToken) =>
            Task.FromResult(OcrOutcome.FromLines([], string.Empty));
    }
}
