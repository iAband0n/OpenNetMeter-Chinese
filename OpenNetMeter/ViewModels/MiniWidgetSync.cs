using System;
using OpenNetMeter.Utilities;

namespace OpenNetMeter.ViewModels;

/// <summary>The mini widget's speed and cumulative usage text.</summary>
internal readonly record struct MiniWidgetTexts(
    MiniWidgetSpeed DownloadSpeed,
    MiniWidgetSpeed UploadSpeed,
    string UsageFromMenuHeader,
    string TotalCaption,
    string TotalDownloadText,
    string TotalUploadText);

/// <summary>
/// Keeps the mini widget's texts in step with the Summary view model, once per flush. The widget is on screen
/// whenever the app runs, so unlike the Summary page's own bindings it must not depend on the main window being
/// visible: the Summary holds back its property notifications while the window is hidden, and this follows the
/// per-flush <see cref="SummaryViewModel.Flushed"/> event instead (plus <see cref="SummaryViewModel.WidgetStateChanged"/>
/// for the changes that happen between flushes).
/// </summary>
internal sealed class MiniWidgetSync : IDisposable
{
    private readonly SummaryViewModel summary;
    private readonly Func<bool> isUsageFromTotal;
    private readonly Action<MiniWidgetTexts> apply;

    public MiniWidgetSync(SummaryViewModel summary, Func<bool> isUsageFromTotal, Action<MiniWidgetTexts> apply)
    {
        this.summary = summary;
        this.isUsageFromTotal = isUsageFromTotal;
        this.apply = apply;
        summary.Flushed += OnSummaryChanged;
        summary.WidgetStateChanged += OnSummaryChanged;
    }

    public void Dispose()
    {
        summary.Flushed -= OnSummaryChanged;
        summary.WidgetStateChanged -= OnSummaryChanged;
    }

    /// <summary>Reads the Summary's current values and hands them to the widget.</summary>
    public void Sync()
    {
        var fromDate = summary.WidgetUsageFromDate;
        var fromToday = fromDate == DateTime.Today;
        var fromDateText = DisplayDateFormat.Date(fromDate);
        var menuHeader = fromToday ? "今日用量" : $"自 {fromDateText} 起";
        var download = MiniWidgetSpeed.Format(summary.DownloadBytesPerSecond);
        var upload = MiniWidgetSpeed.Format(summary.UploadBytesPerSecond);

        if (isUsageFromTotal())
        {
            apply(new MiniWidgetTexts(
                download,
                upload,
                menuHeader,
                fromToday ? "今日累计" : $"{fromDateText}起累计",
                summary.WidgetUsageDownloadText,
                summary.WidgetUsageUploadText));
            return;
        }

        apply(new MiniWidgetTexts(
            download,
            upload,
            menuHeader,
            "本次会话累计",
            summary.CurrentSessionDownloadText,
            summary.CurrentSessionUploadText));
    }

    private void OnSummaryChanged(object? sender, EventArgs e) => Sync();
}
