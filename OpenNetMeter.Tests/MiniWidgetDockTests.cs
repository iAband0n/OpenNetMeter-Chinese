using Avalonia;
using OpenNetMeter.Utilities;

namespace OpenNetMeter.Tests;

public class MiniWidgetDockTests
{
    private static readonly PixelRect Screen = new(-1920, -200, 1920, 1080);

    [Fact]
    public void FindsTheClosestEdgeIncludingWhenTheWidgetCrossesIt()
    {
        const int snapDistance = 12;

        Assert.Equal(MiniWidgetDockEdge.None, MiniWidgetDock.FindEdge(new(-1200, 100, 160, 40), Screen, snapDistance));
        Assert.Equal(MiniWidgetDockEdge.Left, MiniWidgetDock.FindEdge(new(-1940, 100, 160, 40), Screen, snapDistance));
        Assert.Equal(MiniWidgetDockEdge.Top, MiniWidgetDock.FindEdge(new(-1200, -193, 160, 40), Screen, snapDistance));
        Assert.Equal(MiniWidgetDockEdge.Right, MiniWidgetDock.FindEdge(new(-167, 100, 160, 40), Screen, snapDistance));
        Assert.Equal(MiniWidgetDockEdge.None, MiniWidgetDock.FindEdge(new(-1200, 850, 160, 40), Screen, snapDistance));
    }

    [Fact]
    public void TabStaysInsideTheExpandedWidgetAndSpansItsLengthAlongTheEdge()
    {
        var anchor = new PixelPoint(-8, 872);
        var widgetSize = new Size(160, 40);
        var widgetPixels = PixelSize.FromSize(widgetSize, 1);

        foreach (var edge in new[] { MiniWidgetDockEdge.Left, MiniWidgetDockEdge.Top, MiniWidgetDockEdge.Right })
        {
            var tabSize = MiniWidgetDock.GetTabSize(widgetSize, edge);
            Assert.Equal(edge == MiniWidgetDockEdge.Top ? new Size(160, 8) : new Size(8, 40), tabSize);

            var tabPixels = PixelSize.FromSize(tabSize, 1);
            var expanded = new PixelRect(MiniWidgetDock.GetPosition(Screen, anchor, widgetPixels, edge), widgetPixels);
            var tab = new PixelRect(MiniWidgetDock.GetPosition(Screen, anchor, tabPixels, edge), tabPixels);

            Assert.True(expanded.Contains(tab));
            Assert.True(Screen.Contains(expanded));
            Assert.True(Screen.Contains(tab));
        }
    }

    [Fact]
    public void SlidesTheFullWidgetOutOfTheViewportThroughTheDockedEdge()
    {
        var size = new Size(160, 40);

        Assert.Equal(new Vector(-160, 0), MiniWidgetDock.GetSlideOffset(size, MiniWidgetDockEdge.Left));
        Assert.Equal(new Vector(0, -40), MiniWidgetDock.GetSlideOffset(size, MiniWidgetDockEdge.Top));
        Assert.Equal(new Vector(160, 0), MiniWidgetDock.GetSlideOffset(size, MiniWidgetDockEdge.Right));
    }
}
