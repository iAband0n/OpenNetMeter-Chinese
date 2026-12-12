using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using OpenNetMeter.Services;
using OpenNetMeter.Utilities;

namespace OpenNetMeter.Views.Controls;

public sealed class ProcessContextMenu : ContextMenu
{
    protected override Type StyleKeyOverride => typeof(ContextMenu);

    public static readonly StyledProperty<string?> ProcessNameProperty =
        AvaloniaProperty.Register<ProcessContextMenu, string?>(nameof(ProcessName));
    public static readonly StyledProperty<ICommand?> SearchCommandProperty =
        AvaloniaProperty.Register<ProcessContextMenu, ICommand?>(nameof(SearchCommand));

    private readonly MenuItem reveal = new() { Header = "打开文件所在位置", IsEnabled = false };
    private readonly MenuItem copyPath = new() { Header = "复制文件路径", IsEnabled = false };
    private readonly MenuItem properties = new() { Header = "属性", IsEnabled = false };
    private IClipboard? clipboard;
    private string? openedProcessName;
    private string? executablePath;
    private int lookupVersion;

    public string? ProcessName
    {
        get => GetValue(ProcessNameProperty);
        set => SetValue(ProcessNameProperty, value);
    }

    public ICommand? SearchCommand
    {
        get => GetValue(SearchCommandProperty);
        set => SetValue(SearchCommandProperty, value);
    }

    public ProcessContextMenu()
    {
        var copyName = new MenuItem { Header = "复制进程名" };
        var search = new MenuItem { Header = "在线搜索" };

        reveal.Click += (_, _) =>
        {
            if (File.Exists(executablePath))
                new FileRevealService().Reveal(executablePath!);
        };
        copyName.Click += async (_, _) => await CopyAsync(openedProcessName);
        copyPath.Click += async (_, _) => await CopyAsync(executablePath);
        properties.Click += (_, _) => ShowFileProperties();

        Items.Add(reveal);
        Items.Add(new Separator());
        Items.Add(copyName);
        Items.Add(copyPath);
        Items.Add(search);
        Items.Add(new Separator());
        Items.Add(properties);

        Opened += async (_, _) =>
        {
            // Live sorting may recycle the row while its menu is open.
            openedProcessName = ProcessName;
            clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            copyName.IsEnabled = clipboard is not null && !string.IsNullOrWhiteSpace(openedProcessName);
            search.Command = SearchCommand;
            await UpdateExecutablePathAsync();
        };
        Closed += (_, _) => lookupVersion++;
    }

    private async Task UpdateExecutablePathAsync()
    {
        var version = ++lookupVersion;
        SetExecutablePath(null);
        if (openedProcessName is not { Length: > 0 } name)
            return;

        try
        {
            var path = await Task.Run(() => OperatingSystem.IsWindows()
                ? WindowsProcessIconService.FindExecutablePath(name)
                : null);
            if (version == lookupVersion)
                SetExecutablePath(path);
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to look up the selected process executable", ex);
        }
    }

    private void SetExecutablePath(string? path)
    {
        executablePath = path;
        reveal.IsEnabled = properties.IsEnabled = path is not null;
        copyPath.IsEnabled = path is not null && clipboard is not null;
    }

    private async Task CopyAsync(string? text)
    {
        if (clipboard is null || string.IsNullOrWhiteSpace(text))
            return;

        try
        {
            await clipboard.SetTextAsync(text);
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to copy process information", ex);
        }
    }

    private void ShowFileProperties()
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(executablePath))
            return;

        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = executablePath!,
                Verb = "properties",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            EventLogger.Error("Failed to show process file properties", ex);
        }
    }
}
