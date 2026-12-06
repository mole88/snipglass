using System.Windows;

namespace Snipglass.Models;

public enum ResultPlacementMode
{
    Below,
    Above,
    Centered
}

public readonly record struct ResultPlacement(int X, int Y, ResultPlacementMode Mode);

public static class ResultPlacementCalculator
{
    public const int Gap = 8;

    // All rectangles are in physical pixels in global (virtual screen) coordinates.
    public static ResultPlacement Place(Int32Rect selection, Size window, Int32Rect workArea)
    {
        var wx = (int)Math.Ceiling(window.Width);
        var wy = (int)Math.Ceiling(window.Height);

        var belowTop = selection.Y + selection.Height + Gap;
        if (belowTop + wy <= workArea.Y + workArea.Height)
        {
            return new ResultPlacement(
                Clamp(selection.X, workArea.X, workArea.X + workArea.Width - wx),
                belowTop,
                ResultPlacementMode.Below);
        }

        var aboveTop = selection.Y - Gap - wy;
        if (aboveTop >= workArea.Y)
        {
            return new ResultPlacement(
                Clamp(selection.X, workArea.X, workArea.X + workArea.Width - wx),
                aboveTop,
                ResultPlacementMode.Above);
        }

        var centeredX = workArea.X + (workArea.Width - wx) / 2;
        var centeredY = workArea.Y + (workArea.Height - wy) / 2;
        return new ResultPlacement(centeredX, centeredY, ResultPlacementMode.Centered);
    }

    private static int Clamp(int value, int min, int max) =>
        Math.Max(min, Math.Min(value, max));
}
