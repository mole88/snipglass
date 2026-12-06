using System.Windows;
using Snipglass.Models;

namespace Snipglass.Tests;

public class OverlayBoundsTests
{
    private static readonly Int32Rect Primary = new(0, 0, 1920, 1080);

    [Fact]
    public void Single_monitor_gets_one_extra_row_at_the_bottom()
    {
        var bounds = OverlayBounds.Compute(Primary, [Primary]);
        Assert.Equal(new Int32Rect(0, 0, 1920, 1081), bounds);
    }

    [Fact]
    public void Side_by_side_monitors_both_extend_downwards()
    {
        var right = new Int32Rect(1920, 0, 2560, 1440);
        Assert.Equal(new Int32Rect(0, 0, 1920, 1081), OverlayBounds.Compute(Primary, [Primary, right]));
        Assert.Equal(new Int32Rect(1920, 0, 2560, 1441), OverlayBounds.Compute(right, [Primary, right]));
    }

    [Fact]
    public void Monitor_with_a_neighbour_below_extends_to_the_right()
    {
        var below = new Int32Rect(0, 1080, 1920, 1080);
        Assert.Equal(new Int32Rect(0, 0, 1921, 1080), OverlayBounds.Compute(Primary, [Primary, below]));
        Assert.Equal(new Int32Rect(0, 1080, 1920, 1081), OverlayBounds.Compute(below, [Primary, below]));
    }

    [Fact]
    public void Never_matches_the_monitor_exactly()
    {
        var below = new Int32Rect(0, 1080, 1920, 1080);
        var right = new Int32Rect(1920, 0, 1920, 1080);
        var bounds = OverlayBounds.Compute(Primary, [Primary, below, right]);
        Assert.NotEqual(Primary, bounds);
        Assert.Equal(Primary.X, bounds.X);
        Assert.Equal(Primary.Y, bounds.Y);
    }
}
