# DeskZen 桌面管家

在 Windows 桌面上用分区归组图标，保留文件原有位置。需要把文件移进文件夹时，先预览每个文件的去向，再确认整理。

**[下载 DeskZen.exe](https://github.com/noelfwfaw/DeskZen/releases/latest/download/DeskZen.exe)**　·　[版本说明](https://github.com/noelfwfaw/DeskZen/releases/latest)　·　[从源码构建](#从源码构建)

Windows 10 / 11 · .NET Framework 4.8 · 原生 WinForms · 单文件约 193 KB · 免安装，无第三方依赖

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/screenshots/dark-dashboard.png">
  <img src="assets/screenshots/light-dashboard.png" alt="DeskZen 桌面概览，展示待整理文件、最近整理记录与快捷操作" width="100%">
</picture>

[查看深色界面](assets/screenshots/dark-dashboard.png) · [查看浅色界面](assets/screenshots/light-dashboard.png) · 截图中的文件和整理记录均为示例。

## 桌面分区

<table>
  <tr>
    <td width="42%"><img src="assets/screenshots/fence.png" alt="桌面文件分区，包含文档、图片和快捷方式" width="100%"></td>
    <td>
      <b>把常用文件留在手边</b>
      <p>右键托盘图标新建分区。拖动标题栏调整位置，拖动边缘调整大小，双击标题栏折叠或展开。</p>
      <p>双击桌面空白处可隐藏或显示所有分区，系统图标保持原状。按 <kbd>Win</kbd> + <kbd>D</kbd> 返回桌面后，分区会自动贴回桌面。</p>
      <p>在「外观」中调整色调、圆角、毛玻璃和透明度。拖动时暂时使用不透明背景，松手后恢复。</p>
    </td>
  </tr>
</table>

### 自动分区与一键排版

在「控制中心 → 桌面分区」开启 **按文件类型自动分区**，也可以右键托盘图标开启。新文件会自动进入图片、文档、快捷方式等分区。手动归组的项目优先保留，文件路径不变。关闭分类后，未手动归组的项目重新汇总到「桌面文件」。

点击 **一键排版**，或右键分区标题选择同名菜单，即可按显示器分别排列可见分区。排版会统一大小和间距，保留折叠状态，跳过隐藏分区。

[![自动分类、手动分区与一键排版](assets/screenshots/fence-page.png)](assets/screenshots/fence-page.png)

## 整理与个性化

| 智能归类 | 外观设置 |
| :--- | :--- |
| [![按类型和创建月份预览文件去向](assets/screenshots/dark-organize.png)](assets/screenshots/dark-organize.png) | [![浅色控制中心与分区样式预览](assets/screenshots/light-appearance.png)](assets/screenshots/light-appearance.png) |
| 按类型、创建月份或最近修改时间组合规则。确认后移动文件，可撤销最近一批。 | 深浅主题、6 种强调色和 5 种分区色调，调整时即时预览。 |

- **文件搜索**　在控制中心按 `Ctrl + K`，输入文件名或路径。用 ↑ ↓ 选择结果，按 `Enter` 打开，按 `Esc` 清空。
- **重复文件**　按内容比对文件，选择要保留的副本，确认后将其余文件移入回收站。
- **桌面图标**　保存或还原图标布局，按网格或类型排列，也可以隐藏系统图标。
- **快捷访问与应用启动**　固定常用文件夹和程序，双击打开。
- **壁纸轮换**　选择本地图片目录，按设定间隔顺序或随机切换。

## 启动与退出

下载后双击 `DeskZen.exe` 即可运行。关闭控制中心后，分区继续显示。双击托盘图标或再次运行程序可打开控制中心。

右键托盘图标可以设置开机启动。升级前，请先在托盘菜单选择「退出 DeskZen」或运行 `DeskZen.exe --exit`，再替换原程序。

## 从源码构建

只需系统自带的 .NET Framework 编译器，无需安装 SDK、无需 NuGet：

```powershell
# 构建到 bin\DeskZen.exe
powershell -ExecutionPolicy Bypass -File build.ps1

# 构建并直接启动
powershell -ExecutionPolicy Bypass -File build.ps1 -Run
```

## 核心逻辑自检

`tests/CoreTest.cs` 覆盖自动分区、排版、缩放、归类、撤销、去重、搜索与壁纸枚举，使用临时目录运行。

```powershell
$root = "."
$csc  = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src  = Get-ChildItem "$root\src" -Recurse -Filter *.cs |
        Where-Object { $_.Name -ne "Program.cs" } |
        ForEach-Object { $_.FullName }

& $csc /nologo /codepage:65001 /target:exe /out:"$root\bin\CoreTest.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll /r:System.Runtime.Serialization.dll `
    "$root\tests\CoreTest.cs" @src

& "$root\bin\CoreTest.exe"
# 结果：30 通过 / 0 失败
```

## 界面自检

沿用上面的 `$root`、`$csc` 和 `$src`，检查 11 个页面在最小窗口、深浅主题及 100%、125%、150% 缩放下的控件边界与重叠情况。自检不启动桌面外壳。

```powershell
& $csc /nologo /codepage:65001 /target:exe /out:"$root\bin\UiTest.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll /r:System.Runtime.Serialization.dll `
    "$root\tests\UiTest.cs" @src
& "$root\bin\UiTest.exe"
```

## 性能

以下为 v1.0.0 的历史测试数据，实际占用随桌面文件数量和系统环境变化。

| 指标 | 实测 |
| --- | --- |
| 启动到可见 | 约 440 ms |
| 常驻私有内存 | 约 40 MB |
| CPU 占用 | 接近 0% |
| 单文件体积 | 约 184 KB |
| 源码构建耗时 | 约 260 ms |

## 数据与配置

全部数据在 `%AppData%\DeskZen\`：

| 文件 | 用途 |
| --- | --- |
| `config.json` | 设置、分区位置与外观参数 |
| `journal.json` | 整理记录，撤销依据 |
| `icons.json` | 桌面图标布局备份 |
| `error.log` | 异常日志 |

删除 `config.json` 即恢复默认初始状态。

## 目录结构

```
src/Core       配置与状态、桌面扫描、归类与撤销、图标布局、搜索索引、去重、壁纸
src/Desktop    桌面分区窗口、分区层级管理、托盘外壳与单实例
src/Ui         主题配色、自绘控件、控制中心页面
tests          核心逻辑与界面布局自检
assets         应用图标与界面截图
build.ps1      构建脚本（调用系统自带 csc.exe）
```

## 已知限制

- 向分区里拖拽文件完成归组（OLE drop）尚未完整验证
- 仅支持 Windows 10 / 11，依赖系统自带的 .NET Framework 4.8
