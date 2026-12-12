using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenNetMeter.ViewModels;

namespace OpenNetMeter.Views;

public partial class MiniWidgetWindow : Window
{
    private readonly Border widgetChrome;
    private readonly Border processDetailsChrome;
    private readonly Popup processDetailsPopup;
    private readonly DispatcherTimer openTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly DispatcherTimer closeTimer = new() { Interval = TimeSpan.FromMilliseconds(230) };
    private IPointer? exitingPointer;
    private MiniWidgetViewModel? appearance;
    private IPointer? dragPointer;
    private PixelPoint dragOrigin;
    private PixelPoint windowOrigin;
    private bool lastPressMovedWindow;

    public MiniWidgetWindow()
    {
        InitializeComponent();
        widgetChrome = this.FindControl<Border>("WidgetChrome")!;
        processDetailsChrome = this.FindControl<Border>("ProcessDetailsChrome")!;
        processDetailsPopup = this.FindControl<Popup>("ProcessDetailsPopup")!;
        openTimer.Tick += OpenTimer_Tick;
        closeTimer.Tick += CloseTimer_Tick;
    }

    internal void CloseProcessDetails()
    {
        openTimer.Stop();
        closeTimer.Stop();
        exitingPointer = null;
        processDetailsPopup.IsOpen = false;
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    protected override void OnClosed(EventArgs e)
    {
        CloseProcessDetails();
        ReleaseDrag();
        if (appearance is not null)
            appearance.PropertyChanged -= Appearance_PropertyChanged;
        base.OnClosed(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (appearance is not null)
            appearance.PropertyChanged -= Appearance_PropertyChanged;

        appearance = DataContext as MiniWidgetViewModel;
        if (appearance is not null)
        {
            appearance.PropertyChanged += Appearance_PropertyChanged;
            UpdateSpeedColumnWidths(appearance);
        }
    }

    private void Appearance_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (appearance is not null && e.PropertyName is nameof(MiniWidgetViewModel.WidgetFontFamily)
            or nameof(MiniWidgetViewModel.WidgetFontSize))
        {
            UpdateSpeedColumnWidths(appearance);
        }
    }

    private void UpdateSpeedColumnWidths(MiniWidgetViewModel viewModel)
    {
        var culture = CultureInfo.CurrentCulture;
        var typeface = new Typeface(viewModel.WidgetFontFamily, weight: FontWeight.SemiBold);
        double Measure(string text) => new FormattedText(text, culture, FlowDirection.LeftToRight,
            typeface, viewModel.WidgetFontSize, Brushes.Black).Width;

        // Reserve equal numeric columns so the unit starts at a fixed position.
        var digitWidth = "0123456789".Max(digit => Measure(digit.ToString()));
        var numberWidth = Math.Ceiling(5 * digitWidth + Measure(culture.NumberFormat.NumberDecimalSeparator));
        var arrowWidth = Math.Ceiling(Math.Max(Measure("↓"), Measure("↑")));
        Resources["WidgetArrowWidth"] = arrowWidth;
        Resources["WidgetNumberWidth"] = numberWidth;
        var maxUnitWidth = Enumerable.Range(0, 7)
            .SelectMany(magnitude => new[] { NetworkSpeed.BytesSuffix(magnitude), NetworkSpeed.BitsSuffix(magnitude) })
            .Max(unit => Measure($"{unit}/s"));
        Resources["WidgetUnitWidth"] = Math.Ceiling(maxUnitWidth);
    }

    private void WidgetChrome_PointerEntered(object? sender, PointerEventArgs e)
    {
        closeTimer.Stop();
        if (!processDetailsPopup.IsOpen && widgetChrome.ContextMenu?.IsOpen != true)
            openTimer.Start();
    }

    private void ProcessDetails_PointerEntered(object? sender, PointerEventArgs e)
    {
        closeTimer.Stop();
        exitingPointer = null;
    }

    private void HoverArea_PointerExited(object? sender, PointerEventArgs e)
    {
        openTimer.Stop();
        if (processDetailsPopup.IsOpen)
        {
            exitingPointer = e.Pointer;
            closeTimer.Start();
        }
    }

    private void OpenTimer_Tick(object? sender, EventArgs e)
    {
        openTimer.Stop();
        if (!IsVisible || !widgetChrome.IsPointerOver || widgetChrome.ContextMenu?.IsOpen == true ||
            DataContext is not MiniWidgetViewModel viewModel)
            return;

        viewModel.SetProcessDetailsVisible(true);
        processDetailsPopup.IsOpen = true;
    }

    private void CloseTimer_Tick(object? sender, EventArgs e)
    {
        if (widgetChrome.IsPointerOver || processDetailsChrome.IsPointerOver)
        {
            closeTimer.Stop();
            return;
        }

        // The scrollbar thumb keeps pointer capture when dragged beyond the panel.
        if (exitingPointer?.Captured is Visual captured && processDetailsChrome.IsVisualAncestorOf(captured))
            return;

        CloseProcessDetails();
    }

    private void ProcessDetailsPopup_Closed(object? sender, EventArgs e)
    {
        closeTimer.Stop();
        exitingPointer = null;
        if (DataContext is MiniWidgetViewModel viewModel)
            viewModel.SetProcessDetailsVisible(false);
    }

    private void ProcessDetails_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseProcessDetails();
            e.Handled = true;
        }
    }

    private void WidgetChrome_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        CloseProcessDetails();
        if (e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed ||
            DataContext is not MiniWidgetViewModel viewModel)
        {
            return;
        }

        var isDoubleClick = e.ClickCount == 2 && !lastPressMovedWindow;
        lastPressMovedWindow = false;
        if (isDoubleClick)
        {
            e.Handled = true;
            viewModel.OpenMainWindowCommand.Execute(null);
            return;
        }

        if (!viewModel.IsPinned)
        {
            dragOrigin = this.PointToScreen(e.GetPosition(this));
            windowOrigin = Position;
            dragPointer = e.Pointer;
            e.Pointer.Capture(widgetChrome);
        }
    }

    private void WidgetChrome_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (dragPointer != e.Pointer)
            return;

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ReleaseDrag();
            return;
        }

        var point = this.PointToScreen(e.GetPosition(this));
        var dx = point.X - dragOrigin.X;
        var dy = point.Y - dragOrigin.Y;
        var threshold = 4 * RenderScaling;
        if (!lastPressMovedWindow && Math.Abs(dx) < threshold && Math.Abs(dy) < threshold)
            return;

        lastPressMovedWindow = true;
        Position = new PixelPoint(windowOrigin.X + dx, windowOrigin.Y + dy);
    }

    private void WidgetChrome_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (dragPointer == e.Pointer && e.InitialPressMouseButton == MouseButton.Left)
            ReleaseDrag();
    }

    private void WidgetChrome_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (dragPointer == e.Pointer)
            dragPointer = null;
    }

    private void ReleaseDrag()
    {
        var pointer = dragPointer;
        dragPointer = null;
        if (pointer?.Captured == widgetChrome)
            pointer.Capture(null);
    }
}
