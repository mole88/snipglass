using System.Windows;
using Snipglass.Models;

namespace Snipglass.Tests;

public class BadgeLayoutTests
{
    private static readonly Size Available = new(1920, 1080);
    private static readonly Size Badge = new(80, 24);

    [Fact]
    public void Places_below_right_corner_by_default()
    {
        var selection = new Rect(100, 100, 300, 200);
        var p = BadgeLayout.Place(selection, Badge, Available);
        Assert.Equal(320, p.Left);
        Assert.Equal(304, p.Top);
    }

    [Fact]
    public void Flips_above_when_no_room_below()
    {
        var selection = new Rect(100, 900, 300, 170);
        var p = BadgeLayout.Place(selection, Badge, Available);
        Assert.Equal(320, p.Left);
        Assert.Equal(selection.Bottom - Badge.Height - BadgeLayout.Offset, p.Top);
    }

    [Fact]
    public void Clamps_left_when_selection_touches_right_edge()
    {
        var selection = new Rect(1800, 100, 120, 100);
        var p = BadgeLayout.Place(selection, Badge, Available);
        Assert.Equal(Available.Width - Badge.Width, p.Left);
    }

    [Fact]
    public void Stays_on_screen_for_selection_at_top_right()
    {
        var selection = new Rect(1800, 0, 120, 30);
        var p = BadgeLayout.Place(selection, Badge, Available);
        Assert.InRange(p.Left, 0, Available.Width - Badge.Width);
        Assert.InRange(p.Top, 0, Available.Height - Badge.Height);
    }

    [Fact]
    public void Never_goes_negative_for_tiny_selection_at_origin()
    {
        var selection = new Rect(0, 0, 8, 8);
        var p = BadgeLayout.Place(selection, Badge, Available);
        Assert.True(p.Left >= 0);
        Assert.True(p.Top >= 0);
    }

    [Fact]
    public void Result_is_stable_when_reapplied_with_same_inputs()
    {
        var selection = new Rect(500, 400, 600, 300);
        var first = BadgeLayout.Place(selection, Badge, Available);
        var second = BadgeLayout.Place(selection, Badge, Available);
        Assert.Equal(first, second);
    }
}
