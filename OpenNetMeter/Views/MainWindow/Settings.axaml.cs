using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using OpenNetMeter.ViewModels;

namespace OpenNetMeter.Views.MainWindowTabs;

public partial class SettingsView : UserControl
{
    public static IValueConverter FontPreviewConverter { get; } =
        new FuncValueConverter<string, FontFamily>(name =>
            string.IsNullOrWhiteSpace(name) || name == SettingsViewModel.SystemFontChoice
                ? FontFamily.Default
                : new FontFamily(name));

    public SettingsView()
    {
        InitializeComponent();
    }
}
