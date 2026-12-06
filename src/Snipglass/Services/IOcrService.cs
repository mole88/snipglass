using System.Windows.Media.Imaging;
using Snipglass.Models;

namespace Snipglass.Services;

public sealed record OcrLanguage(string Tag, string DisplayName, string? ShortLabel = null);

public interface IOcrService
{
    IReadOnlyList<OcrLanguage> GetAvailableLanguages();

    // languageTag == null means "auto" (user profile languages).
    Task<OcrOutcome> RecognizeAsync(BitmapSource fragment, string? languageTag, CancellationToken cancellationToken);
}
