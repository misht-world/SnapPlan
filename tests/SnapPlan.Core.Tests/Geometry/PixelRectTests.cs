using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Tests.Geometry;

public class PixelRectTests
{
    [Theory]
    [InlineData(10, 20, 50, 80)]
    [InlineData(50, 80, 10, 20)]
    [InlineData(50, 20, 10, 80)]
    public void FromCorners_normalizes_any_order(int x1, int y1, int x2, int y2)
    {
        Assert.Equal(new PixelRect(10, 20, 40, 60), PixelRect.FromCorners(x1, y1, x2, y2));
    }

    [Fact]
    public void Contains_is_half_open()
    {
        var r = new PixelRect(10, 10, 5, 5);
        Assert.True(r.Contains(new PointD(10, 10)));
        Assert.True(r.Contains(new PointD(14.9, 14.9)));
        Assert.False(r.Contains(new PointD(15, 12)));
        Assert.False(r.Contains(new PointD(12, 15)));
        Assert.False(r.Contains(new PointD(9.9, 12)));
    }

    [Theory]
    [InlineData(-5, -5, 0, 0)]
    [InlineData(95, 95, 80, 80)]
    [InlineData(30, 40, 30, 40)]
    public void MoveInside_keeps_size_and_clamps_position(int x, int y, int expectedX, int expectedY)
    {
        var bounds = new PixelRect(0, 0, 100, 100);
        var moved = new PixelRect(x, y, 20, 20).MoveInside(bounds);
        Assert.Equal(new PixelRect(expectedX, expectedY, 20, 20), moved);
    }

    [Fact]
    public void IsEmpty_for_zero_size()
    {
        Assert.True(new PixelRect(0, 0, 0, 5).IsEmpty);
        Assert.True(new PixelRect(0, 0, 5, 0).IsEmpty);
        Assert.False(new PixelRect(0, 0, 1, 1).IsEmpty);
    }
}
