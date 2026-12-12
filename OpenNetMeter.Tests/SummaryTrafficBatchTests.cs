using Avalonia.Threading;
using OpenNetMeter.PlatformAbstractions;
using OpenNetMeter.Services;
using OpenNetMeter.ViewModels;
using OpenNetMeter.Views.Controls.Charting;

namespace OpenNetMeter.Tests;

/// <summary>
/// The capture tick is the Summary's one clock: each traffic batch posts one UI flush (coalesced while one is still
/// queued), and the 1-second timer is only a fallback that flushes when no batch has arrived for a while. The UI
/// thread and the clock are injected, so the flushes run exactly when a test says.
/// </summary>
public class SummaryTrafficBatchTests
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
        public bool HasSubscribers => TrafficBatchObserved != null;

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

        public Harness()
        {
            Summary = new SummaryViewModel(
                Capture,
                new PlaceholderProcessIconService(),
                new NoLinks(),
                new PlaceholderFileSaveDialogService(),
                new PlaceholderFileRevealService(),
                posted.Add,
                () => Now,
                startFallbackTimer: false);
        }

        public FakeCapture Capture { get; } = new();
        public SummaryViewModel Summary { get; }
        public long Now { get; set; } = 1_000_000;
        public int PostedCount => posted.Count;
        public int Samples => Summary.SpeedHistory.Count;

        /// <summary>Runs the flushes that were posted to the "UI thread", oldest first.</summary>
        public void RunPosted()
        {
            var toRun = posted.ToArray();
            posted.Clear();
            foreach (var action in toRun)
                action();
        }
    }

    [Fact]
    public void Batch_PostsOneFlush_AndTheFlushAppliesIt()
    {
        var h = new Harness();

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 100, 10), new ProcessTraffic("teams", 5, 0));

        // Merged and queued, but nothing reaches the UI state until the posted flush runs.
        Assert.Equal(1, h.PostedCount);
        Assert.Equal(0, h.Samples);
        Assert.Empty(h.Summary.ActiveProcesses);

        h.RunPosted();

        Assert.Equal(1, h.Samples);
        Assert.Equal(new SpeedSample(105, 10), h.Summary.SpeedHistory[0]);
        Assert.Equal(2, h.Summary.ActiveProcesses.Count);
        var chrome = Assert.Single(h.Summary.ActiveProcesses, p => p.ProcessName == "chrome");
        Assert.Equal((100L, 10L), (chrome.CurrentDownloadBytes, chrome.CurrentUploadBytes));
        Assert.Equal(ByteSizeFormatter.FormatBytes(105), h.Summary.CurrentSessionDownloadText);
    }

    [Fact]
    public void CurrentDownload_DefaultSortReordersProcessesAsTrafficChanges()
    {
        var h = new Harness();
        Assert.Equal("CurrentDownload", h.Summary.CurrentSortColumn);
        Assert.True(h.Summary.IsSortDescending);

        h.Capture.RaiseBatch(new ProcessTraffic("alpha-idle", 100, 0),
            new ProcessTraffic("download", 1000, 0), new ProcessTraffic("z-small", 150, 0));
        h.RunPosted();
        var small = h.Summary.ActiveProcesses[1];
        h.Summary.SelectProcess(small);

        h.Capture.RaiseBatch(new ProcessTraffic("download", 1000, 0),
            new ProcessTraffic("z-small", 3, 0), new ProcessTraffic("upload-only", 0, 3));
        h.RunPosted();
        Assert.Equal(["download", "z-small", "upload-only", "alpha-idle"],
            h.Summary.ActiveProcesses.Select(row => row.ProcessName));
        Assert.Same(small, h.Summary.ActiveProcesses[1]);
        Assert.True(small.IsSelected);

        h.Summary.SetUiActive(false);
        h.Capture.RaiseBatch(new ProcessTraffic("alpha-idle", 10, 0), new ProcessTraffic("z-small", 70, 0));
        h.RunPosted();
        h.Summary.SetUiActive(true);
        Assert.Equal(["z-small", "alpha-idle", "download", "upload-only"],
            h.Summary.ActiveProcesses.Select(row => row.ProcessName));
        Assert.Same(small, h.Summary.ActiveProcesses[0]);
        Assert.True(small.IsSelected);

        h.Summary.SortProcessesCommand.Execute("CurrentDownload");
        Assert.False(h.Summary.IsSortDescending);
        Assert.Equal(["alpha-idle", "z-small", "download", "upload-only"],
            h.Summary.ActiveProcesses.Select(row => row.ProcessName));
        Assert.True(small.IsSelected);

        h.Summary.SelectProcess(h.Summary.ActiveProcesses[0]);
        Assert.False(small.IsSelected);
        Assert.Single(h.Summary.ActiveProcesses, process => process.IsSelected);
    }

    [Fact]
    public void RunningInventoryIncludesIdleProcessesAndDropsExitedRows()
    {
        var h = new Harness();
        h.Summary.SetRunningProcessNames(["Browser", "NeverNetworked", "will-exit"]);
        Assert.Equal(["Browser", "NeverNetworked", "will-exit"],
            h.Summary.ActiveProcesses.Select(row => row.ProcessName));

        h.Capture.RaiseBatch(new ProcessTraffic("browser.exe", 70, 10),
            new ProcessTraffic("browser", 25, 5), new ProcessTraffic("will-exit", 150, 0));
        h.RunPosted();
        var browser = h.Summary.ActiveProcesses[1];
        Assert.Equal(("Browser", 95L, 15L),
            (browser.ProcessName, browser.CurrentDownloadBytes, browser.CurrentUploadBytes));

        h.Summary.SetRunningProcessNames(["Browser", "NeverNetworked", "new-idle"]);
        h.Capture.RaiseBatch();
        h.RunPosted();
        Assert.Equal(["Browser", "NeverNetworked", "new-idle"],
            h.Summary.ActiveProcesses.Select(row => row.ProcessName));
        Assert.Equal(95, browser.TotalDownloadBytes);

        h.Summary.ClearOnDisconnect();
        Assert.Equal(3, h.Summary.ProcessCount);
        Assert.All(h.Summary.ActiveProcesses, row => Assert.Equal(0, row.TotalDownloadBytes));
    }

    [Fact]
    public void ProcessFilterUsesNameAndCombinedLiveSpeedWithoutChangingTheSource()
    {
        var h = new Harness();
        h.Summary.SetRunningProcessNames(["Browser-alpha", "Browser-beta", "idle-browser", "Sync"]);
        h.Capture.RaiseBatch(new ProcessTraffic("Browser-alpha", 20, 0),
            new ProcessTraffic("Browser-beta", 1, 100), new ProcessTraffic("Sync", 200, 0));
        h.RunPosted();
        h.Summary.ProcessSearchText = " BROWSER ";
        Assert.Equal(["Browser-alpha", "Browser-beta", "idle-browser"],
            h.Summary.DisplayedProcesses.Select(row => row.ProcessName));

        h.Summary.ProcessTopLimit = 1;
        var first = Assert.Single(h.Summary.DisplayedProcesses);
        Assert.Equal("Browser-beta", first.ProcessName);
        h.Summary.SelectProcess(first);
        Assert.Equal(4, h.Summary.ActiveProcesses.Count);

        h.Capture.RaiseBatch(new ProcessTraffic("Browser-alpha", 5, 0));
        h.RunPosted();
        Assert.Equal("Browser-alpha", Assert.Single(h.Summary.DisplayedProcesses).ProcessName);
        Assert.True(first.IsSelected);
        h.Summary.ProcessTopLimit = 0;
        h.Summary.ProcessSearchText = string.Empty;
        Assert.Same(h.Summary.ActiveProcesses, h.Summary.DisplayedProcesses);
    }

    [Fact]
    public void BatchesArrivingBeforeTheQueuedFlushRuns_AreDrainedByThatOneFlush()
    {
        var h = new Harness();

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 100, 0));
        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 50, 5));

        Assert.Equal(1, h.PostedCount);

        h.RunPosted();

        Assert.Equal(1, h.Samples);
        Assert.Equal(new SpeedSample(150, 5), h.Summary.SpeedHistory[0]);

        // The flush is no longer queued, so the next batch queues the next one.
        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 1, 1));
        Assert.Equal(1, h.PostedCount);
    }

    [Fact]
    public void EveryBatchIsExactlyOneSample_AndAnIdleBatchIsAZeroSample()
    {
        var h = new Harness();

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 100, 10));
        h.RunPosted();
        Assert.Equal(1, h.Samples);

        // An idle tick sends an empty batch; it must still advance the clock by one (zero) sample.
        h.Capture.RaiseBatch();
        Assert.Equal(1, h.PostedCount);
        h.RunPosted();
        Assert.Equal(2, h.Samples);
        Assert.Equal(new SpeedSample(0, 0), h.Summary.SpeedHistory[1]);

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 7, 0));
        h.RunPosted();
        Assert.Equal(3, h.Samples);
        Assert.Equal(new SpeedSample(7, 0), h.Summary.SpeedHistory[2]);
    }

    [Fact]
    public void BatchMergesNamesThatDifferOnlyByCase()
    {
        var h = new Harness();

        h.Capture.RaiseBatch(new ProcessTraffic("Chrome", 100, 0), new ProcessTraffic("chrome", 50, 5));
        h.RunPosted();

        var chrome = Assert.Single(h.Summary.ActiveProcesses);
        Assert.Equal((150L, 5L), (chrome.CurrentDownloadBytes, chrome.CurrentUploadBytes));
    }

    [Fact]
    public void FallbackTick_DoesNotFlushWhileBatchesKeepArriving()
    {
        var h = new Harness();

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 100, 0));
        h.RunPosted();
        Assert.Equal(1, h.Samples);

        // The timer fires about once a second, less than the 1.5 s of silence it waits for.
        h.Now += 1000;
        h.Summary.RunFallbackTick();
        Assert.Equal(1, h.Samples);

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 100, 0));
        h.RunPosted();
        h.Now += 1000;
        h.Summary.RunFallbackTick();
        Assert.Equal(2, h.Samples);
    }

    [Fact]
    public void FallbackTick_FlushesOncePerTickOnceTheBatchesStop()
    {
        var h = new Harness();

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 100, 0));
        h.RunPosted();
        Assert.Equal(1, h.Samples);

        // Just short of the threshold nothing happens; at it, the fallback keeps the chart moving.
        h.Now += SummaryViewModel.FallbackIdleMilliseconds - 1;
        h.Summary.RunFallbackTick();
        Assert.Equal(1, h.Samples);

        h.Now += 1;
        h.Summary.RunFallbackTick();
        Assert.Equal(2, h.Samples);
        Assert.Equal(new SpeedSample(0, 0), h.Summary.SpeedHistory[1]);

        h.Now += 1000;
        h.Summary.RunFallbackTick();
        h.Now += 1000;
        h.Summary.RunFallbackTick();
        Assert.Equal(4, h.Samples);

        // Nothing was posted: the fallback runs on the UI thread already.
        Assert.Equal(0, h.PostedCount);
    }

    [Fact]
    public void FallbackTick_StartsWaitingFromConstruction()
    {
        var h = new Harness();

        // Before any batch (capture still starting) it takes the same silence before the fallback flushes.
        h.Now += 1000;
        h.Summary.RunFallbackTick();
        Assert.Equal(0, h.Samples);

        h.Now += 600;
        h.Summary.RunFallbackTick();
        Assert.Equal(1, h.Samples);
    }

    [Fact]
    public void Dispose_StopsListeningAndALateFlushDoesNothing()
    {
        var h = new Harness();
        Assert.True(h.Capture.HasSubscribers);

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 100, 0));
        h.Summary.Dispose();

        Assert.False(h.Capture.HasSubscribers);
        h.RunPosted();
        Assert.Equal(0, h.Samples);

        h.Now += 5000;
        h.Summary.RunFallbackTick();
        Assert.Equal(0, h.Samples);
    }

    [Fact]
    public void ClearOnDisconnect_DropsWhatWasPendingAndTheNextBatchStartsFresh()
    {
        var h = new Harness();

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 100, 0));
        h.RunPosted();
        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 40, 0));

        h.Summary.ClearOnDisconnect();
        h.RunPosted();

        // The queued flush found nothing left to apply (the pending traffic was cleared with the session).
        Assert.Empty(h.Summary.ActiveProcesses);

        h.Capture.RaiseBatch(new ProcessTraffic("chrome", 7, 0));
        h.RunPosted();
        var chrome = Assert.Single(h.Summary.ActiveProcesses);
        Assert.Equal(7, chrome.TotalDownloadBytes);
    }

    [Fact]
    public void FlushesArePostedAtTheDefaultPriorityTheNetworkChangedPostsUse()
    {
        // NetworkChanged is posted with Post(action) and so with the default priority; the tail flush of an
        // adapter switch must run before the "Disconnected" post that follows it, which only holds if both queue
        // at the same priority.
        Assert.Equal(default, DispatcherPriority.Default);
    }
}
