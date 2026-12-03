using System.Windows.Media.Imaging;
using TextSnap.Models;

namespace TextSnap.Services;

public sealed record OcrLanguage(string Tag, string DisplayName);

public interface IOcrService
{
    IReadOnlyList<OcrLanguage> GetAvailableLanguages();

    // languageTag == null means "auto" (user profile languages).
    Task<OcrOutcome> RecognizeAsync(BitmapSource fragment, string? languageTag, CancellationToken cancellationToken);
}
