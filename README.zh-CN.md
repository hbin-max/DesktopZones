<h1 align="center">DesktopZones</h1>

<p align="center"><a href="README.md">English</a> · <strong>简体中文</strong></p>

<p align="center"><a href="https://github.com/hbin-max/DesktopZones/releases/latest/download/DesktopZones-Windows-x64.zip"><strong>下载 DesktopZones Windows x64 安装包</strong></a></p>

<p align="center"><strong>用玻璃分区和可折叠文件夹胶囊整理 Windows 桌面。</strong><br>常用图标可以留在原位，也可以把选中的项目收进随时展开的桌面抽屉。</p>

<p align="center"><a href="#产品演示">产品演示</a> · <a href="#为什么做-desktopzones">设计理念</a> · <a href="#主要功能">主要功能</a> · <a href="#视觉材质与任务栏控制">材质与任务栏</a> · <a href="#全局快捷键">快捷键</a> · <a href="#快速开始">快速开始</a> · <a href="#自动启动备份与退出">启动与备份</a> · <a href="#开发与自检">开发与自检</a></p>

## 产品演示

### v2.0 新功能实操

https://github.com/user-attachments/assets/6e8b5ca6-5707-4fda-aef3-c36536e0b51d

[下载 40 秒 v2.0 演示 MP4](https://github.com/hbin-max/DesktopZones/releases/download/v2.0.0/DesktopZones-v2.0-demo.mp4) · [视频封面](https://github.com/hbin-max/DesktopZones/releases/download/v2.0.0/DesktopZones-v2.0-poster.png)

### 初版完整介绍

https://github.com/user-attachments/assets/cca78371-107e-4f09-809f-2e8834ae2995

- **70 秒高清产品实操宣传片**：[点击查看 / 下载 MP4（1920×1080 · 30fps）](https://github.com/hbin-max/DesktopZones/blob/9a6cc35cc6add22a191a1597eff20847c96185b7/promo/out/final.mp4)
- **4K 风格化封面原图**：[poster.png（3840×2160）](https://github.com/hbin-max/DesktopZones/blob/9a6cc35cc6add22a191a1597eff20847c96185b7/promo/out/poster.png)
- **宣传片工程源码与素材**：宣传片源码、渲染器与音画素材可在[历史版本的 promo 目录](https://github.com/hbin-max/DesktopZones/tree/9a6cc35cc6add22a191a1597eff20847c96185b7/promo/)查看。

## v2.0 更新与修复

- **可折叠文件夹胶囊**。分区可以收成桌面抽屉，展开后可搜索、切换网格或列表，并可固定打开。支持自定义收起形态、图标、尺寸和展开位置。在设置预览中可以直接选中胶囊，包括已经移离原分区的胶囊。
- **文件归档和还原**。拖入胶囊可移动文件，按住 **Ctrl** 可复制。文件账本记录被移动项目的来源，支持跨盘移动文件夹和放回原目录。如果 Windows 开启了自动排列，应用会提示已跳过原图标坐标恢复。
- **显示和绘制修复**。改善进出桌面编辑态时的衔接，加入字体兜底、低内存显示降级，修复桌面图标较少时不能吸附和小屏高缩放下设置窗超界。Wallpaper Engine 预览图按显示器身份回退。
- **桌面状态和任务栏**。纯净壁纸异常中断后可恢复原先可见的图标与任务栏。可选的 TranslucentTB 集成会避让独立实例，并支持导入官方便携 ZIP。登录自启动保持默认开启。
- **Windows x64 安装包**。下载 ZIP 并解压，运行 `DesktopZones-Setup.exe` 即可按用户安装。重装时保留已有布局数据。

[查看 v2.0.0 完整发行说明及附件](https://github.com/hbin-max/DesktopZones/releases/tag/v2.0.0)

## 为什么做 DesktopZones

桌面图标一多，常用工程、临时文件与快捷方式就容易淹没在壁纸里；而传统桌面整理工具往往占用数百 MB 内存、界面陈旧，甚至劫持真实桌面目录。

常规分区渲染在桌面壁纸和 Windows 图标层之间。只有你主动执行归档，或以移动方式将项目拖入胶囊时，应用才会搬动文件。关闭设置窗口后，应用会释放界面资源。

## 主要功能

| 模块 | 核心能力 |
| --- | --- |
| **双模式分区编辑** | 支持在设置页面的交互式缩略画布中编辑，也可按下 **Ctrl+Alt+E**（或点击「在桌面上调整」）直接在真实桌面壁纸上拖框新建、拖拽移动与右下角缩放。 |
| **多选与批量对齐** | 支持点选多个分区或一键「全选」，批量统一调整样式与颜色；提供 **等宽、等高、左对齐、顶对齐、水平等距、垂直等距** 六项一键排版，并支持单区锁定防误触与单独隐藏。 |
| **桌面图标网格校准** | 自动校准 Windows 桌面图标网格的真实单元列宽与行距，支持网格吸附、磁吸对齐参考线；套用模板或吸附后自动分离碰撞（含向上延伸的标题栏区域）。 |
| **一键模板与方案** | 内置 **经典四宫格、左大右二、三栏专注、底部停靠栏、21:9 带鱼屏** 5 套网格模板；支持最多保存 24 套命名布局方案，一键切换工作与日常布局。 |
| **多显示器自动适配** | 开启多屏自适应后，自动记忆最多 12 组不同显示器拓扑组合的分区快照，插拔外接屏幕时自动还原对应布局。 |
| **6 种材质与壁纸取色** | 提供 **实景毛玻璃、液态玻璃、亚克力玻璃、极清线框、柔光卡片、纯净半透明** 6 种风格；内置 4 套主题预设，并可从当前壁纸自动提取 3 组和谐配色方案。 |
| **动态壁纸实时采样** | 使用 Wallpaper Engine 等动态壁纸时，可在「外观与玻璃」中点击「采样动态壁纸」实时刷新底层采样画面，解锁清晰的实景毛玻璃与亚克力效果。 |
| **全维度标题与参数调节** | 支持 101 级百分比无损透明度、模糊强度（`0–12`）、圆角半径（`0–80 px`）、边框粗细（`0–4 px`）与透明度、柔和投影、分区自定义图片；标题支持正/副标题、纯字/色条/胶囊 3 种样式、左中右对齐、字体、字号（`10–48`）、标题栏扩展高度（`HeaderExtra`）、透明度和粗体/阴影。 |
| **内置任务栏透明控制** | 深度集成并托管 TranslucentTB，支持 **7 大系统场景** 独立规则与 **5 种任务栏材质**，随用随热更新，退出软件时自动清理托管进程。 |
| **一键纯净壁纸** | 支持仅隐藏分区框（`Ctrl+Alt+H`）或 **一键纯净壁纸（`Ctrl+Alt+B`）**——同时隐藏全部分区、桌面图标与主/副屏所有 Windows 任务栏，再次切换或退出时自动恢复。 |
| **现代设置与窗口交互** | 无边框圆角界面，支持侧边栏关键词搜索、**纯净浅白 / Win11 轻透云母（Mica）/ 半透亚克力** 3 种窗口材质、四边/四角自由拉伸大小、最大化（不遮挡任务栏）及 **F11 全屏**；内置完整 **撤销（Ctrl+Z）/ 重做（Ctrl+Y）** 历史栈。 |
| **轻巧内存与多语言** | 默认跟随 Windows 显示语言（简体中文 / English），支持设置内即时切换且保留原有分区名；关闭设置窗体自动释放界面缓存并压缩工作集，也支持手动一键释放内存、刷新壁纸缓存与桌面截图。 |

## 视觉材质与任务栏控制

### 分区视觉风格与内置预设

- **6 种渲染材质**：`实景毛玻璃 (Blur)`、`液态玻璃 (Liquid)`、`亚克力玻璃 (Acrylic/Frosted)`、`极清线框 (Outline)`、`柔光卡片 (Card)`、`纯净半透明 (Classic)`。
- **4 套一键预设**：`液态玻璃`、`极简磨砂`、`暗夜深空`、`暖纸淡墨`。
- **壁纸智能取色**：打开外观页面自动提取当前桌面壁纸主色调，生成 3 套同色系/低饱和/高对比和谐配色卡，点击即套用。

### 任务栏 7 场景规则 × 5 种外观材质

在 **外观与玻璃 → 任务栏透明集成** 中，可分别启用并独立配置以下 7 种 Windows 状态下的任务栏外观（支持「应用到全部场景」一键同步）：

- **场景触发规则**：在桌面时（基础状态）、打开任何窗口时、窗口最大化时、开始菜单、搜索菜单、任务视图、节电模式。
- **外观材质**：`正常 (Normal)`、`不透明 (Opaque)`、`透明 (Clear)`、`模糊 (Blur)`、`亚克力 (Acrylic)`。
- **细节调节**：独立拾色器与透明度、模糊半径（`BlurRadius`）、任务栏顶部细线显示（`ShowLine`）、桌面速览（`ShowPeek`）。

## 全局快捷键

所有全局快捷键均可在 **全局快捷键** 页面自由录制更改（支持 `Esc` 取消录制、占用冲突红色提示及一键恢复默认）：

| 默认快捷键 | 功能说明 |
| --- | --- |
| **Ctrl + Alt + D** | 从任意窗口打开或聚焦 DesktopZones 设置界面（也可双击托盘图标打开） |
| **Ctrl + Alt + E** | 进入桌面实时调整模式（在真实桌面上拖框、移动与缩放分区） |
| **Ctrl + Alt + H** | 一键显示 / 隐藏全部分区框（保留桌面图标与任务栏） |
| **Ctrl + Alt + B** | 一键纯净壁纸（同时隐藏全部分区、桌面图标与全部屏幕任务栏，再次按下恢复） |
| **Ctrl + Alt + Q** | 关闭设置窗口并释放 UI 缓存，保留桌面分区后台运行 |
| **Ctrl + Alt + X** | 安全恢复桌面与任务栏状态后彻底退出整个程序 |

> 设置窗口内还支持 **Ctrl + Z** 撤销、**Ctrl + Y / Ctrl + Shift + Z** 重做，以及 **F11** 切换全屏。

## 快速开始

下载 [Windows x64 ZIP](https://github.com/hbin-max/DesktopZones/releases/latest/download/DesktopZones-Windows-x64.zip)，解压后双击 `DesktopZones-Setup.exe`。安装程序会为当前 Windows 用户安装应用并添加开始菜单入口。可在 **设置 → 应用 → 已安装的应用** 中卸载。卸载后保留本地分区布局与偏好。

如果正在使用其他目录里的版本，先在旧版中关闭登录自启并退出，再打开安装版。需要从源码构建时，按下方步骤操作。

运行与构建环境要求：**Windows 10 / Windows 11 x64**、**.NET Framework 4.8 或更高版本**、PowerShell。软件默认跟随系统显示语言（中文系统显示简体中文，其他语言显示英文）。

在仓库根目录执行构建脚本：

```powershell
.\build.ps1
```

将生成的 `build\DesktopZones.exe` 放在具有写入权限的固定目录中运行。所有配置与布局默认以无 BOM UTF-8 格式保存在可执行文件同级目录的 `data\layout.json`。

1. 点击「**在桌面上调整**」（或按 **Ctrl+Alt+E**），直接在桌面空白处拖拽创建新分区，或拖动已有分区四边/右下角调整位置与大小；完成后点击悬浮工具栏的「**完成调整**」。
2. 也可以直接在设置窗口的「**分区与布局**」缩略画布中多选分区并批量对齐，或从「**布局方案**」一键套用 5 套网格模板。
3. 像往常一样使用 Windows 把桌面图标拖入对应分区即可。

## 自动启动备份与退出

### 开机启动与异常恢复守护

首次启动后会为当前 Windows 用户注册两个轻量的计划任务：主程序在登录约 10 秒后静默启动（不弹出设置窗口）；独立的 `StartupGuard` 检查任务会在登录约 60 秒后核验主程序与桌面图层状态，若异常未启动则尝试恢复并在无法恢复时弹窗提醒。

- 在 **通用与性能** 中关闭 **登录后自动运行**，即可禁用两个计划任务。
- 移动可执行文件目录后，点击 **修复开机启动** 即可自动更新任务路径（同用户下的副本共用任务名称，迁移前建议先关闭旧副本自启并退出）。
- 从设置面板点击 **退出应用**、托盘右键退出或按下 **Ctrl+Alt+X**，软件会自动恢复被隐藏的桌面图标、任务栏并关闭托管的 TranslucentTB 进程后安全退出。

### 布局备份与容错恢复

- 每次保存都会先写入 `data\layout.json.tmp` 并做反序列化校验，确认有效后再原子替换主文件并保留 `data\layout.json.bak` 备份；主文件损坏时启动会自动恢复 `.bak`。
- 在 **布局方案** 中支持整份配置的 JSON **导出** 与 **导入**（导入后不满意可直接 **Ctrl+Z** 撤销还原）。语言偏好与计划任务单独管理；自定义分区图片记录本地文件路径，跨机迁移备份时请一并保留对应图片。

### 可选的 TranslucentTB 组件

在设置中可以自动安装，也可以点「导入便携 ZIP」选择官方 x64 压缩包。DesktopZones 会保留独立运行的 TranslucentTB。如果要切换到 DesktopZones 托管的任务栏样式，请先从 TranslucentTB 自己的托盘菜单退出。 [TranslucentTB 官方发布页](https://github.com/TranslucentTB/TranslucentTB/releases) · [上游 GPL-3.0 许可证](https://github.com/TranslucentTB/TranslucentTB/blob/release/LICENSE.md)

## 仓库结构

```text
DesktopZones/
├── src/               # 核心 C# 源码及自检
├── installer/         # Windows 用户级安装器源码
├── build.ps1          # 一键编译脚本（无 NuGet 依赖）
├── package.ps1        # 构建安装程序与 ZIP
├── README.md          # 英文说明文档
├── README.zh-CN.md    # 简体中文说明文档
└── LICENSE            # MIT 许可证
```

## 开发与自检

项目完全基于 **C#**、**WinForms**、**GDI+** 与 **Windows API** 开发，调用 .NET Framework 自带的 x64 C# 编译器编译，无需安装或还原任何 NuGet 第三方包。

```powershell
.\build.ps1
$test = Start-Process -FilePath .\build\DesktopZones.exe -ArgumentList '--selftest' -WindowStyle Hidden -Wait -PassThru
Get-Content .\build\selftest-result.txt
if ($test.ExitCode -ne 0) { throw 'DesktopZones self-test failed.' }
```

`--selftest` 覆盖布局保存、网格对齐、字体回退、胶囊切换及预览选择、文件归档和壁纸显示器映射。运行 `.\package.ps1` 可生成安装 ZIP。

## 许可证

本仓库的源代码及配套文档采用 [MIT 许可证](LICENSE)。
