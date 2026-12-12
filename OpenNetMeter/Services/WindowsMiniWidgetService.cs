using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenNetMeter.ViewModels;
using OpenNetMeter.Views;
using OpenNetMeter.Properties;
using OpenNetMeter.Utilities;

namespace OpenNetMeter.Services;

public sealed class WindowsMiniWidgetService : IMiniWidgetService
{
    // The widget appears before the main window is built, so it asks for the window only when it needs it.
    private readonly Func<MainWindow> getMainWindow;
    private readonly MiniWidgetViewModel viewModel;
    private readonly MiniWidgetWindow window;
    private readonly WindowsWidgetZOrderHelper zOrderHelper;
    private readonly DispatcherTimer visibilityTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool requestedVisible;
    private bool positionTrackingEnabled;
    private bool restoringPosition;
    private MiniWidgetDockEdge dockEdge;
    private PixelPoint dockAnchor;

    public event Action<bool>? VisibilityChanged;

    public WindowsMiniWidgetService(MiniWidgetViewModel viewModel, Func<MainWindow> getMainWindow)
    {
        this.getMainWindow = getMainWindow;
        this.viewModel = viewModel;
        window = new MiniWidgetWindow
        {
            DataContext = viewModel,
            ShowActivated = false
        };
        zOrderHelper = new WindowsWidgetZOrderHelper(window);

        viewModel.SetActions(OpenMainWindow, Hide);
        window.Opened += Window_Opened;
        window.PositionChanged += Window_PositionChanged;
        window.SizeChanged += Window_SizeChanged;
        window.DragCompleted += Window_DragCompleted;
        window.EdgeTabHovered += Window_EdgeTabHovered;
        visibilityTimer.Tick += (_, _) => RefreshVisibility();
    }

    public void Show()
    {
        try
        {
            if (!requestedVisible)
                RestoreSavedPosition();
            requestedVisible = true;
            RefreshVisibility();
            visibilityTimer.Start();
            VisibilityChanged?.Invoke(true);
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to show mini widget window", ex);
        }
    }

    public void Hide()
    {
        try
        {
            requestedVisible = false;
            visibilityTimer.Stop();
            HideWindow();
            VisibilityChanged?.Invoke(false);
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to hide mini widget window", ex);
        }
    }

    private void RefreshVisibility()
    {
        if (!requestedVisible)
            return;

        try
        {
            var screen = GetWidgetScreen();
            if (dockEdge != MiniWidgetDockEdge.None && !SettingsManager.Current.MiniWidgetHideAtScreenEdge)
            {
                var size = window.SetDockCollapsed(dockEdge, false);
                if (screen is not null)
                    PositionOnScreen(screen, size);
                dockEdge = MiniWidgetDockEdge.None;
                SaveWindowPosition();
            }

            if (SettingsManager.Current.MiniWidgetHideInFullscreen &&
                screen is not null && WindowsFullscreenWindow.CoversScreen(screen.Bounds))
            {
                HideWindow();
                return;
            }

            if (!window.IsVisible)
            {
                if (dockEdge != MiniWidgetDockEdge.None && screen is not null)
                    SetDockCollapsed(screen, true);
                window.Show();
                zOrderHelper.Start();
            }

            if (dockEdge == MiniWidgetDockEdge.None || screen is null || window.IsDragging)
                return;

            if (!window.IsDockCollapsed && !window.KeepsDockOpen && !IsCursorOverWidget())
                SetDockCollapsed(screen, true, animate: true);
            else
                PositionOnScreen(screen, window.ClientSize);
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to update mini widget visibility", ex);
        }
    }

    private void HideWindow()
    {
        if (window.IsVisible)
        {
            window.PrepareToHide();
            window.Hide();
        }
        zOrderHelper.Stop();
    }

    public void RefreshAppearance(bool darkMode, int transparency)
    {
        viewModel.RefreshBackground(darkMode, transparency);
    }

    public void ResetPosition(Window mainWindow)
    {
        try
        {
            restoringPosition = true;

            dockEdge = MiniWidgetDockEdge.None;
            var mainSize = PixelSize.FromSize(mainWindow.Bounds.Size, mainWindow.RenderScaling);
            var widgetSize = PixelSize.FromSize(window.SetDockCollapsed(dockEdge, false), window.RenderScaling);

            var x = mainWindow.Position.X + (mainSize.Width - widgetSize.Width) / 2;
            var y = mainWindow.Position.Y + (mainSize.Height - widgetSize.Height) / 2;

            window.Position = new PixelPoint(x, y);
            SaveWindowPosition();
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to reset mini widget window position", ex);
        }
        finally
        {
            restoringPosition = false;
        }
    }

    public void EnsurePositionOnScreen(Window mainWindow)
    {
        try
        {
            if (!SettingsManager.Current.MiniWidgetPositionInitialized ||
                (dockEdge == MiniWidgetDockEdge.None && !IsWindowInBounds(window)))
                ResetPosition(mainWindow);
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to validate mini widget window position", ex);
        }
    }

    public void Dispose()
    {
        try
        {
            requestedVisible = false;
            visibilityTimer.Stop();
            zOrderHelper.Dispose();
            window.Close();
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to dispose mini widget window", ex);
        }
    }

    private void OpenMainWindow()
    {
        try
        {
            // The same open as the tray's, which also copes with the main window being pre-warmed at that moment.
            getMainWindow().OpenFromTray();
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to open main window from mini widget", ex);
        }
    }

    private void RestoreSavedPosition()
    {
        if (!SettingsManager.Current.MiniWidgetPositionInitialized)
            return;

        try
        {
            restoringPosition = true;
            var settings = SettingsManager.Current;
            dockEdge = settings.MiniWidgetDockEdge;
            dockAnchor = new PixelPoint(settings.MiniWidgetPosX, settings.MiniWidgetPosY);
            window.Position = dockAnchor;
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to restore mini widget window position", ex);
        }
        finally
        {
            restoringPosition = false;
        }
    }

    private void Window_Opened(object? sender, EventArgs e)
    {
        try
        {
            // Nothing saved yet (first run): record where the window opened. A saved position was applied before Show.
            if (!SettingsManager.Current.MiniWidgetPositionInitialized)
                SaveWindowPosition();

            positionTrackingEnabled = true;
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to record mini widget window position", ex);
        }
    }

    private void Window_PositionChanged(object? sender, PixelPointEventArgs e)
    {
        if (restoringPosition || !positionTrackingEnabled || window.IsDragging || dockEdge != MiniWidgetDockEdge.None)
            return;

        try
        {
            SaveWindowPosition();
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to save mini widget window position", ex);
        }
    }

    private void Window_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (!positionTrackingEnabled || restoringPosition || !window.IsVisible || window.IsDragging ||
            GetWidgetScreen() is not { } screen)
            return;

        PositionOnScreen(screen, e.NewSize);
    }

    private void Window_DragCompleted()
    {
        if (!window.IsVisible || window.Screens.ScreenFromWindow(window) is not { } screen)
            return;

        var size = PixelSize.FromSize(window.ClientSize, window.RenderScaling);
        var bounds = new PixelRect(window.Position, size);
        var snapDistance = (int)Math.Ceiling(12 * window.RenderScaling);
        dockEdge = SettingsManager.Current.MiniWidgetHideAtScreenEdge
            ? MiniWidgetDock.FindEdge(bounds, screen.Bounds, snapDistance)
            : MiniWidgetDockEdge.None;
        if (dockEdge != MiniWidgetDockEdge.None)
        {
            dockAnchor = MiniWidgetDock.GetPosition(screen.Bounds, window.Position, size, dockEdge);
            window.Position = dockAnchor;
        }
        SaveWindowPosition();
    }

    private void Window_EdgeTabHovered()
    {
        if (dockEdge != MiniWidgetDockEdge.None && window.IsDockCollapsed && GetWidgetScreen() is { } screen)
            SetDockCollapsed(screen, false, animate: true);
    }

    private Screen? GetWidgetScreen()
    {
        var screen = dockEdge != MiniWidgetDockEdge.None && !window.IsDragging
            ? window.Screens.ScreenFromPoint(dockAnchor)
            : window.IsVisible
                ? window.Screens.ScreenFromWindow(window)
                : window.Screens.ScreenFromPoint(window.Position);
        return screen ?? window.Screens.Primary;
    }

    private void SetDockCollapsed(Screen screen, bool collapsed, bool animate = false)
    {
        var size = window.SetDockCollapsed(dockEdge, collapsed, animate);
        PositionOnScreen(screen, size);
    }

    private void PositionOnScreen(Screen screen, Size size)
    {
        if (size.Width <= 0 || size.Height <= 0)
            return;

        var anchor = dockEdge == MiniWidgetDockEdge.None ? window.Position : dockAnchor;
        var position = MiniWidgetDock.GetPosition(screen.Bounds, anchor,
            PixelSize.FromSize(size, window.RenderScaling), dockEdge);
        if (position != window.Position)
            window.Position = position;
    }

    private bool IsCursorOverWidget()
    {
        var bounds = new PixelRect(window.Position, PixelSize.FromSize(window.ClientSize, window.RenderScaling));
        return GetCursorPos(out var cursor) && bounds.Contains(new PixelPoint(cursor.X, cursor.Y));
    }

    private void SaveWindowPosition()
    {
        var settings = SettingsManager.Current;
        var position = dockEdge == MiniWidgetDockEdge.None ? window.Position : dockAnchor;
        if (settings.MiniWidgetPositionInitialized && settings.MiniWidgetPosX == position.X &&
            settings.MiniWidgetPosY == position.Y && settings.MiniWidgetDockEdge == dockEdge)
            return;

        settings.MiniWidgetPosX = position.X;
        settings.MiniWidgetPosY = position.Y;
        settings.MiniWidgetDockEdge = dockEdge;
        settings.MiniWidgetPositionInitialized = true;
        SettingsManager.Save();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorPoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out CursorPoint point);

    private static bool IsWindowInBounds(Window target)
    {
        var screens = target.Screens?.All;
        if (screens is null || screens.Count == 0)
            return true;

        var width = Math.Max(1, (int)Math.Round(
            (target.Bounds.Width > 0 ? target.Bounds.Width : target.Width) * target.RenderScaling));
        var height = Math.Max(1, (int)Math.Round(
            (target.Bounds.Height > 0 ? target.Bounds.Height : target.Height) * target.RenderScaling));
        var minimumVisibleWidth = Math.Min(32, width / 2);
        var minimumVisibleHeight = Math.Min(32, height / 2);

        foreach (var screen in screens)
        {
            // Use full screen bounds here, not WorkingArea, so a widget intentionally
            // positioned over the taskbar is still considered a valid persisted position.
            var area = screen.Bounds;
            var areaRight = area.X + area.Width;
            var areaBottom = area.Y + area.Height;
            var targetRight = target.Position.X + width;
            var targetBottom = target.Position.Y + height;

            if (area.X < targetRight - minimumVisibleWidth &&
                areaRight > target.Position.X + minimumVisibleWidth &&
                area.Y < targetBottom - minimumVisibleHeight &&
                areaBottom > target.Position.Y + minimumVisibleHeight)
            {
                return true;
            }
        }

        return false;
    }
}

