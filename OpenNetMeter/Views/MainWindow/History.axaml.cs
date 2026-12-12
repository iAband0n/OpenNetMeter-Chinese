using Avalonia.Controls;
using Avalonia.Interactivity;
using OpenNetMeter.ViewModels;

namespace OpenNetMeter.Views.MainWindowTabs;

public partial class HistoryView : UserControl
{
    public HistoryView()
    {
        InitializeComponent();
    }

    private async void DailyDetails_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: HistoryRowViewModel row } && DataContext is HistoryViewModel history)
            await history.ShowDailyDetailsAsync(row);
    }
}
