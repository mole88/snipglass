using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using Snipglass.Services;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var path = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine("tests", "assets", "ocr_ru.png"));
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(path, UriKind.Absolute);
        image.EndInit();
        image.Freeze();

        using var ocr = new LocalOcrService();
        foreach (var tag in new[] { null, LocalOcrService.RuEnTag, LocalOcrService.LatinTag, LocalOcrService.CjkTag, LocalOcrService.KoreanTag })
        {
            var outcome = ocr.RecognizeAsync(image, tag, default).GetAwaiter().GetResult();
            Console.WriteLine($"===== engine={(tag ?? "auto")} ok={outcome.IsSuccess} lines={outcome.Lines.Count} =====");
            Console.WriteLine(outcome.IsSuccess ? outcome.Text : outcome.ErrorMessage);
            Console.WriteLine();
        }
    }
}
