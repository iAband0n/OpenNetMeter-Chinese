using OpenNetMeter.PlatformAbstractions;
using OpenNetMeter.Services;
using OpenNetMeter.ViewModels;

namespace OpenNetMeter.Tests;

/// <summary>
/// The mini widget is on screen whenever the app runs, so it follows the Summary's per-flush event rather than the
/// property changes the Summary holds back while the main window is hidden: one sync per flush, however many
/// properties changed and whatever the window is doing.
/// </summary>
public class MiniWidgetSyncTests
{
    private sealed class NoLinks : IExternalLinkService
    {
        public void Open(string uri) { }
    }

    private sealed class FakeCapture : INetworkCaptureService
    {
        public event EventHandler<NetworkSnapshotChangedEventArgs>? NetworkChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<NetworkTrafficBatchEventArgs>? TrafficBatchObserved;

        public NetworkSnapshotChangedEventArgs? CurrentSnapshot => null;

        public void Start() { }
        public void Stop() { }
        public IReadOnlyList<NetworkAdapterOption> GetAvailableAdapters() => [];
        public void RefreshAdapterSelection() { }
        public void Dispose() { }

        public void RaiseBatch(params ProcessTraffic[] traffic) =>
            TrafficBatchObserved?.Invoke(this, new NetworkTrafficBatchEventArgs(traffic));
    }

    private sealed class Harness
    {
        private readonly List<Action> posted = [];

        public Harness(bool usageFromTotal = false)
        {
            UsageFromTotal = usageFromTotal;
            Summary = new SummaryViewModel(
                Capture,
                new PlaceholderProcessIconService(),
                new NoLinks(),
                new PlaceholderFileSaveDialogService(),
                new PlaceholderFileRevealService(),
                posted.Add,
                () => 1_000_000,
                startFallbackTimer: false,
                (_, _, _) => (1_000, 200),
                (_, _, _) => []);
            Sync = new MiniWidgetSync(Summary, () => UsageFromTotal, Synced.Add);
        }

        public FakeCapture Capture { get; } = new();
        public SummaryViewModel Summary { get; }
        public MiniWidgetSync Sync { get; }
        public bool UsageFromTotal { get; set; }
        public List<MiniWidgetTexts> Synced { get; } = [];

        public void Flush(params ProcessTraffic[] traffic)
        {
            Capture.RaiseBatch(traffic);
            var toRun = posted.ToArray();
            posted.Clear();
            foreach (var action in toRun)
                action();
        }
    }

    private static string Bytes(long bytes) => ByteSizeFormatter.FormatBytes(bytes);

    [Fact]
    public void SyncsOncePerFlush_NotOncePerChangedProperty()
    {
        var h = new Harness();

        h.Flush(new ProcessTraffic("chrome", 100, 10));
        Assert.Single(h.Synced);

        h.Flush(new ProcessTraffic("chrome", 200, 20));
        h.Flush();
        Assert.Equal(3, h.Synced.Count);
    }

    [Fact]
    public void KeepsSyncingEveryFlushWhileThePageAndStatusBarAreInactive()
    {
        var h = new Harness();
        h.Summary.SetUiActive(false);
        h.Summary.SetSpeedActive(false);
        var summaryNotifications = 0;
        h.Summary.PropertyChanged += (_, _) => summaryNotifications++;

        h.Flush(new ProcessTraffic("chrome", 100, 10));
        h.Flush(new ProcessTraffic("chrome", 50, 5));
        h.Flush();

        // The Summary said nothing, yet the widget was updated for every flush.
        Assert.Equal(0, summaryNotifications);
        Assert.Equal(3, h.Synced.Count);
        Assert.Equal(MiniWidgetSpeed.Format(0), h.Synced[2].DownloadSpeed);
        Assert.Equal(Bytes(150), h.Synced[2].TotalDownloadText);
        Assert.Equal(Bytes(15), h.Synced[2].TotalUploadText);
    }

    [Fact]
    public void HoverShowsAllMonitoredProcessesAndKeepsIdleRowsAlphabetical()
    {
        var h = new Harness();
        h.Summary.SetUiActive(false);
        var widget = new MiniWidgetViewModel();
        widget.SetProcessSource(h.Summary.ActiveProcesses);
        h.Summary.Flushed += (_, _) => widget.RefreshLiveProcesses();
        h.Summary.WidgetStateChanged += (_, _) => widget.RefreshLiveProcesses();

        h.Flush(new ProcessTraffic("Zulu", 99_999, 0), new ProcessTraffic("alpha", 0, 9));
        h.Flush(
            new ProcessTraffic("a", 1, 0),
            new ProcessTraffic("b", 2, 0),
            new ProcessTraffic("c", 3, 0),
            new ProcessTraffic("d", 4, 0),
            new ProcessTraffic("e", 5, 0),
            new ProcessTraffic("upload-only", 0, 10),
            new ProcessTraffic("both", 8, 6));

        Assert.Empty(widget.LiveProcesses);
        widget.SetProcessDetailsVisible(true);
        Assert.True(widget.HasLiveProcesses);
        Assert.Equal(["both", "e", "d", "c", "b", "a", "upload-only", "alpha", "Zulu"],
            widget.LiveProcesses.Select(row => row.Name));
        var both = widget.LiveProcesses[0];
        Assert.Equal(MiniWidgetSpeed.Format(8).Text, both.DownloadSpeed);
        Assert.Equal(MiniWidgetSpeed.Format(6).Text, both.UploadSpeed);

        widget.SortProcessesCommand.Execute("Download");
        Assert.Equal(["upload-only", "a", "b", "c", "d", "e", "both", "alpha", "Zulu"],
            widget.LiveProcesses.Select(row => row.Name));
        widget.SortProcessesCommand.Execute("Upload");
        Assert.Equal(["upload-only", "both", "a", "b", "c", "d", "e", "alpha", "Zulu"],
            widget.LiveProcesses.Select(row => row.Name));
        widget.SortProcessesCommand.Execute("Upload");
        Assert.Equal(["a", "b", "c", "d", "e", "both", "upload-only", "alpha", "Zulu"],
            widget.LiveProcesses.Select(row => row.Name));
        widget.SortProcessesCommand.Execute("Name");
        Assert.Equal(["a", "alpha", "b", "both", "c", "d", "e", "upload-only", "Zulu"],
            widget.LiveProcesses.Select(row => row.Name));
        widget.SortProcessesCommand.Execute("Name");
        Assert.Equal(["Zulu", "upload-only", "e", "d", "c", "both", "b", "alpha", "a"],
            widget.LiveProcesses.Select(row => row.Name));

        widget.SortProcessesCommand.Execute("Download");
        h.Flush();
        Assert.Equal(["a", "alpha", "b", "both", "c", "d", "e", "upload-only", "Zulu"],
            widget.LiveProcesses.Select(row => row.Name));
        Assert.Same(both, widget.LiveProcesses[3]);
        Assert.Equal(MiniWidgetSpeed.Format(0).Text, both.DownloadSpeed);

        h.Summary.ClearOnDisconnect();
        Assert.Empty(widget.LiveProcesses);
        Assert.False(widget.HasLiveProcesses);
    }

    [Fact]
    public void HoverIncludesRunningProcessesThatHaveNeverUsedTheNetwork()
    {
        var h = new Harness();
        var widget = new MiniWidgetViewModel();
        widget.SetProcessSource(h.Summary.ActiveProcesses);
        h.Summary.Flushed += (_, _) => widget.RefreshLiveProcesses();
        h.Flush(new ProcessTraffic("exited", 100, 0));
        h.Flush(new ProcessTraffic("browser.exe", 50, 0));
        h.Summary.SetRunningProcessNames(["browser", "Zulu", "alpha"]);

        widget.SetProcessDetailsVisible(true);
        Assert.Equal(["browser.exe", "alpha", "Zulu"], widget.LiveProcesses.Select(row => row.Name));
        Assert.Equal(MiniWidgetSpeed.Format(50).Text, widget.LiveProcesses[0].DownloadSpeed);
        Assert.Equal(MiniWidgetSpeed.Format(0).Text, widget.LiveProcesses[1].DownloadSpeed);

        h.Flush(new ProcessTraffic("short-lived", 25, 0));
        Assert.Equal(["short-lived", "alpha", "browser.exe", "Zulu"], widget.LiveProcesses.Select(row => row.Name));
    }

    [Fact]
    public void SessionMode_ShowsTheSessionTotals()
    {
        var h = new Harness(usageFromTotal: false);

        h.Flush(new ProcessTraffic("chrome", 100, 10));

        var texts = Assert.Single(h.Synced);
        Assert.Equal("本次会话累计", texts.TotalCaption);
        Assert.Equal(Bytes(100), texts.TotalDownloadText);
        Assert.Equal(Bytes(10), texts.TotalUploadText);
        Assert.Equal(MiniWidgetSpeed.Format(100), texts.DownloadSpeed);
        Assert.Equal(MiniWidgetSpeed.Format(10), texts.UploadSpeed);
        var (number, unit) = SummaryViewModel.FormatSpeedParts(100);
        Assert.Equal($"{number} {unit}/s", texts.DownloadSpeed.Text);
    }

    [Fact]
    public void UsageFromMode_ShowsTheWidgetTotalAndWordsItByDate()
    {
        var h = new Harness(usageFromTotal: true);

        h.Flush(new ProcessTraffic("chrome", 100, 10));

        var texts = Assert.Single(h.Synced);
        Assert.Equal(h.Summary.WidgetUsageDownloadText, texts.TotalDownloadText);
        Assert.Equal(h.Summary.WidgetUsageUploadText, texts.TotalUploadText);
        Assert.Equal("今日累计", texts.TotalCaption);
        Assert.Equal("今日用量", texts.UsageFromMenuHeader);

        h.Summary.SetWidgetUsageFrom(DateTime.Today.AddDays(-3), followToday: false);
        var last = h.Synced[^1];
        var date = DateTime.Today.AddDays(-3);
        Assert.Equal($"{date:yyyy年M月d日}起累计", last.TotalCaption);
        Assert.Equal($"自 {date:yyyy年M月d日} 起", last.UsageFromMenuHeader);
    }

    [Fact]
    public async Task ARebasedWidgetTotal_SyncsOnceWithoutWaitingForTheNextFlush()
    {
        var h = new Harness(usageFromTotal: true);

        h.Summary.SetActiveAdapter("Wi-Fi");
        await h.Summary.PendingUsageReads;
        Assert.Empty(h.Synced);

        // The read's result is applied by the post to the UI thread.
        h.Flush();
        // (the flush above ran the posted result and then its own flush)
        Assert.Equal(2, h.Synced.Count);
        Assert.Equal(Bytes(1_000), h.Synced[0].TotalDownloadText);
    }

    [Fact]
    public void ClearOnDisconnect_ResetsTheWidget()
    {
        var h = new Harness();
        h.Flush(new ProcessTraffic("chrome", 100, 10));
        h.Synced.Clear();

        h.Summary.ClearOnDisconnect();

        var texts = Assert.Single(h.Synced);
        Assert.Equal(Bytes(0), texts.TotalDownloadText);
    }

    [Fact]
    public void Dispose_StopsSyncing()
    {
        var h = new Harness();
        h.Flush(new ProcessTraffic("chrome", 100, 10));
        Assert.Single(h.Synced);

        h.Sync.Dispose();
        h.Flush(new ProcessTraffic("chrome", 100, 10));
        h.Summary.ClearOnDisconnect();

        Assert.Single(h.Synced);
    }

    [Fact]
    public void SummaryPropertyChanges_DoNotSyncTheWidget_OnTheirOwn()
    {
        var h = new Harness();
        h.Summary.SetUiActive(false);
        h.Summary.SetUiActive(true);
        h.Summary.SetSpeedActive(false);
        h.Summary.SetSpeedActive(true);

        // Reactivating raises property changes (which the page needs) but they are not a reason to re-sync.
        Assert.Empty(h.Synced);
    }
}
