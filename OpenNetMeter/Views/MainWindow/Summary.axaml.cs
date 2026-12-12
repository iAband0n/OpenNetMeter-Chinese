using Avalonia.Controls;
using Avalonia.Input;
using OpenNetMeter.ViewModels;
using OpenNetMeter.Views.Controls;

namespace OpenNetMeter.Views.MainWindowTabs;

public partial class SummaryView : UserControl
{
    private readonly ProcessContextMenu processMenu = new();

    public SummaryView()
    {
        InitializeComponent();
    }

    private void ProcessRow_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control row && row.DataContext is SummaryProcessRowViewModel process &&
            e.GetCurrentPoint(row).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed &&
            DataContext is SummaryViewModel summary)
        {
            summary.SelectProcess(process);
        }
    }

    private void ProcessRow_ContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control { DataContext: SummaryProcessRowViewModel process })
            return;

        processMenu.Close();
        processMenu.ProcessName = process.ProcessName;
        processMenu.SearchCommand = process.SearchProcessCommand;
        processMenu.Placement = e.TryGetPosition(ProcessList, out _) ? PlacementMode.Pointer : PlacementMode.Bottom;
        // Anchor to the list so a row recycling or moving cannot dismiss the menu.
        processMenu.Open(ProcessList);
        e.Handled = true;
    }
}
