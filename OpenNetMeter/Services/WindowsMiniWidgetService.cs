using System;
using Avalonia;
using Avalonia.Controls;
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
    private readonly DispatcherTimer fullscreenTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool requestedVisible;
    private bool positionTrackingEnabled;
    private bool restoringPosition;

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
        fullscreenTimer.Tick += (_, _) => RefreshVisibility();
    }

    public void Show()
    {
        try
        {
            if (!requestedVisible)
                RestoreSavedPosition();
            requestedVisible = true;
            RefreshVisibility();
            fullscreenTimer.Start();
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
            fullscreenTimer.Stop();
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
            var screen = window.IsVisible
                ? window.Screens.ScreenFromWindow(window)
                : window.Screens.ScreenFromPoint(window.Position);
            screen ??= window.Screens.Primary;
            if (SettingsManager.Current.MiniWidgetHideInFullscreen &&
                screen is not null && WindowsFullscreenWindow.CoversScreen(screen.Bounds))
            {
                HideWindow();
            }
            else if (!window.IsVisible)
            {
                window.Show();
                zOrderHelper.Start();
            }
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to update mini widget fullscreen visibility", ex);
        }
    }

    private void HideWindow()
    {
        if (window.IsVisible)
        {
            window.CloseProcessDetails();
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

            var mainWidth = Math.Max(1, (int)Math.Round(mainWindow.Bounds.Width));
            var mainHeight = Math.Max(1, (int)Math.Round(mainWindow.Bounds.Height));
            var widgetWidth = Math.Max(1, (int)Math.Round(window.Bounds.Width > 0 ? window.Bounds.Width : window.Width));
            var widgetHeight = Math.Max(1, (int)Math.Round(window.Bounds.Height > 0 ? window.Bounds.Height : window.Height));

            var x = mainWindow.Position.X + (mainWidth / 2) - (widgetWidth / 2);
            var y = mainWindow.Position.Y + (mainHeight / 2) - (widgetHeight / 2);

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
            if (!SettingsManager.Current.MiniWidgetPositionInitialized || !IsWindowInBounds(window))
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
            fullscreenTimer.Stop();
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
            window.Position = new PixelPoint(SettingsManager.Current.MiniWidgetPosX, SettingsManager.Current.MiniWidgetPosY);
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
        if (restoringPosition || !positionTrackingEnabled)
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
        if (!positionTrackingEnabled || restoringPosition || !window.IsVisible ||
            window.Screens.ScreenFromWindow(window) is not { } screen)
            return;

        var area = screen.Bounds;
        var size = PixelSize.FromSize(e.NewSize, window.RenderScaling);
        var position = new PixelPoint(
            Math.Clamp(window.Position.X, area.X, Math.Max(area.X, area.Right - size.Width)),
            Math.Clamp(window.Position.Y, area.Y, Math.Max(area.Y, area.Bottom - size.Height)));
        if (position != window.Position)
            window.Position = position;
    }

    private void SaveWindowPosition()
    {
        SettingsManager.Current.MiniWidgetPosX = window.Position.X;
        SettingsManager.Current.MiniWidgetPosY = window.Position.Y;
        SettingsManager.Current.MiniWidgetPositionInitialized = true;
        SettingsManager.Save();
    }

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

