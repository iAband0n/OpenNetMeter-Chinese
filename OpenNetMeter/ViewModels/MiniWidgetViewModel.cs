using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Avalonia.Media;
using OpenNetMeter.PlatformAbstractions;
using OpenNetMeter.Properties;

namespace OpenNetMeter.ViewModels;

public sealed class MiniWidgetViewModel : INotifyPropertyChanged
{
    private MiniWidgetSpeed downloadSpeed = MiniWidgetSpeed.Format(0);
    private MiniWidgetSpeed uploadSpeed = MiniWidgetSpeed.Format(0);
    private string totalDownloadText = "0 B";
    private string totalUploadText = "0 B";
    private string totalCaption = "本次会话累计";
    private bool isUsageFromTotal;
    private string usageFromMenuHeader = "今日用量";
    private Action<bool> selectUsageFromTotal = _ => { };
    private string backgroundColor = "#cc252525";
    private bool isPinned;
    private bool isTwoLine;
    private IReadOnlyList<string>? widgetFontChoices;
    private bool processDetailsVisible;
    private IReadOnlyList<SummaryProcessRowViewModel> processSource = [];
    private readonly ObservableCollection<MiniWidgetProcessRow> liveProcesses = [];
    private readonly Dictionary<string, MiniWidgetProcessRow> processRows = new(StringComparer.OrdinalIgnoreCase);
    private ProcessSortColumn sortColumn = ProcessSortColumn.Download;

    public MiniWidgetSpeed DownloadSpeed
    {
        get => downloadSpeed;
        set
        {
            if (downloadSpeed == value)
                return;
            downloadSpeed = value;
            OnPropertyChanged(nameof(DownloadSpeed));
        }
    }

    public MiniWidgetSpeed UploadSpeed
    {
        get => uploadSpeed;
        set
        {
            if (uploadSpeed == value)
                return;
            uploadSpeed = value;
            OnPropertyChanged(nameof(UploadSpeed));
        }
    }

    public bool IsTwoLine
    {
        get => isTwoLine;
        internal set
        {
            if (isTwoLine == value)
                return;
            isTwoLine = value;
            OnPropertyChanged(nameof(IsTwoLine));
            OnPropertyChanged(nameof(RateColumnSpacing));
            NotifySpeedPositions();
        }
    }

    public IReadOnlyList<string> WidgetFontChoices => widgetFontChoices ??= FontManager.Current.SystemFonts
        .Select(font => font.Name)
        .Append(WidgetFontName)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
        .ToArray();

    public string WidgetFontName
    {
        get => string.IsNullOrWhiteSpace(SettingsManager.Current.MiniWidgetFontName)
            ? "Consolas"
            : SettingsManager.Current.MiniWidgetFontName;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || WidgetFontName == value)
                return;
            SettingsManager.Current.MiniWidgetFontName = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(WidgetFontName));
            OnPropertyChanged(nameof(WidgetFontFamily));
        }
    }

    public FontFamily WidgetFontFamily => new(WidgetFontName + ", monospace");

    internal void NotifyFontSettingsRestored()
    {
        widgetFontChoices = null;
        OnPropertyChanged(nameof(WidgetFontChoices));
        OnPropertyChanged(nameof(WidgetFontName));
        OnPropertyChanged(nameof(WidgetFontFamily));
        OnPropertyChanged(nameof(WidgetFontSize));
    }

    public int WidgetFontSize
    {
        get => SettingsManager.Current.MiniWidgetFontSize;
        set
        {
            value = Math.Clamp(value, 8, 32);
            if (WidgetFontSize == value)
                return;
            SettingsManager.Current.MiniWidgetFontSize = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(WidgetFontSize));
        }
    }

    public int SymbolGap
    {
        get => SettingsManager.Current.MiniWidgetSymbolGap;
        set
        {
            value = Math.Clamp(value, 0, 32);
            if (SymbolGap == value)
                return;
            SettingsManager.Current.MiniWidgetSymbolGap = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(SymbolGap));
        }
    }

    public int UnitGap
    {
        get => SettingsManager.Current.MiniWidgetUnitGap;
        set
        {
            value = Math.Clamp(value, 0, 32);
            if (UnitGap == value)
                return;
            SettingsManager.Current.MiniWidgetUnitGap = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(UnitGap));
        }
    }

    public int SingleLineGap
    {
        get => SettingsManager.Current.MiniWidgetSingleLineGap;
        set
        {
            value = Math.Clamp(value, 0, 96);
            if (SingleLineGap == value)
                return;
            SettingsManager.Current.MiniWidgetSingleLineGap = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(SingleLineGap));
            OnPropertyChanged(nameof(RateColumnSpacing));
        }
    }

    public int RateColumnSpacing => IsTwoLine ? 0 : SingleLineGap;

    public int SingleLineOrder
    {
        get => SettingsManager.Current.MiniWidgetUploadFirstSingleLine ? 1 : 0;
        set
        {
            if (value is < 0 or > 1 || SingleLineOrder == value)
                return;
            SettingsManager.Current.MiniWidgetUploadFirstSingleLine = value == 1;
            SettingsManager.Save();
            OnPropertyChanged(nameof(SingleLineOrder));
            NotifySpeedPositions();
        }
    }

    public int TwoLineOrder
    {
        get => SettingsManager.Current.MiniWidgetUploadFirstTwoLines ? 1 : 0;
        set
        {
            if (value is < 0 or > 1 || TwoLineOrder == value)
                return;
            SettingsManager.Current.MiniWidgetUploadFirstTwoLines = value == 1;
            SettingsManager.Save();
            OnPropertyChanged(nameof(TwoLineOrder));
            NotifySpeedPositions();
        }
    }

    public int DownloadRow => IsTwoLine ? TwoLineOrder : 0;
    public int UploadRow => IsTwoLine ? 1 - TwoLineOrder : 0;
    public int DownloadColumn => IsTwoLine ? 0 : SingleLineOrder;
    public int UploadColumn => IsTwoLine ? 0 : 1 - SingleLineOrder;

    private void NotifySpeedPositions()
    {
        OnPropertyChanged(nameof(DownloadRow));
        OnPropertyChanged(nameof(UploadRow));
        OnPropertyChanged(nameof(DownloadColumn));
        OnPropertyChanged(nameof(UploadColumn));
    }

    /// <summary>Download total: the current session, or usage since the widget's chosen date.</summary>
    public string TotalDownloadText
    {
        get => totalDownloadText;
        set
        {
            if (totalDownloadText == value)
                return;
            totalDownloadText = value;
            OnPropertyChanged(nameof(TotalDownloadText));
        }
    }

    /// <summary>Upload total: the current session, or usage since the widget's chosen date.</summary>
    public string TotalUploadText
    {
        get => totalUploadText;
        set
        {
            if (totalUploadText == value)
                return;
            totalUploadText = value;
            OnPropertyChanged(nameof(TotalUploadText));
        }
    }

    public string TotalCaption
    {
        get => totalCaption;
        set
        {
            if (totalCaption == value)
                return;
            totalCaption = value;
            OnPropertyChanged(nameof(TotalCaption));
        }
    }

    public string UsageFromMenuHeader
    {
        get => usageFromMenuHeader;
        set
        {
            if (usageFromMenuHeader == value)
                return;
            usageFromMenuHeader = value;
            OnPropertyChanged(nameof(UsageFromMenuHeader));
        }
    }

    /// <summary>
    /// Whether the totals show usage since a date (true) or the current session (false).
    /// Setting it from the context menu asks the owner to change the saved mode, which then calls
    /// <see cref="SetUsageFromTotal"/> to reflect it here.
    /// </summary>
    public bool IsUsageFromTotal
    {
        get => isUsageFromTotal;
        set
        {
            if (isUsageFromTotal == value)
                return;
            selectUsageFromTotal(value);
        }
    }

    public bool IsSessionTotal
    {
        get => !isUsageFromTotal;
        set
        {
            if (isUsageFromTotal != value)
                return;
            selectUsageFromTotal(!value);
        }
    }

    public void SetUsageFromTotal(bool value)
    {
        if (isUsageFromTotal == value)
            return;
        isUsageFromTotal = value;
        OnPropertyChanged(nameof(IsUsageFromTotal));
        OnPropertyChanged(nameof(IsSessionTotal));
    }

    public bool IsPinned
    {
        get => isPinned;
        set
        {
            if (isPinned == value)
                return;
            isPinned = value;
            SettingsManager.Current.MiniWidgetPinned = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(IsPinned));
            OnPropertyChanged(nameof(PinMenuHeader));
        }
    }

    public string BackgroundColor
    {
        get => backgroundColor;
        private set
        {
            if (backgroundColor == value)
                return;
            backgroundColor = value;
            OnPropertyChanged(nameof(BackgroundColor));
        }
    }

    public string PinMenuHeader => IsPinned ? "解锁位置" : "锁定位置";

    public ICommand OpenMainWindowCommand { get; private set; } = new RelayCommand(() => { });
    public ICommand HideWidgetCommand { get; private set; } = new RelayCommand(() => { });
    public ICommand ChooseUsageFromDateCommand { get; private set; } = new RelayCommand(() => { });
    public ICommand TogglePinnedCommand { get; }
    public ICommand SortProcessesCommand { get; }

    public ReadOnlyObservableCollection<MiniWidgetProcessRow> LiveProcesses { get; }
    public bool HasLiveProcesses => liveProcesses.Count != 0;
    public string CurrentSortColumn => sortColumn.ToString();
    public bool IsSortDescending { get; private set; } = true;

    public MiniWidgetViewModel()
    {
        LiveProcesses = new ReadOnlyObservableCollection<MiniWidgetProcessRow>(liveProcesses);
        TogglePinnedCommand = new RelayCommand(() => IsPinned = !IsPinned);
        SortProcessesCommand = new ParameterRelayCommand(parameter =>
        {
            if (parameter is string column && Enum.TryParse<ProcessSortColumn>(column, out var selected))
                SortProcesses(selected);
        });
        isPinned = SettingsManager.Current.MiniWidgetPinned;
        isTwoLine = SettingsManager.Current.MiniWidgetTwoLines;
        RefreshBackground(SettingsManager.Current.DarkMode, SettingsManager.Current.MiniWidgetTransparentSlider);
    }

    public void SetActions(Action openMainWindow, Action hideWidget)
    {
        OpenMainWindowCommand = new RelayCommand(openMainWindow);
        HideWidgetCommand = new RelayCommand(hideWidget);
        OnPropertyChanged(nameof(OpenMainWindowCommand));
        OnPropertyChanged(nameof(HideWidgetCommand));
    }

    /// <summary>Wires the context-menu total options to the owner that persists them.</summary>
    public void SetTotalActions(Action<bool> selectUsageFromTotal, Action chooseUsageFromDate)
    {
        this.selectUsageFromTotal = selectUsageFromTotal;
        ChooseUsageFromDateCommand = new RelayCommand(chooseUsageFromDate);
        OnPropertyChanged(nameof(ChooseUsageFromDateCommand));
    }

    public void RefreshBackground(bool darkMode, int transparency)
    {
        var clampedTransparency = Math.Clamp(transparency, 0, 100);
        var alpha = ((100 - clampedTransparency) * 255) / 100;
        BackgroundColor = darkMode
            ? $"#{alpha:x2}252525"
            : $"#{alpha:x2}f1f1f1";
    }

    internal void SetProcessSource(IReadOnlyList<SummaryProcessRowViewModel> processes) =>
        processSource = processes;

    internal event Action<bool>? ProcessDetailsVisibilityChanged;

    internal void SetProcessDetailsVisible(bool visible)
    {
        if (processDetailsVisible == visible)
            return;
        processDetailsVisible = visible;
        ProcessDetailsVisibilityChanged?.Invoke(visible);
        RefreshLiveProcesses();
    }

    internal void RefreshLiveProcesses()
    {
        if (!processDetailsVisible)
            return;

        var hadLiveProcesses = HasLiveProcesses;
        var processes = processSource.Select(item =>
            new ProcessTraffic(item.ProcessName, item.CurrentDownloadBytes, item.CurrentUploadBytes)).ToArray();
        Array.Sort(processes, CompareProcesses);

        // Keep the collection and its rows in place so refreshes preserve the scroll position.
        for (int index = 0; index < processes.Length; index++)
        {
            var process = processes[index];
            if (!processRows.TryGetValue(process.Name, out var row))
            {
                row = new MiniWidgetProcessRow(process.Name);
                row.UpdateSpeeds(process.Received, process.Sent);
                processRows.Add(row.Name, row);
                liveProcesses.Insert(index, row);
                continue;
            }

            row.UpdateSpeeds(process.Received, process.Sent);
            if (liveProcesses[index] != row)
                liveProcesses.Move(liveProcesses.IndexOf(row), index);
        }

        while (liveProcesses.Count > processes.Length)
        {
            var lastIndex = liveProcesses.Count - 1;
            processRows.Remove(liveProcesses[lastIndex].Name);
            liveProcesses.RemoveAt(lastIndex);
        }

        if (hadLiveProcesses != HasLiveProcesses)
            OnPropertyChanged(nameof(HasLiveProcesses));
    }

    private void SortProcesses(ProcessSortColumn column)
    {
        IsSortDescending = column == sortColumn ? !IsSortDescending : column != ProcessSortColumn.Name;
        sortColumn = column;
        OnPropertyChanged(nameof(CurrentSortColumn));
        OnPropertyChanged(nameof(IsSortDescending));
        RefreshLiveProcesses();
    }

    private int CompareProcesses(ProcessTraffic left, ProcessTraffic right)
    {
        var nameOrder = StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
        if (sortColumn == ProcessSortColumn.Name)
            return IsSortDescending ? -nameOrder : nameOrder;

        var leftActive = left.Received > 0 || left.Sent > 0;
        var rightActive = right.Received > 0 || right.Sent > 0;
        if (leftActive != rightActive)
            return rightActive.CompareTo(leftActive);
        if (!leftActive)
            return nameOrder;

        var speedOrder = sortColumn == ProcessSortColumn.Download
            ? left.Received.CompareTo(right.Received)
            : left.Sent.CompareTo(right.Sent);
        if (speedOrder == 0)
            return nameOrder;
        return IsSortDescending ? -speedOrder : speedOrder;
    }

    private enum ProcessSortColumn { Name, Download, Upload }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public readonly record struct MiniWidgetSpeed(string Number, string Unit)
{
    public string SpacedUnit => " " + Unit;
    public string Text => Number + SpacedUnit;

    internal static MiniWidgetSpeed Format(long bytesPerSecond)
    {
        var (number, unit) = SummaryViewModel.FormatSpeedParts(bytesPerSecond);
        return new MiniWidgetSpeed(number, unit + "/s");
    }
}

public sealed class MiniWidgetProcessRow(string name) : INotifyPropertyChanged
{
    public string Name { get; } = name;
    public string DownloadSpeed { get; private set; } = string.Empty;
    public string UploadSpeed { get; private set; } = string.Empty;

    internal void UpdateSpeeds(long download, long upload)
    {
        var downloadText = MiniWidgetSpeed.Format(download).Text;
        var uploadText = MiniWidgetSpeed.Format(upload).Text;
        if (DownloadSpeed != downloadText)
        {
            DownloadSpeed = downloadText;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DownloadSpeed)));
        }
        if (UploadSpeed != uploadText)
        {
            UploadSpeed = uploadText;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UploadSpeed)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

