namespace OpenNetMeter.Models;

/// <summary>
/// Wording for the warning shown when a pinned adapter is selected but not connected.
/// Pure logic so it can be unit tested without the view models.
/// </summary>
internal static class PinnedAdapterStatus
{
    private const string FallbackAdapterName = "选定的适配器";

    /// <summary>
    /// Returns the warning text, or an empty string when there is nothing to warn about:
    /// automatic selection (no pinned adapter) or the network is connected.
    /// </summary>
    public static string GetWarningText(string? pinnedAdapterId, string? pinnedAdapterName, bool isConnected)
    {
        if (string.IsNullOrEmpty(pinnedAdapterId) || isConnected)
            return string.Empty;

        var name = string.IsNullOrWhiteSpace(pinnedAdapterName) ? FallbackAdapterName : pinnedAdapterName;
        return $"适配器“{name}”已断开，已暂停统计";
    }
}
