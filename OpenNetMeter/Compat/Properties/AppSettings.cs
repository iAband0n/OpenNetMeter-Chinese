using OpenNetMeter.Utilities;

namespace OpenNetMeter.Properties;

public class AppSettings
{
    internal const int DefaultMainFontSize = 14;

    public bool DarkMode { get; set; }
    public bool StartWithWin { get; set; }
    public bool MinimizeOnStart { get; set; } = true;
    public int WinPosX { get; set; }
    public int WinPosY { get; set; }
    public int WinWidth { get; set; } = 900;
    public int WinHeight { get; set; } = 600;
    public bool MainWindowPositionInitialized { get; set; }
    public string MainFontName { get; set; } = string.Empty;
    public int MainFontSize { get; set; } = DefaultMainFontSize;
    public string SavedMainFontName { get; set; } = string.Empty;
    public int SavedMainFontSize { get; set; }
    public string SavedMiniWidgetFontName { get; set; } = "Consolas";
    public int SavedMiniWidgetFontSize { get; set; } = 12;
    public bool MiniWidgetVisibility { get; set; } = true;
    public bool MiniWidgetHideInFullscreen { get; set; } = true;
    public bool MiniWidgetHideAtScreenEdge { get; set; } = true;
    public bool MiniWidgetTwoLines { get; set; }
    public string MiniWidgetFontName { get; set; } = "Consolas";
    public int MiniWidgetFontSize { get; set; } = 12;
    public int MiniWidgetSymbolGap { get; set; } = 6;
    public int MiniWidgetUnitGap { get; set; } = 4;
    public int MiniWidgetSingleLineGap { get; set; } = 8;
    public bool MiniWidgetUploadFirstSingleLine { get; set; }
    public bool MiniWidgetUploadFirstTwoLines { get; set; }
    public bool MiniWidgetPinned { get; set; }
    public int MiniWidgetPosX { get; set; }
    public int MiniWidgetPosY { get; set; }
    public bool MiniWidgetPositionInitialized { get; set; }
    internal MiniWidgetDockEdge MiniWidgetDockEdge { get; set; }
    public int MiniWidgetTransparentSlider { get; set; } = 0;
    // What the widget's total shows: 0 = current session, 1 = usage since MiniWidgetUsageFromDate.
    public int MiniWidgetTotalMode { get; set; } = 0;
    // yyyy-MM-dd; empty = follow today (rolls over at midnight). Independent of the Summary page's date.
    public string MiniWidgetUsageFromDate { get; set; } = string.Empty;

    public int NetworkType { get; set; } = 2;
    public int NetworkSpeedFormat { get; set; } = 0;
    public int NetworkSpeedMagnitude { get; set; } = 0;

    // Pinned network adapter Id; empty = automatic (the adapter Windows routes internet traffic through).
    public string NetworkAdapterId { get; set; } = string.Empty;
    // Last known display name of the pinned adapter, used to label it while it is disconnected.
    public string NetworkAdapterName { get; set; } = string.Empty;

    public int HistoryRetentionDays { get; set; } = Models.HistoryRetention.DefaultDays;

    internal void CaptureFontProfile()
    {
        SavedMainFontName = MainFontName;
        SavedMainFontSize = MainFontSize;
        SavedMiniWidgetFontName = MiniWidgetFontName;
        SavedMiniWidgetFontSize = MiniWidgetFontSize;
    }

    internal bool RestoreFontProfile()
    {
        if (SavedMainFontSize == 0)
            return false;

        MainFontName = SavedMainFontName;
        MainFontSize = SavedMainFontSize;
        MiniWidgetFontName = SavedMiniWidgetFontName;
        MiniWidgetFontSize = SavedMiniWidgetFontSize;
        return true;
    }
}
