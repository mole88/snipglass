namespace Snipglass.Models;

public sealed record OcrOutcome(
    bool IsSuccess,
    string Text,
    IReadOnlyList<OcrLine> Lines,
    string? ErrorMessage)
{
    public bool HasText => !string.IsNullOrWhiteSpace(Text);
    public bool IsEmpty => IsSuccess && !HasText;
    public bool IsError => !IsSuccess;

    public static OcrOutcome FromLines(IReadOnlyList<OcrLine> lines, string text) =>
        new(true, text, lines, null);

    public static OcrOutcome Failure(string message) =>
        new(false, string.Empty, [], message);
}
