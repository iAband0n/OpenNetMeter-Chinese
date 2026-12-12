using System.Text.Json.Nodes;
using OpenNetMeter.Properties;

namespace OpenNetMeter.Tests;

/// <summary>
/// The write behind SettingsManager.Save, through its path seam so the user's real settings.json is never touched.
/// (SaveInBackground itself always writes the real file, so it is covered only through LatestWinsRunnerTests, which
/// test the serialising and latest-wins behaviour it is built from. An unreadable existing file is not tested because
/// Save logs that to the real Windows Event Log.)
/// </summary>
public class SettingsSaveTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"onm-settings-{Guid.NewGuid():N}");

    public SettingsSaveTests()
    {
        Directory.CreateDirectory(directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string SettingsPath => Path.Combine(directory, "settings.json");

    [Fact]
    public void Save_WritesTheCurrentSettingsToTheGivenPath()
    {
        SettingsManager.Save(SettingsPath);

        var root = Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllText(SettingsPath)));
        Assert.Equal(SettingsManager.Current.WinWidth, root[nameof(AppSettings.WinWidth)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.MainFontName, root[nameof(AppSettings.MainFontName)]!.GetValue<string>());
        Assert.Equal(SettingsManager.Current.MainFontSize, root[nameof(AppSettings.MainFontSize)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.SavedMainFontName, root[nameof(AppSettings.SavedMainFontName)]!.GetValue<string>());
        Assert.Equal(SettingsManager.Current.SavedMainFontSize, root[nameof(AppSettings.SavedMainFontSize)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.SavedMiniWidgetFontName, root[nameof(AppSettings.SavedMiniWidgetFontName)]!.GetValue<string>());
        Assert.Equal(SettingsManager.Current.SavedMiniWidgetFontSize, root[nameof(AppSettings.SavedMiniWidgetFontSize)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.MiniWidgetHideAtScreenEdge, root[nameof(AppSettings.MiniWidgetHideAtScreenEdge)]!.GetValue<bool>());
        Assert.Equal((int)SettingsManager.Current.MiniWidgetDockEdge, root[nameof(AppSettings.MiniWidgetDockEdge)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.MiniWidgetTwoLines, root[nameof(AppSettings.MiniWidgetTwoLines)]!.GetValue<bool>());
        Assert.Equal(SettingsManager.Current.MiniWidgetFontName, root[nameof(AppSettings.MiniWidgetFontName)]!.GetValue<string>());
        Assert.Equal(SettingsManager.Current.MiniWidgetFontSize, root[nameof(AppSettings.MiniWidgetFontSize)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.MiniWidgetSymbolGap, root[nameof(AppSettings.MiniWidgetSymbolGap)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.MiniWidgetUnitGap, root[nameof(AppSettings.MiniWidgetUnitGap)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.MiniWidgetSingleLineGap, root[nameof(AppSettings.MiniWidgetSingleLineGap)]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.MiniWidgetUploadFirstSingleLine, root[nameof(AppSettings.MiniWidgetUploadFirstSingleLine)]!.GetValue<bool>());
        Assert.Equal(SettingsManager.Current.MiniWidgetUploadFirstTwoLines, root[nameof(AppSettings.MiniWidgetUploadFirstTwoLines)]!.GetValue<bool>());
        Assert.Equal(SettingsManager.Current.HistoryRetentionDays, root[nameof(AppSettings.HistoryRetentionDays)]!.GetValue<int>());
    }

    [Fact]
    public void FontProfile_RestoresBothFontChoicesAndSizes()
    {
        var settings = new AppSettings
        {
            MainFontName = "Arial",
            MainFontSize = 16,
            MiniWidgetFontName = "Consolas",
            MiniWidgetFontSize = 18
        };

        Assert.False(settings.RestoreFontProfile());
        settings.CaptureFontProfile();
        settings.MainFontName = "Tahoma";
        settings.MainFontSize = 12;
        settings.MiniWidgetFontName = "Segoe UI";
        settings.MiniWidgetFontSize = 10;
        settings.MiniWidgetSymbolGap = 2;

        Assert.True(settings.RestoreFontProfile());
        Assert.Equal(("Arial", 16, "Consolas", 18),
            (settings.MainFontName, settings.MainFontSize, settings.MiniWidgetFontName, settings.MiniWidgetFontSize));
        Assert.Equal(2, settings.MiniWidgetSymbolGap);
    }

    [Fact]
    public void Save_KeepsKeysItDoesNotKnow_AndReplacesTheOnesItDoes()
    {
        File.WriteAllText(SettingsPath, "{ \"FromANewerVersion\": 5, \"WinWidth\": -1 }");

        SettingsManager.Save(SettingsPath);

        var root = Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllText(SettingsPath)));
        Assert.Equal(5, root["FromANewerVersion"]!.GetValue<int>());
        Assert.Equal(SettingsManager.Current.WinWidth, root[nameof(AppSettings.WinWidth)]!.GetValue<int>());
    }

    [Fact]
    public async Task ConcurrentSaves_NeverInterleave_AndTheFileIsAlwaysWhole()
    {
        // Eight threads each save 25 times to the same file. If two writes could overlap, one would hit a sharing
        // violation or the file would end up truncated or mixed; serialised, every call succeeds.
        var failures = new List<Exception>();
        var threads = Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() =>
            {
                for (var i = 0; i < 25; i++)
                {
                    try
                    {
                        SettingsManager.Save(SettingsPath);
                    }
                    catch (Exception ex)
                    {
                        lock (failures)
                            failures.Add(ex);
                    }
                }
            }))
            .ToArray();

        await Task.WhenAll(threads);

        Assert.Empty(failures);
        var root = Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllText(SettingsPath)));
        Assert.True(root.ContainsKey(nameof(AppSettings.NetworkAdapterId)));
    }
}
