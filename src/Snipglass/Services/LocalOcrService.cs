// src/Snipglass/Services/LocalOcrService.cs
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.ML.OnnxRuntime;
using RapidOcrNet;
using SkiaSharp;
using Snipglass.Models;
using Snipglass.Resources;
using Windows.System.UserProfile;

namespace Snipglass.Services;

public readonly record struct DetectedTextBlock(string Text, Rect Bounds, IReadOnlyList<OcrWord> Words);

public sealed class LocalOcrService : IOcrService, IDisposable
{
    public const string RuEnTag = "ru+en";
    public const string LatinTag = "latin";
    public const string EnTag = LatinTag;
    public const string CjkTag = "cjk";
    public const string KoreanTag = "ko";

    private const int MaxCachedEngines = 2;
    private const int UpscaleMaxWidth = 800;
    private const int UpscaleMaxHeight = 600;
    private const double SameRowOverlapRatio = 0.5;
    private const double CjkJoinGapHeightFactor = 0.6;
    private const double ColumnGapHeightFactor = 3.0;

    private static readonly string[] CyrillicLangPrefixes = ["ru", "uk", "be", "bg", "sr", "mk", "kk"];
    private static readonly string[] LatinLangPrefixes =
    [
        "en", "de", "fr", "es", "pt", "it", "pl", "tr", "nl", "cs", "sk", "hu",
        "sv", "da", "no", "nb", "nn", "fi", "is", "hr", "bs", "sl", "lt", "et",
        "ca", "id", "ms"
    ];
    private static readonly string[] CjkLangPrefixes = ["zh", "ja"];
    private static readonly string[] KoreanLangPrefixes = ["ko"];

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly WindowsOcrService _windowsFallback = new();
    private readonly Dictionary<LocalEngineKind, RapidOcr> _engines = new();
    private readonly LinkedList<LocalEngineKind> _engineLru = new();

    private bool _disposed;

    public static string? NormalizeLanguageTag(string? languageTag)
    {
        if (string.IsNullOrWhiteSpace(languageTag))
        {
            return null;
        }

        var trimmed = languageTag.Trim();
        if (trimmed.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (StartsWithLang(trimmed, "sr-Latn") || StartsWithLang(trimmed, "sr_Latn"))
        {
            return LatinTag;
        }

        if (trimmed.Equals(RuEnTag, StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("cyrillic", StringComparison.OrdinalIgnoreCase) ||
            MatchesAnyPrefix(trimmed, CyrillicLangPrefixes))
        {
            return RuEnTag;
        }

        if (trimmed.Equals(LatinTag, StringComparison.OrdinalIgnoreCase) ||
            MatchesAnyPrefix(trimmed, LatinLangPrefixes))
        {
            return LatinTag;
        }

        if (trimmed.Equals(CjkTag, StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("ch", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("chinese", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("japanese", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("jp", StringComparison.OrdinalIgnoreCase) ||
            MatchesAnyPrefix(trimmed, CjkLangPrefixes))
        {
            return CjkTag;
        }

        if (trimmed.Equals(KoreanTag, StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("korean", StringComparison.OrdinalIgnoreCase) ||
            MatchesAnyPrefix(trimmed, KoreanLangPrefixes))
        {
            return KoreanTag;
        }

        return trimmed;
    }

    public static bool IsBuiltInTag(string? tag) =>
        tag is RuEnTag or LatinTag or CjkTag or KoreanTag;

    public static string ResolveAutoTag(IEnumerable<string>? preferredLanguages = null)
    {
        var candidates = preferredLanguages ?? GetSystemLanguageCandidates();
        foreach (var rawLang in candidates)
        {
            if (string.IsNullOrWhiteSpace(rawLang))
            {
                continue;
            }

            var trimmed = rawLang.Trim();
            if (StartsWithLang(trimmed, "en"))
            {
                continue;
            }

            var normalized = NormalizeLanguageTag(trimmed);
            if (IsBuiltInTag(normalized))
            {
                return normalized!;
            }
        }

        return LatinTag;
    }

    public static string GetDisplayName(string builtInTag) => builtInTag switch
    {
        RuEnTag => Strings.Ocr_LangRuEn,
        LatinTag => Strings.Ocr_LangLatin,
        CjkTag => Strings.Ocr_LangCjk,
        KoreanTag => Strings.Ocr_LangKorean,
        _ => builtInTag
    };

    public static string GetAutoDisplayName() =>
        Strings.AutoLanguageFull(GetDisplayName(ResolveAutoTag()));

    public void StartBackgroundWarmup(string? preferredLanguageTag = null)
    {
        var effectiveTag = NormalizeLanguageTag(preferredLanguageTag) ?? ResolveAutoTag();
        if (!TryMapBuiltInKind(effectiveTag, out var kind))
        {
            return;
        }

        var token = _disposeCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await _gate.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    var engine = GetOrCreateEngine(kind);
                    using var warmupBmp = new SKBitmap(32, 32, SKColorType.Bgra8888, SKAlphaType.Opaque);
                    warmupBmp.Erase(SKColors.White);
                    var opts = RapidOcrOptions.Default with { DoAngle = false, Padding = 8, ImgResize = 64 };
                    _ = engine.Detect(warmupBmp, opts);
                }
                finally
                {
                    _gate.Release();
                }
            }
            catch (OperationCanceledException)
            {
                // Shutting down during warmup.
            }
            catch (Exception ex)
            {
                Log.Error("OCR background warmup failed", ex);
            }
        }, token);
    }

    public IReadOnlyList<OcrLanguage> GetAvailableLanguages()
    {
        var list = new List<OcrLanguage>
        {
            new(RuEnTag, Strings.Ocr_LangRuEn, "RU+EN"),
            new(LatinTag, Strings.Ocr_LangLatin, "LATIN"),
            new(CjkTag, Strings.Ocr_LangCjk, "ZH/JA"),
            new(KoreanTag, Strings.Ocr_LangKorean, "KO")
        };

        try
        {
            foreach (var extra in _windowsFallback.GetAvailableLanguages())
            {
                if (IsBuiltInTag(NormalizeLanguageTag(extra.Tag)))
                {
                    continue;
                }

                list.Add(extra);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Failed to query supplementary Windows OCR languages", ex);
        }

        return list;
    }

    public async Task<OcrOutcome> RecognizeAsync(BitmapSource fragment, string? languageTag,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (fragment.PixelWidth < 2 || fragment.PixelHeight < 2)
        {
            return OcrOutcome.FromLines([], string.Empty);
        }

        var normalizedTag = NormalizeLanguageTag(languageTag);
        var effectiveTag = normalizedTag ?? ResolveAutoTag();
        if (!TryMapBuiltInKind(effectiveTag, out var engineKind))
        {
            return await _windowsFallback.RecognizeAsync(fragment, effectiveTag, cancellationToken)
                .ConfigureAwait(true);
        }

        try
        {
            var raw = ExtractOpaqueBgra(fragment);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeCts.Token);
            var token = linkedCts.Token;

            var lines = await Task.Run(
                () => RunInferenceAsync(raw, engineKind, token),
                token).ConfigureAwait(true);

            var text = TextFormatter.AsOnScreen(lines);
            return OcrOutcome.FromLines(lines, text);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Error("Local PP-OCRv5 recognition failed", ex);
            return OcrOutcome.Failure(Strings.Ocr_Failed);
        }
    }

    private async Task<IReadOnlyList<OcrLine>> RunInferenceAsync(RawBgraImage raw, LocalEngineKind engineKind,
        CancellationToken cancellationToken)
    {
        using var sourceBitmap = CreateSkBitmap(raw);

        var scale = raw.Width < UpscaleMaxWidth && raw.Height < UpscaleMaxHeight ? 2 : 1;
        SKBitmap? upscaled = null;
        try
        {
            var evalBitmap = sourceBitmap;
            if (scale > 1)
            {
                upscaled = sourceBitmap.Resize(
                    new SKImageInfo(raw.Width * scale, raw.Height * scale, SKColorType.Bgra8888, SKAlphaType.Opaque),
                    new SKSamplingOptions(SKCubicResampler.Mitchell));
                if (upscaled is not null)
                {
                    evalBitmap = upscaled;
                }
                else
                {
                    scale = 1;
                }
            }

            var maxSide = Math.Max(evalBitmap.Width, evalBitmap.Height);
            var imgResize = Math.Clamp(Math.Max(1024, AlignUp32(maxSide)), 1024, 1600);
            var options = RapidOcrOptions.Default with
            {
                DoAngle = false,
                Padding = 50,
                ImgResize = imgResize,
                ReturnWordBox = true
            };

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            OcrResult result;
            try
            {
                var engine = GetOrCreateEngine(engineKind);
                result = await engine.DetectAsync(evalBitmap, options, progress: null, cancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                _gate.Release();
            }

            return MapResult(result, invScale: 1.0 / scale, normalizeHomoglyphs: engineKind == LocalEngineKind.Cyrillic);
        }
        finally
        {
            upscaled?.Dispose();
        }
    }

    private RapidOcr GetOrCreateEngine(LocalEngineKind kind)
    {
        if (_engines.TryGetValue(kind, out var existing))
        {
            _engineLru.Remove(kind);
            _engineLru.AddFirst(kind);
            return existing;
        }

        if (_engines.Count >= MaxCachedEngines && _engineLru.Last is { } oldest)
        {
            var oldestKind = oldest.Value;
            _engineLru.RemoveLast();
            if (_engines.Remove(oldestKind, out var evicted))
            {
                evicted.Dispose();
            }
        }

        var paths = OcrModelStore.EnsureModels();
        var (recPath, dictPath) = kind switch
        {
            LocalEngineKind.Cyrillic => (paths.CyrillicRecModelPath, paths.CyrillicDictPath),
            LocalEngineKind.Latin => (paths.LatinRecModelPath, paths.LatinDictPath),
            LocalEngineKind.Cjk => (paths.CjkRecModelPath, paths.CjkDictPath),
            LocalEngineKind.Korean => (paths.KoreanRecModelPath, paths.KoreanDictPath),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        using var sessionOptions = CreateSessionOptions();
        var engine = new RapidOcr();
        try
        {
            engine.InitModels(
                detPath: paths.DetModelPath,
                clsPath: paths.ClsModelPath,
                recPath: recPath,
                keysPath: dictPath,
                sessionOptions);
        }
        catch
        {
            engine.Dispose();
            throw;
        }

        _engines[kind] = engine;
        _engineLru.AddFirst(kind);
        return engine;
    }

    private static bool TryMapBuiltInKind(string tag, out LocalEngineKind kind)
    {
        switch (tag)
        {
            case RuEnTag:
                kind = LocalEngineKind.Cyrillic;
                return true;
            case LatinTag:
                kind = LocalEngineKind.Latin;
                return true;
            case CjkTag:
                kind = LocalEngineKind.Cjk;
                return true;
            case KoreanTag:
                kind = LocalEngineKind.Korean;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    private static IEnumerable<string> GetSystemLanguageCandidates()
    {
        var list = new List<string>();
        try
        {
            list.AddRange(GlobalizationPreferences.Languages);
        }
        catch
        {
            // Ignore WinRT profile access errors in restricted hosts.
        }

        list.Add(CultureInfo.CurrentUICulture.Name);
        list.Add(CultureInfo.CurrentCulture.Name);
        return list;
    }

    private static bool MatchesAnyPrefix(string tag, IReadOnlyList<string> prefixes)
    {
        for (var i = 0; i < prefixes.Count; i++)
        {
            if (StartsWithLang(tag, prefixes[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static SessionOptions CreateSessionOptions()
    {
        var physicalThreads = Math.Clamp(Environment.ProcessorCount / 2, 2, 6);
        return new SessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            IntraOpNumThreads = physicalThreads,
            InterOpNumThreads = 1,
            EnableCpuMemArena = true,
            EnableMemoryPattern = true
        };
    }

    private static IReadOnlyList<OcrLine> MapResult(OcrResult result, double invScale, bool normalizeHomoglyphs)
    {
        if (result.TextBlocks is not { Length: > 0 })
        {
            return [];
        }

        var blocks = new List<DetectedTextBlock>(result.TextBlocks.Length);
        foreach (var block in result.TextBlocks)
        {
            if (string.IsNullOrWhiteSpace(block.Text) || block.BoxPoints is not { Length: >= 4 })
            {
                continue;
            }

            var text = block.Text.Trim();
            if (normalizeHomoglyphs)
            {
                text = NormalizeHomoglyphs(text);
            }

            var rect = ToRect(block.BoxPoints, invScale);
            var words = new List<OcrWord>();

            if (block.WordResults is { Length: > 0 })
            {
                foreach (var word in block.WordResults)
                {
                    if (string.IsNullOrWhiteSpace(word.Text) || word.BoxPoints is not { Length: >= 4 })
                    {
                        continue;
                    }

                    var wordText = word.Text.Trim();
                    if (normalizeHomoglyphs)
                    {
                        wordText = NormalizeHomoglyphs(wordText);
                    }

                    words.Add(new OcrWord(wordText, ToRect(word.BoxPoints, invScale)));
                }
            }

            if (words.Count == 0)
            {
                words.Add(new OcrWord(text, rect));
            }

            blocks.Add(new DetectedTextBlock(text, rect, words));
        }

        return BuildLines(blocks);
    }

    public static IReadOnlyList<OcrLine> BuildLines(IReadOnlyList<DetectedTextBlock> blocks)
    {
        if (blocks.Count == 0)
        {
            return [];
        }

        var sortedByY = blocks
            .Where(b => !string.IsNullOrWhiteSpace(b.Text))
            .OrderBy(b => b.Bounds.Top + b.Bounds.Height * 0.5)
            .ThenBy(b => b.Bounds.Left)
            .ToList();

        if (sortedByY.Count == 0)
        {
            return [];
        }

        var rows = new List<List<DetectedTextBlock>>();
        var currentRow = new List<DetectedTextBlock> { sortedByY[0] };
        var rowTop = sortedByY[0].Bounds.Top;
        var rowBottom = sortedByY[0].Bounds.Bottom;
        rows.Add(currentRow);

        for (var i = 1; i < sortedByY.Count; i++)
        {
            var candidate = sortedByY[i];
            var overlapTop = Math.Max(rowTop, candidate.Bounds.Top);
            var overlapBottom = Math.Min(rowBottom, candidate.Bounds.Bottom);
            var overlap = Math.Max(0, overlapBottom - overlapTop);
            var minHeight = Math.Max(1.0, Math.Min(rowBottom - rowTop, candidate.Bounds.Height));

            if (overlap >= minHeight * SameRowOverlapRatio)
            {
                currentRow.Add(candidate);
                rowTop = Math.Min(rowTop, candidate.Bounds.Top);
                rowBottom = Math.Max(rowBottom, candidate.Bounds.Bottom);
            }
            else
            {
                currentRow = [candidate];
                rowTop = candidate.Bounds.Top;
                rowBottom = candidate.Bounds.Bottom;
                rows.Add(currentRow);
            }
        }

        var lines = new List<OcrLine>(rows.Count);
        foreach (var row in rows)
        {
            row.Sort(static (a, b) => a.Bounds.Left.CompareTo(b.Bounds.Left));
            if (row.Count == 1)
            {
                lines.Add(new OcrLine(row[0].Text, row[0].Words));
                continue;
            }

            var textBuilder = new StringBuilder(row[0].Text);
            var mergedWords = new List<OcrWord>(row.Sum(r => r.Words.Count));
            mergedWords.AddRange(row[0].Words);

            for (var i = 1; i < row.Count; i++)
            {
                var prev = row[i - 1];
                var curr = row[i];
                var gap = curr.Bounds.Left - prev.Bounds.Right;
                var refHeight = Math.Max(1.0, Math.Min(prev.Bounds.Height, curr.Bounds.Height));
                if (gap > refHeight * ColumnGapHeightFactor)
                {
                    textBuilder.Append('\t');
                }
                else if (gap > refHeight * CjkJoinGapHeightFactor ||
                         !TextFormatter.IsCjkNoSpaceChar(prev.Text[^1]) ||
                         !TextFormatter.IsCjkNoSpaceChar(curr.Text[0]))
                {
                    textBuilder.Append(' ');
                }

                textBuilder.Append(curr.Text);
                mergedWords.AddRange(curr.Words);
            }

            lines.Add(new OcrLine(textBuilder.ToString(), mergedWords));
        }

        return lines;
    }

    private static Rect ToRect(SKPointI[] points, double invScale)
    {
        int minX = points[0].X, maxX = points[0].X;
        int minY = points[0].Y, maxY = points[0].Y;
        for (var i = 1; i < points.Length; i++)
        {
            if (points[i].X < minX) minX = points[i].X;
            if (points[i].X > maxX) maxX = points[i].X;
            if (points[i].Y < minY) minY = points[i].Y;
            if (points[i].Y > maxY) maxY = points[i].Y;
        }

        var x = minX * invScale;
        var y = minY * invScale;
        var w = Math.Max(1.0, (maxX - minX) * invScale);
        var h = Math.Max(1.0, (maxY - minY) * invScale);
        return new Rect(x, y, w, h);
    }

    private static RawBgraImage ExtractOpaqueBgra(BitmapSource source)
    {
        BitmapSource bgra = source.Format == PixelFormats.Bgra32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);

        var width = bgra.PixelWidth;
        var height = bgra.PixelHeight;
        var stride = width * 4;
        var pixels = new byte[stride * height];
        bgra.CopyPixels(pixels, stride, 0);

        for (var i = 3; i < pixels.Length; i += 4)
        {
            pixels[i] = 0xFF;
        }

        return new RawBgraImage(pixels, width, height);
    }

    private static SKBitmap CreateSkBitmap(RawBgraImage raw)
    {
        var bitmap = new SKBitmap(raw.Width, raw.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        Marshal.Copy(raw.Pixels, 0, bitmap.GetPixels(), raw.Pixels.Length);
        return bitmap;
    }

    private static int AlignUp32(int value) => ((value + 31) / 32) * 32;

    private static bool StartsWithLang(string tag, string prefix) =>
        tag.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
        tag.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase) ||
        tag.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Fixes visually identical Cyrillic/Latin homoglyph substitutions inside words
    /// (e.g. Latin 'e'/'c' inside Russian "тecты" or Cyrillic 'е' inside English "Rеlease").
    /// </summary>
    public static string NormalizeHomoglyphs(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var chars = text.ToCharArray();
        var runs = new List<(int Start, int Length, ScriptKind Script)>();

        var idx = 0;
        while (idx < chars.Length)
        {
            if (!char.IsLetter(chars[idx]))
            {
                idx++;
                continue;
            }

            var start = idx;
            while (idx < chars.Length && char.IsLetter(chars[idx]))
            {
                idx++;
            }

            var len = idx - start;
            var script = NormalizeLetterRun(chars, start, len);
            runs.Add((start, len, script));
        }

        // Single-letter prepositions/articles ("с моей", "а фон", "introduces a unified")
        for (var r = 0; r < runs.Count; r++)
        {
            var (start, len, _) = runs[r];
            if (len != 1)
            {
                continue;
            }

            var neighborScript = NeighborScript(runs, r);
            if (neighborScript == ScriptKind.Cyrillic && TryLatinToCyrillic(chars[start], out var cyr))
            {
                chars[start] = cyr;
            }
            else if (neighborScript == ScriptKind.Latin && TryCyrillicToLatin(chars[start], out var lat))
            {
                chars[start] = lat;
            }
        }

        return new string(chars);
    }

    private static ScriptKind NormalizeLetterRun(char[] chars, int start, int length)
    {
        int cyrCount = 0, latCount = 0;
        bool hasUnambiguousCyr = false, hasUnambiguousLat = false;

        for (var i = start; i < start + length; i++)
        {
            var c = chars[i];
            if (IsCyrillicLetter(c))
            {
                cyrCount++;
                if (!TryCyrillicToLatin(c, out _))
                {
                    hasUnambiguousCyr = true;
                }
            }
            else if (IsAsciiLatinLetter(c))
            {
                latCount++;
                if (!TryLatinToCyrillic(c, out _))
                {
                    hasUnambiguousLat = true;
                }
            }
        }

        if (cyrCount > 0 && latCount > 0)
        {
            if (!hasUnambiguousLat && (hasUnambiguousCyr || cyrCount >= latCount))
            {
                for (var i = start; i < start + length; i++)
                {
                    if (TryLatinToCyrillic(chars[i], out var mapped))
                    {
                        chars[i] = mapped;
                    }
                }

                return ScriptKind.Cyrillic;
            }

            if (!hasUnambiguousCyr && (hasUnambiguousLat || latCount > cyrCount))
            {
                for (var i = start; i < start + length; i++)
                {
                    if (TryCyrillicToLatin(chars[i], out var mapped))
                    {
                        chars[i] = mapped;
                    }
                }

                return ScriptKind.Latin;
            }
        }

        if (cyrCount > 0 && latCount == 0)
        {
            return ScriptKind.Cyrillic;
        }

        if (latCount > 0 && cyrCount == 0)
        {
            return ScriptKind.Latin;
        }

        return ScriptKind.MixedOrOther;
    }

    private static ScriptKind NeighborScript(List<(int Start, int Length, ScriptKind Script)> runs, int index)
    {
        var right = index + 1 < runs.Count && runs[index + 1].Length > 1
            ? runs[index + 1].Script
            : ScriptKind.MixedOrOther;
        var left = index > 0 && runs[index - 1].Length > 1
            ? runs[index - 1].Script
            : ScriptKind.MixedOrOther;

        if (right is ScriptKind.Cyrillic or ScriptKind.Latin && (left == ScriptKind.MixedOrOther || left == right))
        {
            return right;
        }

        if (left is ScriptKind.Cyrillic or ScriptKind.Latin && right == ScriptKind.MixedOrOther)
        {
            return left;
        }

        return right == ScriptKind.Cyrillic ? ScriptKind.Cyrillic : ScriptKind.MixedOrOther;
    }

    private static bool IsCyrillicLetter(char c) => c is >= '\u0400' and <= '\u04FF';

    private static bool IsAsciiLatinLetter(char c) => c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');

    private static bool TryLatinToCyrillic(char c, out char mapped)
    {
        mapped = c switch
        {
            'a' => 'а',
            'c' => 'с',
            'e' => 'е',
            'o' => 'о',
            'p' => 'р',
            'x' => 'х',
            'y' => 'у',
            'A' => 'А',
            'B' => 'В',
            'C' => 'С',
            'E' => 'Е',
            'H' => 'Н',
            'K' => 'К',
            'M' => 'М',
            'O' => 'О',
            'P' => 'Р',
            'T' => 'Т',
            'X' => 'Х',
            _ => '\0'
        };
        return mapped != '\0';
    }

    private static bool TryCyrillicToLatin(char c, out char mapped)
    {
        mapped = c switch
        {
            'а' => 'a',
            'с' => 'c',
            'е' => 'e',
            'і' => 'i',
            'о' => 'o',
            'р' => 'p',
            'х' => 'x',
            'у' => 'y',
            'А' => 'A',
            'В' => 'B',
            'С' => 'C',
            'Е' => 'E',
            'Н' => 'H',
            'І' => 'I',
            'К' => 'K',
            'М' => 'M',
            'О' => 'O',
            'Р' => 'P',
            'Т' => 'T',
            'Х' => 'X',
            _ => '\0'
        };
        return mapped != '\0';
    }

    private enum LocalEngineKind
    {
        Cyrillic,
        Latin,
        Cjk,
        Korean
    }

    private enum ScriptKind
    {
        MixedOrOther,
        Cyrillic,
        Latin
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _disposeCts.Cancel();

        _gate.Wait();
        try
        {
            foreach (var engine in _engines.Values)
            {
                engine.Dispose();
            }

            _engines.Clear();
            _engineLru.Clear();
        }
        finally
        {
            _gate.Release();
        }

        _disposeCts.Dispose();
        _gate.Dispose();
    }

    private readonly record struct RawBgraImage(byte[] Pixels, int Width, int Height);
}
