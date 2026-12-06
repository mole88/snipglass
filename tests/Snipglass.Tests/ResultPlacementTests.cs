using System.Windows;
using Snipglass.Models;

namespace Snipglass.Tests;

public class ResultPlacementTests
{
    private static readonly Int32Rect Work = new(0, 0, 1920, 1040);
    private static readonly Size Window = new(500, 220);

    [Fact]
    public void Places_below_selection_when_room()
    {
        var sel = new Int32Rect(300, 200, 400, 300);
        var p = ResultPlacementCalculator.Place(sel, Window, Work);
        Assert.Equal(ResultPlacementMode.Below, p.Mode);
        Assert.Equal(300, p.X);
        Assert.Equal(200 + 300 + ResultPlacementCalculator.Gap, p.Y);
    }

    [Fact]
    public void Places_above_when_no_room_below()
    {
        var sel = new Int32Rect(300, 800, 400, 200);
        var p = ResultPlacementCalculator.Place(sel, Window, Work);
        Assert.Equal(ResultPlacementMode.Above, p.Mode);
        Assert.Equal(300, p.X);
        Assert.Equal(800 - ResultPlacementCalculator.Gap - 220, p.Y);
    }

    [Fact]
    public void Centers_when_no_room_above_or_below()
    {
        var tallWindow = new Size(500, 900);
        var sel = new Int32Rect(300, 400, 400, 200);
        var p = ResultPlacementCalculator.Place(sel, tallWindow, Work);
        Assert.Equal(ResultPlacementMode.Centered, p.Mode);
    }

    [Fact]
    public void Clamps_x_to_work_area_right_edge()
    {
        var sel = new Int32Rect(1800, 200, 100, 100);
        var p = ResultPlacementCalculator.Place(sel, Window, Work);
        Assert.Equal(Work.X + Work.Width - 500, p.X);
    }

    [Fact]
    public void Honors_negative_virtual_coordinates()
    {
        var work = new Int32Rect(-1920, 0, 1920, 1040);
        var sel = new Int32Rect(-1800, 100, 300, 200);
        var p = ResultPlacementCalculator.Place(sel, Window, work);
        Assert.Equal(ResultPlacementMode.Below, p.Mode);
        Assert.Equal(-1800, p.X);
    }

    [Fact]
    public void Negative_monitor_clamps_to_its_work_area()
    {
        var work = new Int32Rect(-1920, 0, 1920, 1040);
        var sel = new Int32Rect(-250, 100, 300, 200);
        var p = ResultPlacementCalculator.Place(sel, Window, work);
        Assert.InRange(p.X, work.X, work.X + work.Width - 500);
    }

    [Fact]
    public void Above_keeps_left_anchor_of_selection()
    {
        var sel = new Int32Rect(500, 820, 800, 180);
        var p = ResultPlacementCalculator.Place(sel, Window, Work);
        Assert.Equal(ResultPlacementMode.Above, p.Mode);
        Assert.Equal(500, p.X);
    }

    [Fact]
    public void Work_area_offset_is_respected()
    {
        var work = new Int32Rect(1920, -200, 2560, 1440);
        var sel = new Int32Rect(2000, 100, 400, 200);
        var p = ResultPlacementCalculator.Place(sel, Window, work);
        Assert.True(p.Y >= work.Y);
        Assert.True(p.X >= work.X);
    }
}
