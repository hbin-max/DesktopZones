# DesktopZones · Windows 桌面分区

DesktopZones 在壁纸与 Windows 桌面图标之间绘制可调整的半透明分区。把图标拖到框内即可在视觉上归类，文件位置仍由 Windows 管理。

- 自由增减分区，拖动分区移动，拖右下角调整大小。
- 可吸附到 Windows 桌面图标网格。标题所占的空间从分区顶边向上延伸。
- 每个分区可单独设置颜色、背景透明度、圆角，以及标题字体、透明度和粗细。
- 程序在任务栏通知区域运行，双击托盘图标或按 **Ctrl+Alt+D** 打开设置。

## 构建与运行

目标环境为 Windows 11 x64，使用 Windows 上的 .NET Framework 4.8 或更高版本。源码采用 C# 和 WinForms。构建脚本直接使用系统附带的 C# 编译器，无需恢复 NuGet 包。

在仓库目录打开 PowerShell，运行：

```powershell
.\build.ps1
```

构建结果位于 `build\DesktopZones.exe`。如要长期使用，先将程序放到一个可写的固定目录，再运行它。首次运行默认登记当前用户的登录启动任务，程序目录下的 `data` 文件夹用于保存布局和诊断记录。

打开设置后，可在预览中拖动和缩放分区，或点击 **在桌面上调整**。直接在桌面编辑后，请点击上方的 **完成调整**。移除分区只会移除背景框。

## 登录启动与退出

- 主程序约在登录后 10 秒启动。独立检查约在 60 秒后运行，若主程序未运行，会先尝试自动启动，仍未恢复才弹窗。
- 移动程序后，从新位置打开并点击 **修复开机启动**。同一 Windows 账户下的各份程序共用登录任务，换用新版本前先在旧版取消 **登录后自动运行** 并退出。
- 只想结束当前会话时，在设置或托盘菜单中退出即可。要停止后续开机启动，请先取消 **登录后自动运行**。
- 绘制依赖 Windows Explorer 提供的桌面背景层。若背景层暂时不可用，程序会等待并重试。不同 Windows 版本和动态壁纸软件的组合可能表现不同。

## 自测

```powershell
$test = Start-Process -FilePath .\build\DesktopZones.exe -ArgumentList '--selftest' -WindowStyle Hidden -Wait -PassThru
Get-Content .\build\selftest-result.txt
if ($test.ExitCode -ne 0) { throw 'DesktopZones self-test failed.' }
```

自测覆盖布局保存与恢复、网格计算、标题绘制和启动任务定义。测试模式不会登记启动任务。实际桌面挂载及登录后的启动行为需要在目标机器上验证。

## 许可证

本仓库的软件源码和配套文档采用 [MIT 许可证](LICENSE)。
