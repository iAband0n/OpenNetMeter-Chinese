using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using OpenNetMeter.Models;
using OpenNetMeter.Services;
using OpenNetMeter.PlatformAbstractions;
using OpenNetMeter.Properties;
using OpenNetMeter.Utilities;

namespace OpenNetMeter.ViewModels;

public sealed class SettingsViewModel : INotifyPropertyChanged
{
    internal const string SystemFontChoice = "系统默认";

    private readonly IMiniWidgetService miniWidgetService;
    private readonly MiniWidgetViewModel miniWidgetViewModel;
    private readonly IStartupRegistrationService startupRegistrationService;
    private readonly IExternalLinkService externalLinkService;
    private readonly IThemeService themeService;
    private readonly IFileSaveDialogService fileSaveDialogService;
    private readonly INetworkCaptureService networkCaptureService;
    private readonly Dictionary<string, string> adapterNames = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<string>? mainFontChoices;
    private string fontProfileStatus = string.Empty;
    private AdapterChoice? selectedAdapterChoice;
    private bool isRebuildingAdapterChoices;
    private bool isPinnedAdapterMissing;
    private string missingAdapterId = string.Empty;
    private int adapterRefreshVersion;
    private bool startWithWindows;
    private bool minimizeOnStart;
    private bool darkMode;
    private bool miniWidgetVisible = true;
    private double miniWidgetTransparency = 20;
    private int miniWidgetTotalMode;
    private string miniWidgetUsageFromStored = MiniWidgetUsageFrom.FollowToday;
    private int selectedNetworkTargetIndex = 2;
    private int selectedSpeedMagnitudeIndex;
    private int selectedSpeedUnitIndex;
    private bool isCheckingForUpdates;
    private bool isUpdateAvailable;
    private string updateStatusMessage = string.Empty;
    private string downloadUrl = string.Empty;
    private int selectedRetentionIndex;
    private string foreverRetentionWarning = string.Empty;
    private bool isExporting;
    private bool isConfirmationOpen;
    private string confirmationMessage = string.Empty;
    private Action? pendingConfirm;
    private Action? pendingCancel;

    public SettingsViewModel(MiniWidgetViewModel miniWidgetViewModel, IMiniWidgetService miniWidgetService, IStartupRegistrationService startupRegistrationService, IExternalLinkService externalLinkService, IThemeService themeService, IFileSaveDialogService fileSaveDialogService, IFileRevealService fileRevealService, INetworkCaptureService networkCaptureService)
    {
        ExportStatus = new ExportStatusViewModel(fileRevealService);
        this.miniWidgetService = miniWidgetService;
        this.miniWidgetViewModel = miniWidgetViewModel;
        this.startupRegistrationService = startupRegistrationService;
        this.externalLinkService = externalLinkService;
        this.themeService = themeService;
        this.fileSaveDialogService = fileSaveDialogService;
        this.networkCaptureService = networkCaptureService;
        var settings = SettingsManager.Current;
        startWithWindows = settings.StartWithWin;
        minimizeOnStart = settings.MinimizeOnStart;
        darkMode = settings.DarkMode;
        miniWidgetVisible = settings.MiniWidgetVisibility;
        miniWidgetTransparency = settings.MiniWidgetTransparentSlider;
        miniWidgetTotalMode = MiniWidgetUsageFrom.NormalizeMode(settings.MiniWidgetTotalMode);
        miniWidgetUsageFromStored = settings.MiniWidgetUsageFromDate ?? MiniWidgetUsageFrom.FollowToday;
        selectedNetworkTargetIndex = settings.NetworkType;
        selectedSpeedMagnitudeIndex = settings.NetworkSpeedMagnitude;
        selectedSpeedUnitIndex = settings.NetworkSpeedFormat;
        selectedRetentionIndex = HistoryRetention.IndexOf(settings.HistoryRetentionDays);
        if (IsForeverRetentionSelected)
            foreverRetentionWarning = BuildForeverRetentionWarning();

        ResetDataCommand = new RelayCommand(ResetData);
        ExportAllCommand = new RelayCommand(async () => await ExportAllAsync());
        CheckForUpdatesCommand = new RelayCommand(async () => await CheckForUpdatesAsync());
        DownloadUpdateCommand = new RelayCommand(DownloadUpdate);
        OpenRepositoryCommand = new RelayCommand(() => this.externalLinkService.Open(ExternalLinks.RepositoryUri));
        OpenReleasesCommand = new RelayCommand(() => this.externalLinkService.Open(ExternalLinks.ReleasesUri));
        OpenIssuesCommand = new RelayCommand(() => this.externalLinkService.Open(ExternalLinks.IssuesUri));
        OpenUpstreamRepositoryCommand = new RelayCommand(() => this.externalLinkService.Open(ExternalLinks.UpstreamRepositoryUri));
        OpenPrivacyPolicyCommand = new RelayCommand(() => this.externalLinkService.Open(ExternalLinks.PrivacyPolicyUri));
        OpenLicenseCommand = new RelayCommand(() => this.externalLinkService.Open(ExternalLinks.LicenseUri));
        OpenSupportCommand = new RelayCommand(() => this.externalLinkService.Open(ExternalLinks.SupportUri));
        ConfirmCommand = new RelayCommand(Confirm);
        CancelConfirmationCommand = new RelayCommand(CancelConfirmation);
        SaveFontProfileCommand = new RelayCommand(SaveFontProfile);
        RestoreFontProfileCommand = new RelayCommand(RestoreFontProfile, () => SettingsManager.Current.SavedMainFontSize > 0);

        // The saved theme is applied before any window exists (see App), so only changes are applied here.
        this.miniWidgetService.VisibilityChanged += SyncMiniWidgetVisibility;
        this.miniWidgetService.RefreshAppearance(darkMode, (int)Math.Round(miniWidgetTransparency));

        // Show Automatic (and any saved pinned adapter) right away. Enumerating adapters reads the WLAN event log,
        // so the real list is loaded when the Settings tab is first opened (MainWindowViewModel.SelectedTabIndex).
        ApplyAdapterChoices([], listIsKnown: false);
    }

    /// <summary>
    /// Startup work that has to wait until network capture is running so it doesn't compete with it. Call once,
    /// on the UI thread, after the capture start has completed.
    /// </summary>
    public void RunDeferredStartupWork()
    {
        // Self-heal the logon task if its exe no longer exists (the install folder moved).
        // First needed for 0.15.0 -> 0.16.0, where the x86 install in Program Files (x86) is removed.
        if (startWithWindows)
        {
            bool repairMinimized = minimizeOnStart;
            IStartupRegistrationService startupService = startupRegistrationService;
            _ = Task.Run(() => startupService.RepairIfStale(repairMinimized));
        }
    }

    public SettingsViewModel()
        : this(new MiniWidgetViewModel(), new PlaceholderMiniWidgetService(), new PlaceholderStartupRegistrationService(), new NoOpExternalLinkService(), new NoOpThemeService(), new PlaceholderFileSaveDialogService(), new PlaceholderFileRevealService(), new PlaceholderNetworkCaptureService())
    {
    }

    public bool StartWithWindows
    {
        get => startWithWindows;
        set
        {
            if (startWithWindows == value)
                return;

            startWithWindows = value;
            SettingsManager.Current.StartWithWin = value;
            SettingsManager.Save();
            startupRegistrationService.SetEnabled(value, MinimizeOnStart);
            OnPropertyChanged(nameof(StartWithWindows));
            OnPropertyChanged(nameof(CanChangeMinimizeOnStart));
        }
    }

    public bool MinimizeOnStart
    {
        get => minimizeOnStart;
        set
        {
            if (minimizeOnStart == value)
                return;
            minimizeOnStart = value;
            SettingsManager.Current.MinimizeOnStart = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(MinimizeOnStart));
        }
    }

    public bool CanChangeMinimizeOnStart => !StartWithWindows;

    public bool DarkMode
    {
        get => darkMode;
        set
        {
            if (darkMode == value)
                return;
            darkMode = value;
            SettingsManager.Current.DarkMode = value;
            SettingsManager.Save();
            themeService.ApplyDarkMode(value);
            miniWidgetService.RefreshAppearance(value, (int)Math.Round(MiniWidgetTransparency));
            OnPropertyChanged(nameof(DarkMode));
        }
    }

    public bool MiniWidgetVisible
    {
        get => miniWidgetVisible;
        set
        {
            if (miniWidgetVisible == value)
                return;
            miniWidgetVisible = value;
            SettingsManager.Current.MiniWidgetVisibility = value;
            SettingsManager.Save();
            if (value)
                miniWidgetService.Show();
            else
                miniWidgetService.Hide();
            OnPropertyChanged(nameof(MiniWidgetVisible));
        }
    }

    public bool HideMiniWidgetInFullscreen
    {
        get => SettingsManager.Current.MiniWidgetHideInFullscreen;
        set
        {
            if (HideMiniWidgetInFullscreen == value)
                return;

            SettingsManager.Current.MiniWidgetHideInFullscreen = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(HideMiniWidgetInFullscreen));
        }
    }

    public bool HideMiniWidgetAtScreenEdge
    {
        get => SettingsManager.Current.MiniWidgetHideAtScreenEdge;
        set
        {
            if (HideMiniWidgetAtScreenEdge == value)
                return;

            SettingsManager.Current.MiniWidgetHideAtScreenEdge = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(HideMiniWidgetAtScreenEdge));
        }
    }

    public MiniWidgetViewModel WidgetAppearance => miniWidgetViewModel;

    public IReadOnlyList<string> MainFontChoices => mainFontChoices ??= FontManager.Current.SystemFonts
        .Select(font => font.Name)
        .Prepend(MainFontChoice)
        .Where(name => name != SystemFontChoice)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
        .Prepend(SystemFontChoice)
        .ToArray();

    public string MainFontChoice
    {
        get => string.IsNullOrWhiteSpace(SettingsManager.Current.MainFontName)
            ? SystemFontChoice
            : SettingsManager.Current.MainFontName;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || MainFontChoice == value)
                return;
            SettingsManager.Current.MainFontName = value == SystemFontChoice ? string.Empty : value;
            SettingsManager.Save();
            AppTypography.Apply(Application.Current, SettingsManager.Current);
            OnPropertyChanged(nameof(MainFontChoice));
        }
    }

    public int MainFontSize
    {
        get => SettingsManager.Current.MainFontSize;
        set
        {
            value = Math.Clamp(value, 10, 20);
            if (MainFontSize == value)
                return;
            SettingsManager.Current.MainFontSize = value;
            SettingsManager.Save();
            AppTypography.Apply(Application.Current, SettingsManager.Current);
            OnPropertyChanged(nameof(MainFontSize));
        }
    }

    public RelayCommand SaveFontProfileCommand { get; }
    public RelayCommand RestoreFontProfileCommand { get; }
    public string FontProfileStatus => fontProfileStatus;

    private void SaveFontProfile()
    {
        SettingsManager.Current.CaptureFontProfile();
        SettingsManager.Save();

        fontProfileStatus = "字体配置已保存";
        OnPropertyChanged(nameof(FontProfileStatus));
        RestoreFontProfileCommand.RaiseCanExecuteChanged();
    }

    private void RestoreFontProfile()
    {
        var settings = SettingsManager.Current;
        if (!settings.RestoreFontProfile())
            return;

        SettingsManager.Save();

        AppTypography.Apply(Application.Current, settings);
        mainFontChoices = null;
        OnPropertyChanged(nameof(MainFontChoices));
        OnPropertyChanged(nameof(MainFontChoice));
        OnPropertyChanged(nameof(MainFontSize));
        miniWidgetViewModel.NotifyFontSettingsRestored();
        fontProfileStatus = "已恢复保存的字体配置";
        OnPropertyChanged(nameof(FontProfileStatus));
    }

    public bool IsMiniWidgetTwoLines
    {
        get => miniWidgetViewModel.IsTwoLine;
        set
        {
            if (miniWidgetViewModel.IsTwoLine == value)
                return;
            miniWidgetViewModel.IsTwoLine = value;
            SettingsManager.Current.MiniWidgetTwoLines = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(IsMiniWidgetTwoLines));
            OnPropertyChanged(nameof(IsMiniWidgetSingleLine));
        }
    }

    public bool IsMiniWidgetSingleLine
    {
        get => !IsMiniWidgetTwoLines;
        set
        {
            if (value)
                IsMiniWidgetTwoLines = false;
        }
    }

    public double MiniWidgetTransparency
    {
        get => miniWidgetTransparency;
        set
        {
            if (miniWidgetTransparency.Equals(value))
                return;
            miniWidgetTransparency = value;
            SettingsManager.Current.MiniWidgetTransparentSlider = (int)Math.Round(value);
            SettingsManager.Save();
            miniWidgetService.RefreshAppearance(DarkMode, (int)Math.Round(value));
            OnPropertyChanged(nameof(MiniWidgetTransparency));
        }
    }

    /// <summary><see cref="MiniWidgetUsageFrom.ModeSession"/> or <see cref="MiniWidgetUsageFrom.ModeUsageFrom"/>.</summary>
    public int MiniWidgetTotalMode
    {
        get => miniWidgetTotalMode;
        set
        {
            value = MiniWidgetUsageFrom.NormalizeMode(value);
            if (miniWidgetTotalMode == value)
                return;
            miniWidgetTotalMode = value;
            SettingsManager.Current.MiniWidgetTotalMode = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(MiniWidgetTotalMode));
            OnPropertyChanged(nameof(IsMiniWidgetTotalSession));
            OnPropertyChanged(nameof(IsMiniWidgetTotalUsageFrom));
        }
    }

    public bool IsMiniWidgetTotalSession
    {
        get => MiniWidgetTotalMode == MiniWidgetUsageFrom.ModeSession;
        set
        {
            if (value)
                MiniWidgetTotalMode = MiniWidgetUsageFrom.ModeSession;
        }
    }

    public bool IsMiniWidgetTotalUsageFrom
    {
        get => MiniWidgetTotalMode == MiniWidgetUsageFrom.ModeUsageFrom;
        set
        {
            if (value)
                MiniWidgetTotalMode = MiniWidgetUsageFrom.ModeUsageFrom;
        }
    }

    /// <summary>
    /// The date the widget's "Usage from" total counts from, independent of the Summary page.
    /// Choosing today stores "follow today", so it rolls over at midnight.
    /// </summary>
    public DateTimeOffset? MiniWidgetUsageFromDate
    {
        get => EffectiveMiniWidgetUsageFromDate;
        set
        {
            var today = DateTime.Today;
            var chosen = MiniWidgetUsageFrom.Clamp((value ?? today).Date, today, SettingsManager.Current.HistoryRetentionDays);
            SetMiniWidgetUsageFromStored(MiniWidgetUsageFrom.ToStored(chosen, today));
        }
    }

    public DateTime EffectiveMiniWidgetUsageFromDate =>
        MiniWidgetUsageFrom.Resolve(miniWidgetUsageFromStored, DateTime.Today, SettingsManager.Current.HistoryRetentionDays);

    public bool MiniWidgetUsageFromFollowsToday => MiniWidgetUsageFrom.IsFollowToday(miniWidgetUsageFromStored);

    private void SetMiniWidgetUsageFromStored(string stored)
    {
        if (string.Equals(miniWidgetUsageFromStored, stored, StringComparison.Ordinal))
        {
            // The DatePicker may hold an unclamped value; push the effective date back to it.
            OnPropertyChanged(nameof(MiniWidgetUsageFromDate));
            return;
        }

        miniWidgetUsageFromStored = stored;
        SettingsManager.Current.MiniWidgetUsageFromDate = stored;
        SettingsManager.Save();
        OnPropertyChanged(nameof(MiniWidgetUsageFromDate));
    }

    /// <summary>Re-applies the retention limit to the widget's date after history was shortened.</summary>
    private void ClampMiniWidgetUsageFromDate()
    {
        if (MiniWidgetUsageFromFollowsToday)
            return;

        SetMiniWidgetUsageFromStored(MiniWidgetUsageFrom.ToStored(EffectiveMiniWidgetUsageFromDate, DateTime.Today));
    }

    public string[] NetworkTargets { get; } = ["Private", "Public", "Both"];

    public int SelectedNetworkTargetIndex
    {
        get => selectedNetworkTargetIndex;
        set
        {
            if (selectedNetworkTargetIndex == value)
                return;
            selectedNetworkTargetIndex = value;
            SettingsManager.Current.NetworkType = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(SelectedNetworkTargetIndex));
            OnPropertyChanged(nameof(IsNetworkTargetPrivate));
            OnPropertyChanged(nameof(IsNetworkTargetPublic));
            OnPropertyChanged(nameof(IsNetworkTargetBoth));
        }
    }

    public bool IsNetworkTargetPrivate
    {
        get => SelectedNetworkTargetIndex == 0;
        set
        {
            if (value)
                SelectedNetworkTargetIndex = 0;
        }
    }

    public bool IsNetworkTargetPublic
    {
        get => SelectedNetworkTargetIndex == 1;
        set
        {
            if (value)
                SelectedNetworkTargetIndex = 1;
        }
    }

    public bool IsNetworkTargetBoth
    {
        get => SelectedNetworkTargetIndex == 2;
        set
        {
            if (value)
                SelectedNetworkTargetIndex = 2;
        }
    }

    public string[] SpeedMagnitudes { get; } = ["自动", "千（K）", "兆（M）", "吉（G）"];

    public int SelectedSpeedMagnitudeIndex
    {
        get => selectedSpeedMagnitudeIndex;
        set
        {
            if (selectedSpeedMagnitudeIndex == value)
                return;
            selectedSpeedMagnitudeIndex = value;
            SettingsManager.Current.NetworkSpeedMagnitude = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(SelectedSpeedMagnitudeIndex));
        }
    }

    public string[] SpeedUnits { get; } = ["比特/秒（bps）", "字节/秒（Bps）"];

    public int SelectedSpeedUnitIndex
    {
        get => selectedSpeedUnitIndex;
        set
        {
            if (selectedSpeedUnitIndex == value)
                return;
            selectedSpeedUnitIndex = value;
            SettingsManager.Current.NetworkSpeedFormat = value;
            SettingsManager.Save();
            OnPropertyChanged(nameof(SelectedSpeedUnitIndex));
        }
    }

    public ObservableCollection<AdapterChoice> AdapterChoices { get; } = [];

    public AdapterChoice? SelectedAdapterChoice
    {
        get => selectedAdapterChoice;
        set
        {
            // The ComboBox clears its selection while the list is rebuilt; ApplyAdapterChoices restores it.
            if (isRebuildingAdapterChoices)
                return;

            if (value == null)
            {
                // Nothing to save; snap the ComboBox back to the current choice.
                OnPropertyChanged(nameof(SelectedAdapterChoice));
                return;
            }

            if (Equals(selectedAdapterChoice, value))
                return;

            selectedAdapterChoice = value;

            // An empty Id is Automatic. For a pinned adapter keep its real display name,
            // not the "(not connected)" label, so it can be shown again later.
            var settings = SettingsManager.Current;
            settings.NetworkAdapterId = value.Id;
            settings.NetworkAdapterName = value.Id.Length == 0
                ? string.Empty
                : adapterNames.GetValueOrDefault(value.Id, value.Label);
            SettingsManager.Save();

            IsPinnedAdapterMissing = value.Id.Length > 0 &&
                string.Equals(value.Id, missingAdapterId, StringComparison.OrdinalIgnoreCase);
            OnPropertyChanged(nameof(SelectedAdapterChoice));

            // Takes effect immediately: the capture service switches adapters or disconnects.
            networkCaptureService.RefreshAdapterSelection();
        }
    }

    /// <summary>
    /// True when a pinned adapter is saved but isn't currently available, i.e. the
    /// "(not connected)" choice is the selected one. Nothing is counted in that state.
    /// </summary>
    public bool IsPinnedAdapterMissing
    {
        get => isPinnedAdapterMissing;
        private set
        {
            if (isPinnedAdapterMissing == value)
                return;
            isPinnedAdapterMissing = value;
            OnPropertyChanged(nameof(IsPinnedAdapterMissing));
        }
    }

    /// <summary>
    /// Reloads the adapter list. Enumeration runs off the UI thread; the collection is rebuilt on it.
    /// </summary>
    public async void RefreshAdapterChoices()
    {
        // Only the latest refresh may rebuild the list, so a slow earlier one can't overwrite it.
        int version = ++adapterRefreshVersion;
        try
        {
            var adapters = await Task.Run(networkCaptureService.GetAvailableAdapters);
            Dispatcher.UIThread.Post(() =>
            {
                if (version == adapterRefreshVersion)
                    ApplyAdapterChoices(adapters, listIsKnown: true);
            });
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to refresh network adapter list", ex);
        }
    }

    /// <param name="listIsKnown">
    /// False for the placeholder list shown before the adapters were enumerated. A saved pinned adapter is then
    /// listed under its saved name rather than flagged "(not connected)", which isn't known yet.
    /// </param>
    private void ApplyAdapterChoices(IReadOnlyList<NetworkAdapterOption> adapters, bool listIsKnown)
    {
        var settings = SettingsManager.Current;
        var savedId = settings.NetworkAdapterId ?? string.Empty;

        var choices = new List<AdapterChoice> { new(string.Empty, "自动（推荐）") };
        adapterNames.Clear();
        foreach (var adapter in adapters)
        {
            choices.Add(new AdapterChoice(adapter.Id, adapter.DisplayName));
            adapterNames[adapter.Id] = adapter.DisplayName;
        }

        // A pinned adapter that isn't available stays selectable so the saved choice isn't lost.
        bool isPinnedAdapterListed = savedId.Length > 0 && adapterNames.ContainsKey(savedId);
        bool isMissing = listIsKnown && savedId.Length > 0 && !isPinnedAdapterListed;
        missingAdapterId = isMissing ? savedId : string.Empty;
        if (savedId.Length > 0 && !isPinnedAdapterListed)
        {
            var name = string.IsNullOrWhiteSpace(settings.NetworkAdapterName) ? savedId : settings.NetworkAdapterName;
            adapterNames[savedId] = name;
            choices.Add(new AdapterChoice(savedId, isMissing ? $"{name}（未连接）" : name));
        }

        var selected = choices.FirstOrDefault(c => string.Equals(c.Id, savedId, StringComparison.OrdinalIgnoreCase)) ?? choices[0];

        if (AdapterChoices.SequenceEqual(choices))
        {
            // Same Ids and labels: leave the collection alone, because rebuilding it closes an open dropdown.
            selected = AdapterChoices[choices.IndexOf(selected)];
            bool selectionChanged = !ReferenceEquals(selectedAdapterChoice, selected);
            selectedAdapterChoice = selected;
            if (selectionChanged)
                OnPropertyChanged(nameof(SelectedAdapterChoice));
        }
        else
        {
            isRebuildingAdapterChoices = true;
            try
            {
                AdapterChoices.Clear();
                foreach (var choice in choices)
                    AdapterChoices.Add(choice);

                selectedAdapterChoice = selected;
            }
            finally
            {
                isRebuildingAdapterChoices = false;
            }

            OnPropertyChanged(nameof(SelectedAdapterChoice));
        }

        IsPinnedAdapterMissing = isMissing;
    }

    public string[] RetentionOptions { get; } = HistoryRetention.Options.Select(o => o.Label).ToArray();

    public int SelectedRetentionIndex
    {
        get => selectedRetentionIndex;
        set
        {
            if (selectedRetentionIndex == value || value < 0 || value >= HistoryRetention.Options.Length)
                return;

            if (IsConfirmationOpen)
            {
                // Keyboard input can still reach the ComboBox behind the overlay; snap it back.
                OnPropertyChanged(nameof(SelectedRetentionIndex));
                return;
            }

            selectedRetentionIndex = value;
            NotifyRetentionSelectionChanged();

            var (label, newDays) = HistoryRetention.Options[value];
            if (!HistoryRetention.IsShorter(newDays, SettingsManager.Current.HistoryRetentionDays))
            {
                SaveRetention(newDays);
                return;
            }

            OpenConfirmation(
                $"超出 {label} 的历史用量将被永久删除。\n确定继续吗？",
                onConfirm: () =>
                {
                    SaveRetention(newDays);
                    ClampMiniWidgetUsageFromDate();
                    RetentionShortened?.Invoke();
                },
                onCancel: () =>
                {
                    selectedRetentionIndex = HistoryRetention.IndexOf(SettingsManager.Current.HistoryRetentionDays);
                    NotifyRetentionSelectionChanged();
                });
        }
    }

    public bool IsForeverRetentionSelected =>
        HistoryRetention.Options[selectedRetentionIndex].Days == HistoryRetention.Forever;

    public string ForeverRetentionWarning => foreverRetentionWarning;

    // Stats the database files, so it is computed when the selection changes rather than on every read.
    private static string BuildForeverRetentionWarning() =>
        "永久保留历史用量会使数据库持续增长" +
        $"（当前大小为 {ByteSizeFormatter.FormatBytes(UsageDatabase.GetDatabaseSizeBytes())}）。" +
        "可导出数据或缩短保留期限。";

    public ExportStatusViewModel ExportStatus { get; }

    public string VersionText { get; } = FormatVersion(Assembly.GetExecutingAssembly().GetName().Version);

    public bool IsCheckingForUpdates
    {
        get => isCheckingForUpdates;
        private set
        {
            if (isCheckingForUpdates == value)
                return;
            isCheckingForUpdates = value;
            OnPropertyChanged(nameof(IsCheckingForUpdates));
        }
    }

    public bool IsUpdateAvailable
    {
        get => isUpdateAvailable;
        private set
        {
            if (isUpdateAvailable == value)
                return;
            isUpdateAvailable = value;
            OnPropertyChanged(nameof(IsUpdateAvailable));
        }
    }

    public string UpdateStatusMessage
    {
        get => updateStatusMessage;
        private set
        {
            if (updateStatusMessage == value)
                return;
            updateStatusMessage = value;
            OnPropertyChanged(nameof(UpdateStatusMessage));
        }
    }

    public bool IsConfirmationOpen
    {
        get => isConfirmationOpen;
        private set
        {
            if (isConfirmationOpen == value)
                return;
            isConfirmationOpen = value;
            OnPropertyChanged(nameof(IsConfirmationOpen));
        }
    }

    public string ConfirmationMessage
    {
        get => confirmationMessage;
        private set
        {
            if (confirmationMessage == value)
                return;
            confirmationMessage = value;
            OnPropertyChanged(nameof(ConfirmationMessage));
        }
    }

    // Store (MSIX) builds are updated by the Microsoft Store, so the GitHub update check is hidden there.
    public bool ShowUpdateCheck { get; } = !AppPackage.IsPackaged;

    public ICommand ResetDataCommand { get; }
    public ICommand ExportAllCommand { get; }
    public ICommand CheckForUpdatesCommand { get; }
    public ICommand DownloadUpdateCommand { get; }
    public ICommand OpenRepositoryCommand { get; }
    public ICommand OpenReleasesCommand { get; }
    public ICommand OpenIssuesCommand { get; }
    public ICommand OpenUpstreamRepositoryCommand { get; }
    public ICommand OpenPrivacyPolicyCommand { get; }
    public ICommand OpenLicenseCommand { get; }
    public ICommand OpenSupportCommand { get; }
    public ICommand ConfirmCommand { get; }
    public ICommand CancelConfirmationCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? DeleteAllDataConfirmed;
    public event Action? RetentionShortened;

    public void SyncMiniWidgetVisibility(bool isVisible)
    {
        if (miniWidgetVisible == isVisible)
            return;

        miniWidgetVisible = isVisible;
        SettingsManager.Current.MiniWidgetVisibility = isVisible;
        SettingsManager.Save();
        OnPropertyChanged(nameof(MiniWidgetVisible));
    }

    private void ResetData()
    {
        if (IsConfirmationOpen)
            return;

        OpenConfirmation(
            "将永久删除所有网络的历史用量。\n确定继续吗？",
            onConfirm: () => DeleteAllDataConfirmed?.Invoke());
    }

    private void NotifyRetentionSelectionChanged()
    {
        if (IsForeverRetentionSelected)
            foreverRetentionWarning = BuildForeverRetentionWarning();

        OnPropertyChanged(nameof(SelectedRetentionIndex));
        OnPropertyChanged(nameof(IsForeverRetentionSelected));
        OnPropertyChanged(nameof(ForeverRetentionWarning));
    }

    private static string FormatVersion(Version? version) =>
        version == null ? string.Empty : $"{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}";

    private static void SaveRetention(int days)
    {
        SettingsManager.Current.HistoryRetentionDays = days;
        SettingsManager.Save();
    }

    private async Task ExportAllAsync()
    {
        if (isExporting)
            return;

        isExporting = true;
        ExportStatus.Clear();
        try
        {
            string? path = await fileSaveDialogService.PickSavePathAsync(
                "导出用量数据",
                $"OpenNetMeter-usage-{DateTime.Today:yyyyMMdd}",
                UsageExporter.FileTypes);
            if (string.IsNullOrWhiteSpace(path))
                return;

            ExportStatus.ShowProgress();
            int count = await UsageExporter.ExportAsync(UsageDatabase.ResolveDatabasePath(), path);
            ExportStatus.ShowSuccess(count, path);
        }
        catch (Exception ex)
        {
            EventLogger.Error("Error exporting usage data", ex);
            ExportStatus.ShowError();
        }
        finally
        {
            isExporting = false;
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        if (!ShowUpdateCheck)
            return;

        IsCheckingForUpdates = true;
        UpdateStatusMessage = "正在检查更新…";
        IsUpdateAvailable = false;
        downloadUrl = string.Empty;
        string statusMessage = string.Empty;

        const int minDisplayTimeMs = 2000;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            (Version? latestVersion, string? nextDownloadUrl) = await UpdateChecker.CheckForUpdatesAsync();
            if (latestVersion != null && nextDownloadUrl != null)
            {
                Version? currentVersion = Assembly.GetExecutingAssembly()?.GetName()?.Version;
                if (currentVersion != null && latestVersion > currentVersion)
                {
                    downloadUrl = nextDownloadUrl;
                    statusMessage = $"发现新版本 {latestVersion}。";
                    IsUpdateAvailable = true;
                }
                else
                {
                    statusMessage = "当前已是最新版本。";
                }
            }
            else
            {
                statusMessage = "检查更新失败。";
            }
        }
        catch (Exception ex)
        {
            statusMessage = "检查更新失败。";
            EventLogger.Error("Error checking for updates", ex);
        }
        finally
        {
            stopwatch.Stop();

            int remainingTime = minDisplayTimeMs - (int)stopwatch.ElapsedMilliseconds;
            if (remainingTime > 0)
            {
                await Task.Delay(remainingTime);
            }

            IsCheckingForUpdates = false;
            UpdateStatusMessage = statusMessage;
        }
    }

    private void DownloadUpdate()
    {
        if (!ShowUpdateCheck)
            return;

        if (string.IsNullOrWhiteSpace(downloadUrl))
        {
            UpdateStatusMessage = "当前没有可下载的更新。";
            return;
        }

        try
        {
            externalLinkService.Open(downloadUrl);
        }
        catch (Exception ex)
        {
            EventLogger.Error("Error launching update download URL", ex);
            UpdateStatusMessage = "无法打开更新下载链接。";
        }
    }

    private void OpenConfirmation(string message, Action onConfirm, Action? onCancel = null)
    {
        pendingConfirm = onConfirm;
        pendingCancel = onCancel;
        ConfirmationMessage = message;
        IsConfirmationOpen = true;
    }

    private void Confirm()
    {
        var action = pendingConfirm;
        CloseConfirmation();
        action?.Invoke();
    }

    private void CancelConfirmation()
    {
        var action = pendingCancel;
        CloseConfirmation();
        action?.Invoke();
    }

    private void CloseConfirmation()
    {
        pendingConfirm = null;
        pendingCancel = null;
        IsConfirmationOpen = false;
    }

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private sealed class NoOpExternalLinkService : IExternalLinkService
    {
        public void Open(string uri)
        {
        }
    }
}

