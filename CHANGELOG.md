# DesktopZones · 更新记录 / Changelog

## [v2.2.0](https://github.com/hbin-max/DesktopZones/releases/tag/v2.2.0)

**双击桌面空白处，暂时收起图标和分区。再双击一次，回到刚才的桌面。** 这一版还加入了置顶便签、收纳规则试算和文件安全中心，方便你随时查清文件去了哪里。

[下载 Windows x64 安装包](https://github.com/hbin-max/DesktopZones/releases/download/v2.2.0/DesktopZones-Windows-x64.zip) · [简体中文使用说明](https://github.com/hbin-max/DesktopZones/blob/v2.2.0/README.zh-CN.md)

### 从 v2.0 升级后，可以先试这五项

| 功能 | 从哪里打开 | 可以做什么 |
| --- | --- | --- |
| 双击隐藏 | 设置 → 桌面交互 → 双击桌面空白处隐藏 | 默认关闭。可选只隐藏分区、只隐藏图标、同时隐藏两者，或连任务栏一起隐藏。全隐时也能按 `Ctrl+Alt+B` 恢复。 |
| 桌面便签 | 右键托盘图标 → 新建便签 | 创建多张便签，拖动、置顶或收起。按 `Ctrl+Enter` 把当前行变成待办，再按一次勾选完成。 |
| 智能收纳箱 | 设置 → 桌面交互 → 智能收纳箱 | 输入 `报告.pdf` 等示例文件名，先试算会命中哪条规则。支持排除项和末行 `*` 默认分区。试算不会移动文件。 |
| 布局时光机 | 设置 → 布局方案 → 查看历史 | 预览、导出或恢复历史布局。支持每日、每周及编辑前快照，可关闭自动备份。 |
| 文件安全中心 | 右键托盘图标 → 文件安全中心 | 按名称或路径搜索移动记录，对照原始位置和当前位置，确认后放回选中项或全部项目。 |

已经手动排好桌面？在 **布局方案 → 从桌面重建分区 → 生成预览** 中，可以根据现有图标之间的空行和空列生成常规框。确认应用后保留胶囊，图标和文件留在原处。暂不支持直接读取 Fences 或 DeskGo 的专有备份。

### 文件与卸载保护

- 智能收纳默认关闭。常规框只调整图标位置。指向胶囊的规则经确认后会把符合条件的新文件移到绑定目录。自动移动仅限同盘普通文件。
- 放回文件时，遇到同名项目会另取名称。找不到文件、移动中断或路径记录重叠时，保留记录并提示核对。
- 找不到“文档”目录时，软件会请你另选归档位置。新增归档会检查程序目录、数据目录及重定向路径。
- 切换方案、套用模板和恢复布局前会检查胶囊绑定。使用安装版自带的卸载程序时，可以先检查归档和便签，再决定是否继续。

> **请单独备份个人文件。** 布局快照不包含文件、图标坐标、便签和收纳规则。便签以明文保存在本机 `data/notes.json`。卸载不会自动将归档项目移回桌面，第三方强制清理可能绕过检查。文件安全中心只能放回仍可访问且有移动记录的项目，无法恢复已删除的文件。

### 修复与体验改进

- 修复双击胶囊中的文件夹后，胶囊刚收起又立即展开的闪烁。网格和列表视图均已验证。
- 修复从托盘重新打开设置时内容区域空白的问题，减少任务栏还原、切换栏目和快速滚动时的残影。拖动窗口边框时减少重复排版。复杂页面偶尔仍可能短暂停顿。
- 在“外观与玻璃”显示任务栏组件状态。同一 Windows 会话检测到独立运行的 TranslucentTB 时，内置组件暂停，独立版退出后再尝试恢复。不会替用户停用其他软件的启动项。

### 安装与升级

适用于 Windows 10 / 11 x64 和 .NET Framework 4.8 或更高版本。先从托盘退出旧版，再解压 `DesktopZones-Windows-x64.zip`，运行 `DesktopZones-Setup.exe`。原安装路径上的更新保留配置。便携版与安装版使用各自的数据目录，切换版本前请先备份，避免同时运行。

本次 Windows 测试中，安装包内的主程序通过 232 项自测。安装、重装和卸载测试确认测试布局、便签、归档记录及样本文件均已保留。

---

### English · What's new since v2.0

- **Double-click to hide.** Enable it in **Interaction**. Double-click empty desktop space to hide zones, icons, both, or everything including taskbars. Double-click again to restore.
- **Sticky notes.** Right-click the tray icon and choose **New sticky note**. Pin or fold notes and press `Ctrl+Enter` to toggle a checklist item.
- **Smart inbox.** Preview a filename before enabling rules. Frames reposition icons. Capsule rules move eligible new files after you approve the destination.
- **Layout history.** Preview, export and restore snapshots, or rebuild frames from visible icon groups without moving files.
- **File safety.** Review tracked moves and return accessible items to their original folders without overwriting namesakes. Setup offers a review before uninstalling.
- Fixed capsule flicker when opening a folder and blank content when reopening Settings. Improved scrolling and window resizing. Managed taskbar styling pauses while a standalone TranslucentTB instance is running.

Exit the old version, extract the Windows x64 ZIP and run `DesktopZones-Setup.exe`. In-place updates retain settings. Portable and installed copies use separate data folders. **Back up personal files separately.** Snapshots omit files, notes, icon positions and inbox rules. Notes are stored locally in plain text. Third-party cleaners can bypass uninstall review.

[Full comparison · v2.0.0 → v2.2.0](https://github.com/hbin-max/DesktopZones/compare/v2.0.0...v2.2.0)

**SHA-256** · `DesktopZones-Windows-x64.zip`

```text
ea683e341c536b61b49537c611953d51ec71509a3313960ba2f3b5f9ca8d4330
```

## [v2.0.0](https://github.com/hbin-max/DesktopZones/releases/tag/v2.0.0)

文件夹胶囊和 Windows 安装包 · Folder capsules and Windows installer

## [v1.0.0](https://github.com/hbin-max/DesktopZones/releases/tag/v1.0.0)

首个公开版本 · Initial release
