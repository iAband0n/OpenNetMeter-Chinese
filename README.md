<p align="center">
  <img src="Installer/Msix/Assets/Square44x44Logo.targetsize-256_altform-unplated.png" width="128" alt="OpenNetMeter 图标"/>
</p>

# OpenNetMeter 中文版

简体中文 · [English](README.en.md)

[下载 Windows x64 便携版（EXE）](https://github.com/iAband0n/OpenNetMeter-Chinese/releases/latest/download/OpenNetMeter-Chinese-win-x64.exe) · [历史版本](https://github.com/iAband0n/OpenNetMeter-Chinese/releases)

OpenNetMeter 是一款 Windows 网速和流量监控工具。这个 fork 在原版基础上增加了简体中文界面，以及更紧凑的悬浮窗和按进程查看流量的功能。**本 fork 相对于上游的改动均由 AI 完成。** 原版由 Ashfaaq Riphque 开发和维护。 [原版 OpenNetMeter](https://github.com/Ashfaaq18/OpenNetMeter)

## 与原版的差异

| 功能 | 此 fork 的改动 |
| --- | --- |
| 简体中文 | 汉化主界面、设置、托盘菜单和 HTML 导出报告。 |
| 网速悬浮窗 | 支持单行和双行布局，分别设置上下行顺序，可调整字体、字号和间距。箭头靠左，数字后面的单位保持对齐。 |
| 悬浮窗交互 | 双击打开主界面。悬停查看进程网速，可滚动并按名称、下载或上传速度排序。可贴屏幕上、左、右三侧，鼠标移开后滑入边缘，悬停窄条时滑出。悬浮窗所在屏幕有全屏前台应用时可自动隐藏，退出全屏后恢复。 |
| 概览 | 列出当前运行的进程，包括零流量进程。支持按进程名搜索、按当前上传与下载速度之和筛选前 N 名。进程重排时保留选中状态和已打开的右键菜单。 |
| 进程菜单 | 概览和历史可复制进程名、在线搜索。能读取可执行文件路径时，还可复制路径、打开文件所在位置和查看属性。 |
| 历史 | 支持按进程名筛选、查看单个进程的按日明细。根据本次筛选的总下载和总上传，默认按较大的一列降序排列。 |
| 字体 | 主界面和悬浮窗可独立选择字体与字号。下拉列表提供中英文和数字预览，支持保存和恢复字体配置。 |

保留了原版的网卡选择、会话累计、七日趋势、流量录制，以及 CSV、JSON 和 HTML 导出。

## 运行与构建

下载后可直接运行 **Windows x64 便携版** `OpenNetMeter-Chinese-win-x64.exe`，无需安装程序或另行安装 .NET。程序在启动时会请求管理员权限，以采集 Windows 进程流量。

从源码构建需要 [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)。在仓库根目录运行以下命令，即可生成 Windows x64 自包含单文件：

```powershell
dotnet publish .\OpenNetMeter\OpenNetMeter.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o .\_rc\avalonia\win-x64
```

运行 `_rc/avalonia/win-x64/OpenNetMeter.exe`。如果已经运行另一份 OpenNetMeter，请先从系统托盘退出旧实例。原版的 Microsoft Store 页面和发布页提供的是上游版本。 [原版发布页](https://github.com/Ashfaaq18/OpenNetMeter/releases)

运行测试：

```powershell
dotnet test .\OpenNetMeter.Tests\OpenNetMeter.Tests.csproj
```

## 数据与反馈

流量历史和设置保存在本机。隐私说明沿用原项目文档。此 fork 的问题请在本仓库反馈。 [隐私政策](PRIVACY.md) · [提交问题](https://github.com/iAband0n/OpenNetMeter-Chinese/issues)

## 许可与致谢

本项目沿用原版的 Apache License 2.0。感谢 Ashfaaq Riphque 和上游贡献者。 [许可证](LICENSE) · [版权声明](NOTICE) · [原项目网站](https://opennetmeter.com)
