using System.IO;
using System.Windows;
using Snipglass.Models;

namespace Snipglass.Services;

public static class DebugFragmentSaver
{
    public static string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "Snipglass");

    public static string? Save(CapturedRegion region, bool enabled)
    {
        if (!enabled)
        {
            return null;
        }

        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var path = Path.Combine(DirectoryPath,
                $"fragment_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{region.Fragment.PixelWidth}x{region.Fragment.PixelHeight}.png");
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(region.Fragment));
            using var stream = File.Create(path);
            encoder.Save(stream);
            return path;
        }
        catch (Exception ex)
        {
            Log.Error("Failed to save debug fragment", ex);
            return null;
        }
    }
}
