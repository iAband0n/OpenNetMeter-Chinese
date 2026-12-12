using Avalonia;
using OpenNetMeter.Services;

namespace OpenNetMeter.Tests;

public class WindowsFullscreenWindowTests
{
    [Fact]
    public void FullscreenCoverageUsesTheWidgetMonitorBounds()
    {
        var screen = new PixelRect(-1920, 0, 1920, 1080);
        Assert.True(WindowsFullscreenWindow.CoversBounds(screen, screen));
        Assert.False(WindowsFullscreenWindow.CoversBounds(new PixelRect(0, 0, 1920, 1080), screen));
        Assert.False(WindowsFullscreenWindow.CoversBounds(new PixelRect(-1920, 0, 1920, 1040), screen));
        Assert.False(WindowsFullscreenWindow.CoversBounds(new PixelRect(-1800, 40, 1200, 800), screen));
    }
}
