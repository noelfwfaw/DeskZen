# DeskZen 桌面管家

轻量级 Windows 桌面分区管理器（Stardock Fences 风格）。分区直接停在桌面上，而不是藏在某个程序的设置页里。

原生 WinForms 单文件，无第三方依赖、无捆绑、无后台冗余进程：常驻私有内存约 40 MB，CPU 接近 0%。

> Windows 10 / 11 · .NET Framework 4.8（系统自带）· 单文件约 184 KB

## 下载

从 [Releases](https://github.com/noelfwfaw/DeskZen/releases/latest) 下载 `DeskZen.exe`，双击即用，免安装。

## 特性

### 桌面分区

- 无边框分区贴在桌面层，标题栏可拖动、可伸缩、可折叠
- 双击桌面空白处，一键显示 / 隐藏所有分区（不动系统图标）
- `Win + D` 之后自动贴回桌面；其它应用获得焦点时自动下沉，不遮挡工作窗口
- 5 种色调 × 透明度拉条 60–100% × 亚克力毛玻璃 × 圆角三档

### 整理与检索

- **智能归类**：按文件类型 / 创建时间 / 使用频率自动整理桌面，支持整批撤销
- **桌面图标**：一键整理与还原图标布局，可隐藏系统桌面图标
- **文件搜索**：本地索引，秒级检索
- **重复文件清理**：按文件内容比对，可选择保留策略
- **壁纸轮换**、**应用快捷启动**、**快捷访问**

### 外观

- 深色 / 浅色主题，6 种强调色（星蓝、紫罗兰、青碧、琥珀、玫瑰、苔绿）
- 控制中心与桌面分区共用一套配色，切换即时生效

## 使用

- 启动后常驻托盘，双击托盘图标打开控制中心
- 托盘菜单：隐藏所有分区 / 隐藏系统桌面图标 / 新建分区 / 打开控制中心 / 开机自动启动 / 退出
- 退出：托盘菜单「退出 DeskZen」，或执行 `DeskZen.exe --exit`
- 单实例：再次运行 exe 只会唤起已运行的实例并弹出控制中心

## 从源码构建

只需系统自带的 .NET Framework 编译器，无需安装 SDK、无需 NuGet：

```powershell
# 构建到 bin\DeskZen.exe
powershell -ExecutionPolicy Bypass -File build.ps1

# 构建并直接启动
powershell -ExecutionPolicy Bypass -File build.ps1 -Run
```

## 核心逻辑自检

`tests/CoreTest.cs` 覆盖归类、撤销、去重、搜索、壁纸枚举等核心逻辑，不触碰真实桌面：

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
# 结果：17 通过 / 0 失败
```

## 性能

| 指标 | 实测 |
| --- | --- |
| 启动到可见 | 约 440 ms |
| 常驻私有内存 | 约 40 MB |
| CPU 占用 | 接近 0% |
| 单文件体积 | 188,416 字节（约 184 KB） |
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
tests          核心逻辑自检
assets         应用图标
build.ps1      构建脚本（调用系统自带 csc.exe）
```

## 已知限制

- 向分区里拖拽文件完成归组（OLE drop）尚未完整验证
- 仅支持 Windows 10 / 11，依赖系统自带的 .NET Framework 4.8
