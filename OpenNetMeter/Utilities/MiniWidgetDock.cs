using System;
using Avalonia;

namespace OpenNetMeter.Utilities;

internal enum MiniWidgetDockEdge
{
    None,
    Left,
    Top,
    Right
}

internal static class MiniWidgetDock
{
    private const double TabThickness = 8;

    public static MiniWidgetDockEdge FindEdge(PixelRect widget, PixelRect screen, int snapDistance)
    {
        var left = widget.X - screen.X;
        var right = screen.Right - widget.Right;
        var top = widget.Y - screen.Y;
        var horizontal = Math.Min(left, right);

        if (Math.Min(horizontal, top) > snapDistance)
            return MiniWidgetDockEdge.None;

        if (horizontal <= top)
            return left <= right ? MiniWidgetDockEdge.Left : MiniWidgetDockEdge.Right;

        return MiniWidgetDockEdge.Top;
    }

    public static PixelPoint GetPosition(PixelRect screen, PixelPoint anchor, PixelSize size, MiniWidgetDockEdge edge)
    {
        var right = Math.Max(screen.X, screen.Right - size.Width);
        var bottom = Math.Max(screen.Y, screen.Bottom - size.Height);
        var x = edge switch
        {
            MiniWidgetDockEdge.Left => screen.X,
            MiniWidgetDockEdge.Right => right,
            _ => Math.Clamp(anchor.X, screen.X, right)
        };
        var y = edge == MiniWidgetDockEdge.Top ? screen.Y : Math.Clamp(anchor.Y, screen.Y, bottom);
        return new PixelPoint(x, y);
    }

    public static Size GetTabSize(Size widgetSize, MiniWidgetDockEdge edge) => edge == MiniWidgetDockEdge.Top
        ? new Size(widgetSize.Width, TabThickness)
        : new Size(TabThickness, widgetSize.Height);

    public static Vector GetSlideOffset(Size size, MiniWidgetDockEdge edge) => edge switch
    {
        MiniWidgetDockEdge.Left => new Vector(-size.Width, 0),
        MiniWidgetDockEdge.Top => new Vector(0, -size.Height),
        MiniWidgetDockEdge.Right => new Vector(size.Width, 0),
        _ => default
    };
}
