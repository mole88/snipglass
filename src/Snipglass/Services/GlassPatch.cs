using System.Windows;
using System.Windows.Media.Imaging;

namespace Snipglass.Services;

/// <summary>Reusable buffers for one aligned screen update, in 3x3 and 6x6 pixel blocks.</summary>
internal sealed class GlassPatch(int width, int height)
{
    public const int DetailScale = 3;
    private const int FrostScale = GlassBackdrop.BlurDownscale;
    private readonly int _detailWidth = width / DetailScale;
    private readonly int _frostWidth = width / FrostScale;
    private readonly int[] _detail = new int[width / DetailScale * (height / DetailScale)];
    private readonly byte[] _frost = new byte[width / FrostScale * (height / FrostScale) * 4];
    private readonly byte[] _scratch = new byte[width / FrostScale * (height / FrostScale) * 4];

    public int[] Pixels { get; } = new int[width * height];

    // Average RGB in two packed lanes. With nine samples neither lane can overflow.
    public bool Prepare(bool force)
    {
        var changed = force;
        var index = 0;
        for (var y = 0; y < height; y += DetailScale)
        {
            for (var x = 0; x < width; x += DetailScale)
            {
                int rb = 0, green = 0;
                for (var row = 0; row < DetailScale; row++)
                {
                    var i = (y + row) * width + x;
                    for (var col = 0; col < DetailScale; col++)
                    {
                        var pixel = Pixels[i + col];
                        rb += pixel & 0xFF00FF;
                        green += pixel & 0x00FF00;
                    }
                }

                var color = unchecked((int)0xFF000000) | ((rb >> 16) / 9 << 16) |
                    (green / 9 & 0xFF00) | ((rb & 0xFFFF) / 9);
                changed |= _detail[index] != color;
                _detail[index++] = color;
            }
        }

        if (!changed)
        {
            return false;
        }

        index = 0;
        for (var y = 0; y < height / FrostScale; y++)
        {
            for (var x = 0; x < _frostWidth; x++)
            {
                var i = 2 * (y * _detailWidth + x);
                for (var shift = 0; shift < 24; shift += 8)
                {
                    _frost[index++] = (byte)((((_detail[i] >> shift) & 255) +
                        ((_detail[i + 1] >> shift) & 255) +
                        ((_detail[i + _detailWidth] >> shift) & 255) +
                        ((_detail[i + _detailWidth + 1] >> shift) & 255)) / 4);
                }

                _frost[index++] = 255;
            }
        }

        GlassBackdrop.Blur(_frost, _scratch, _frostWidth, height / FrostScale);
        return true;
    }

    public void Upload(WriteableBitmap detail, WriteableBitmap frost, int x, int y)
    {
        detail.WritePixels(new Int32Rect(x / DetailScale, y / DetailScale, _detailWidth, height / DetailScale),
            _detail, _detailWidth * 4, 0);
        frost.WritePixels(new Int32Rect(x / FrostScale, y / FrostScale, _frostWidth, height / FrostScale),
            _frost, _frostWidth * 4, 0);
    }
}
