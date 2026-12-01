<h1 align="center">DesktopZones</h1>

<p align="center"><a href="README.md">English</a> · <strong>简体中文</strong></p>

<p align="center"><strong>给 Windows 桌面划出清晰的分区。</strong><br>在壁纸与桌面图标之间添加可移动的半透明分区，按你的习惯整理图标。</p>

<p align="center"><a href="#产品演示">产品演示</a> · <a href="#主要功能">主要功能</a> · <a href="#快速开始">快速开始</a> · <a href="#自动启动与退出">自动启动与退出</a> · <a href="#开发与自检">开发与自检</a></p>

## 产品演示

https://github.com/user-attachments/assets/4a54acd6-bf72-4d92-afbe-a92784b29b99

## 为什么做 DesktopZones

桌面图标多起来后，常用文件很容易被淹没。你可以创建半透明分区、给它们起名字，再把已有的桌面图标放到对应位置。移动或移除分区时，图标位置和文件路径会保留。

## 主要功能

| 功能 | 说明 |
| --- | --- |
| **调整分区** | 可在桌面上或设置预览里新增、重命名、移动和缩放分区。 |
| **吸附图标网格** | 分区边界可对齐 Windows 桌面图标网格。关闭吸附后可自由摆放。 |
| **自定义外观** | 每个分区可独立设置背景颜色、透明度、圆角，以及标题的字体、透明度和粗体。 |
| **从托盘打开设置** | 双击任务栏通知区域的图标，或按 **Ctrl+Alt+D**。 |
| **切换界面语言** | 在设置中选择 **跟随 Windows**、**简体中文** 或 **English**。软件会记住语言选择，并保留已有的分区名称。 |
| **登录后自动恢复** | 如果应用未启动，检查任务会尝试启动应用。恢复失败时会弹出提示。 |

## 快速开始

需要 **Windows 11 x64**、**.NET Framework 4.8 或更高版本**和 PowerShell。软件默认跟随 Windows 显示语言，中文系统显示简体中文，其他语言显示英文。在仓库根目录运行：

```powershell
.\build.ps1
```

在具有写入权限的目录中运行 `build\DesktopZones.exe`。如果打算长期使用，建议先把可执行文件放到固定目录。布局保存在可执行文件同级目录下的 `data\layout.json`。

1. 选择 **在桌面上调整**，直接在桌面上编辑分区，也可以使用设置内的预览。
2. 拖动分区以移动位置，拖动右下角以调整大小。在桌面编辑完成后，点击 **完成调整**。
3. 用 Windows 的常规方式把桌面图标拖到所需分区。

## 自动启动与退出

首次启动会为当前 Windows 用户注册两个任务。应用在登录约 10 秒后启动。另一个任务在登录约 60 秒后检查，必要时尝试恢复。

- 在设置中取消勾选 **登录后自动运行**，即可关闭两个任务。
- 移动可执行文件后，使用 **修复开机启动**更新路径。同一个 Windows 用户下的多个副本共用任务名称。更换副本前，请先关闭旧副本的自动启动并退出。
- 在设置中选择 **退出程序**，或通过托盘菜单退出。

DesktopZones 使用 Windows 资源管理器提供的桌面背景层。实际表现可能因 Windows 版本和动态壁纸软件而异。

## 开发与自检

项目使用 C#、WinForms、GDI+ 和 Windows API。构建时使用 .NET Framework 自带的 x64 C# 编译器，无需还原 NuGet 包。

```powershell
.\build.ps1
$test = Start-Process -FilePath .\build\DesktopZones.exe -ArgumentList '--selftest' -WindowStyle Hidden -Wait -PassThru
Get-Content .\build\selftest-result.txt
if ($test.ExitCode -ne 0) { throw 'DesktopZones self-test failed.' }
```

自检覆盖布局保存和恢复、网格计算、标题绘制与设置，以及计划任务定义。自检模式不会更改登录任务。

## 许可证

本仓库的源代码及配套文档采用 [MIT 许可证](LICENSE)。
