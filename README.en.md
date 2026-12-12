<p align="center">
  <img src="Installer/Msix/Assets/Square44x44Logo.targetsize-256_altform-unplated.png" width="128" alt="OpenNetMeter logo"/>
</p>

# OpenNetMeter Chinese Edition

[简体中文](README.md) · English

[Download Windows x64 portable edition (EXE)](https://github.com/iAband0n/OpenNetMeter-Chinese/releases/latest/download/OpenNetMeter-Chinese-win-x64.exe) · [All releases](https://github.com/iAband0n/OpenNetMeter-Chinese/releases)

OpenNetMeter is a Windows utility for monitoring network speed and data usage. This fork adds a Simplified Chinese interface, a more compact widget, and more ways to inspect per-process traffic. **All changes in this fork relative to upstream were made by AI.** The original application was created and is maintained by Ashfaaq Riphque. [Upstream OpenNetMeter](https://github.com/Ashfaaq18/OpenNetMeter)

## Differences from upstream

| Area | Changes in this fork |
| --- | --- |
| Simplified Chinese | The main interface, settings, tray menus, and HTML export reports are translated. |
| Speed widget | Choose a one-line or two-line layout, set the upload and download order separately, and adjust the font, size, and spacing. Arrows stay on the left and the units keep their alignment as the values change. |
| Widget interactions | Double-click to open the main window. Hover to see a scrollable list of per-process rates sortable by name, download, or upload. Dock at the top, left, or right edge to slide the widget away when the pointer leaves. Hover over the remaining strip to reveal it. The widget can hide while a foreground app is fullscreen on its display and reappear on exit. |
| Summary | See currently running processes, including idle ones. Search by process name or show the top N active processes by combined current upload and download speed. Selections and open context menus stay with their process when rows move. |
| Process menus | Copy process names or search online from Summary and History. When the executable path is available, copy it, reveal the file in Explorer, or open its properties. |
| History | Filter by process name and open a process's daily breakdown. Results start in descending order by the direction with the larger filtered total. |
| Fonts | Choose the main interface and widget fonts and sizes separately. Lists preview Chinese characters, Latin letters, and digits. Save and restore a font configuration. |

The fork retains upstream features such as adapter selection, session totals, weekly trends, traffic recording, and CSV, JSON, and HTML export.

## Run and build

Download and run `OpenNetMeter-Chinese-win-x64.exe` to use the **Windows x64 portable edition**. It runs without an installer or a separate .NET installation. At startup, Windows requests administrator permission for per-process traffic capture.

Building from source requires the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0). Run this command in the repository root to build a self-contained Windows x64 executable:

```powershell
dotnet publish .\OpenNetMeter\OpenNetMeter.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o .\_rc\avalonia\win-x64
```

Run `_rc/avalonia/win-x64/OpenNetMeter.exe`. If another copy of OpenNetMeter is running, exit it from the system tray first. The original Microsoft Store page and release page distribute the upstream edition. [Upstream releases](https://github.com/Ashfaaq18/OpenNetMeter/releases)

Run the tests:

```powershell
dotnet test .\OpenNetMeter.Tests\OpenNetMeter.Tests.csproj
```

## Data and feedback

Traffic history and settings are stored locally. This fork retains the upstream privacy documentation. Report issues with this fork in this repository. [Privacy policy](PRIVACY.md) · [Report an issue](https://github.com/iAband0n/OpenNetMeter-Chinese/issues)

## License and credits

This fork retains the upstream Apache License 2.0. Thanks to Ashfaaq Riphque and the upstream contributors. [License](LICENSE) · [Notice](NOTICE) · [Upstream website](https://opennetmeter.com)
