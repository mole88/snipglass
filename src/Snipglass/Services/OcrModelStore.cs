// src/Snipglass/Services/OcrModelStore.cs
using System.IO;
using System.Reflection;

namespace Snipglass.Services;

public sealed record OcrModelPaths(
    string DetModelPath,
    string ClsModelPath,
    string CyrillicRecModelPath,
    string CyrillicDictPath,
    string LatinRecModelPath,
    string LatinDictPath,
    string CjkRecModelPath,
    string CjkDictPath,
    string KoreanRecModelPath,
    string KoreanDictPath);

public static class OcrModelStore
{
    public const string DetModelFile = "ch_PP-OCRv5_mobile_det.onnx";
    public const string ClsModelFile = "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx";
    public const string CyrillicRecModelFile = "cyrillic_PP-OCRv5_rec_mobile.onnx";
    public const string CyrillicDictFile = "ppocrv5_cyrillic_dict.txt";
    public const string LatinRecModelFile = "latin_PP-OCRv5_rec_mobile_infer.onnx";
    public const string LatinDictFile = "ppocrv5_latin_dict.txt";
    public const string CjkRecModelFile = "ch_PP-OCRv5_rec_mobile.onnx";
    public const string CjkDictFile = "ppocrv5_dict.txt";
    public const string KoreanRecModelFile = "korean_PP-OCRv5_rec_mobile.onnx";
    public const string KoreanDictFile = "ppocrv5_korean_dict.txt";

    private static readonly string[] RequiredFiles =
    [
        DetModelFile,
        ClsModelFile,
        CyrillicRecModelFile,
        CyrillicDictFile,
        LatinRecModelFile,
        LatinDictFile,
        CjkRecModelFile,
        CjkDictFile,
        KoreanRecModelFile,
        KoreanDictFile
    ];

    private static readonly object Sync = new();
    private static OcrModelPaths? _cached;

    public static OcrModelPaths EnsureModels()
    {
        if (_cached is { } existing && AllPresent(existing))
        {
            return existing;
        }

        lock (Sync)
        {
            if (_cached is { } doubleChecked && AllPresent(doubleChecked))
            {
                return doubleChecked;
            }

            var bundledDir = Path.Combine(AppContext.BaseDirectory, "models", "v5");
            if (HasAllFiles(bundledDir))
            {
                _cached = BuildPaths(bundledDir);
                return _cached;
            }

            var cacheDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Snipglass", "models", "v5");
            Directory.CreateDirectory(cacheDir);

            var assembly = typeof(OcrModelStore).Assembly;
            foreach (var fileName in RequiredFiles)
            {
                var targetPath = Path.Combine(cacheDir, fileName);
                var bundledFile = Path.Combine(bundledDir, fileName);

                if (IsValidFile(targetPath))
                {
                    continue;
                }

                if (IsValidFile(bundledFile))
                {
                    CopyAtomically(bundledFile, targetPath);
                    continue;
                }

                ExtractEmbedded(assembly, fileName, targetPath);
            }

            _cached = BuildPaths(cacheDir);
            return _cached;
        }
    }

    private static OcrModelPaths BuildPaths(string dir) => new(
        Path.Combine(dir, DetModelFile),
        Path.Combine(dir, ClsModelFile),
        Path.Combine(dir, CyrillicRecModelFile),
        Path.Combine(dir, CyrillicDictFile),
        Path.Combine(dir, LatinRecModelFile),
        Path.Combine(dir, LatinDictFile),
        Path.Combine(dir, CjkRecModelFile),
        Path.Combine(dir, CjkDictFile),
        Path.Combine(dir, KoreanRecModelFile),
        Path.Combine(dir, KoreanDictFile));

    private static bool AllPresent(OcrModelPaths paths) =>
        IsValidFile(paths.DetModelPath) &&
        IsValidFile(paths.ClsModelPath) &&
        IsValidFile(paths.CyrillicRecModelPath) &&
        IsValidFile(paths.CyrillicDictPath) &&
        IsValidFile(paths.LatinRecModelPath) &&
        IsValidFile(paths.LatinDictPath) &&
        IsValidFile(paths.CjkRecModelPath) &&
        IsValidFile(paths.CjkDictPath) &&
        IsValidFile(paths.KoreanRecModelPath) &&
        IsValidFile(paths.KoreanDictPath);

    private static bool HasAllFiles(string dir) =>
        Directory.Exists(dir) && RequiredFiles.All(f => IsValidFile(Path.Combine(dir, f)));

    private static bool IsValidFile(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        var info = new FileInfo(path);
        return info.Length > 0;
    }

    private static void CopyAtomically(string sourcePath, string targetPath)
    {
        var tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        File.Copy(sourcePath, tempPath, overwrite: true);
        File.Move(tempPath, targetPath, overwrite: true);
    }

    private static void ExtractEmbedded(Assembly assembly, string fileName, string targetPath)
    {
        var resourceName = $"OcrModels.v5.{fileName}";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded OCR model file not found: {fileName}");

        if (File.Exists(targetPath) && new FileInfo(targetPath).Length == stream.Length)
        {
            return;
        }

        var tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.CopyTo(output);
            }

            File.Move(tempPath, targetPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore cleanup failure */ }
            }
        }
    }
}
