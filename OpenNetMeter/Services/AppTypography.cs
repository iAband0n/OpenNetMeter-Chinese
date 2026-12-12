using Avalonia;
using Avalonia.Media;
using OpenNetMeter.Properties;

namespace OpenNetMeter.Services;

internal static class AppTypography
{
    public static void Apply(Application? application, AppSettings settings)
    {
        if (application is null)
            return;

        var resources = application.Resources;
        var scale = (double)settings.MainFontSize / AppSettings.DefaultMainFontSize;
        resources["AppFontFamily"] = string.IsNullOrWhiteSpace(settings.MainFontName)
            ? FontFamily.Default
            : new FontFamily(settings.MainFontName);
        resources["AppFontSize"] = (double)settings.MainFontSize;
        resources["FontSize2Xs"] = 9 * scale;
        resources["FontSizeXs"] = 10 * scale;
        resources["FontSizeSm"] = 11 * scale;
        resources["FontSizeMd"] = 12 * scale;
        resources["FontSizeLg"] = 13 * scale;
        resources["FontSizeTitle"] = 30 * scale;
    }
}
