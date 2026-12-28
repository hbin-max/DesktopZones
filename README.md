<h1 align="center">DesktopZones</h1>

<p align="center"><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center"><a href="https://github.com/hbin-max/DesktopZones/releases/latest/download/DesktopZones-Windows-x64.zip"><strong>Download DesktopZones for Windows x64</strong></a></p>

<p align="center"><strong>Organize your Windows desktop with zones, folder capsules and sticky notes.</strong><br>Keep files and tasks close at hand. Double-click empty space to hide or restore your desktop.</p>

<p align="center"><a href="#product-walkthrough">Walkthrough</a> · <a href="#why-desktopzones">Why DesktopZones</a> · <a href="#what-you-can-do">Features</a> · <a href="#zone-styles-and-taskbar-control">Styles &amp; Taskbar</a> · <a href="#global-shortcuts">Shortcuts</a> · <a href="#quick-start">Quick start</a> · <a href="#sign-in-backup-and-exit">Sign-in &amp; Backup</a> · <a href="#development">Development</a></p>

## What's new in v2.2

| Want to… | Try this |
| --- | --- |
| Clear the desktop for a moment | Enable **Double-Click Blank Desktop to Hide** in **Interaction**. Choose zones, icons, both, or all including taskbars. Double-click again to restore. |
| Keep a checklist in view | Right-click the tray icon and choose **New sticky note**. Pin or fold a note and use `Ctrl+Enter` to add or check off a task. Notes save locally. |
| Sort new files | Open **Interaction → Smart inbox**. Try a filename before enabling rules. The first matching rule wins. Add exclusions or use `*` in the last row for everything else. Off by default. |
| Restore a layout | Open **Profiles & Backup → History** to preview, export or restore a snapshot. You can also build frames around the icons already on your desktop. |
| Locate a moved item | Open **File safety** from the tray. Search by name or path, compare original and current locations, and return selected or all tracked items. Name conflicts are renamed. |

> **Where do my files go?** Frames only reposition icons. Archiving, dropping items into a capsule or enabling a capsule rule can move files. Hold **Ctrl** while dropping to copy. Layout snapshots exclude personal files, notes, icon positions and inbox rules. Back up archive folders separately before uninstalling. Third-party cleaners may bypass the review.

This release also fixes capsule flicker when opening folders and blank content when reopening Settings. It improves scrolling, resizing and coordination with standalone TranslucentTB.

[Full release notes and download](https://github.com/hbin-max/DesktopZones/releases/tag/v2.2.0) · [Changelog](CHANGELOG.md)

## Product walkthrough

### v2.0 update demo

https://github.com/user-attachments/assets/6e8b5ca6-5707-4fda-aef3-c36536e0b51d

[Download the 40-second v2.0 demo](https://github.com/hbin-max/DesktopZones/releases/download/v2.0.0/DesktopZones-v2.0-demo.mp4) · [Cover image](https://github.com/hbin-max/DesktopZones/releases/download/v2.0.0/DesktopZones-v2.0-poster.png)

### Original product walkthrough

https://github.com/user-attachments/assets/cca78371-107e-4f09-809f-2e8834ae2995

- **70-second Product Walkthrough Film**: [View / Download MP4 (1920×1080 · 30fps)](https://github.com/hbin-max/DesktopZones/blob/9a6cc35cc6add22a191a1597eff20847c96185b7/promo/out/final.mp4)
- **4K Stylized Cover Image**: [poster.png (3840×2160)](https://github.com/hbin-max/DesktopZones/blob/9a6cc35cc6add22a191a1597eff20847c96185b7/promo/out/poster.png)
- **Promo Source & Assets**: The motion source and assets are available in the [archived promo directory](https://github.com/hbin-max/DesktopZones/tree/9a6cc35cc6add22a191a1597eff20847c96185b7/promo/).

## Highlights from v2.0

- **Collapsible folder capsules.** Turn a zone into a searchable drawer with grid and list views. Customize the collapsed shape, icon, size and anchor, or pin the drawer open. Select capsules directly in the Settings preview, including capsules moved away from their original frame.
- **Archive and restore.** Move files into capsules by drag and drop, hold **Ctrl** to copy, and use the ledger to return moved items to their original folders. Cross-volume folder moves are supported. Desktop icon positions are restored when Explorer permits it, with a notice if automatic arrangement prevents placement.
- **Display and rendering fixes.** Improved transitions into and out of desktop editing, font fallbacks, low-memory rendering, grid snapping with sparse icons, and Settings sizing on small or highly scaled displays. Wallpaper Engine fallback matches monitor identities to keep previews separate.
- **Safer desktop integration.** Restore affected icon and taskbar visibility after an interrupted Pure Wallpaper session. The optional TranslucentTB integration leaves standalone instances running and accepts an official portable ZIP. Sign-in startup remains enabled by default.
- **Windows x64 installer.** Download the ZIP, extract it and run `DesktopZones-Setup.exe`. The installer runs per user and preserves existing layout data on reinstall.

[Full v2.0.0 release notes and assets](https://github.com/hbin-max/DesktopZones/releases/tag/v2.0.0)

## Why DesktopZones

Project files, screenshots and shortcuts all compete for the same space. Give each group its own area, then clear the view for a presentation or screenshot.

Regular zones sit between your wallpaper and native Windows icons. Use a frame to keep files in place, or bind a folder to a capsule to browse it from your desktop.

## What you can do

| Area | Capabilities |
| --- | --- |
| **Dual-mode zone editing** | Arrange zones in the interactive Settings canvas or press **Ctrl+Alt+E** (**Edit on desktop**) to draw new zones, drag, and resize directly over your live wallpaper. |
| **Multi-select & batch align** | Select multiple zones or **Select All** to restyle together, and align with one click (**Same Width**, **Same Height**, **Align Left**, **Align Top**, **Distribute H**, **Distribute V**). Lock or hide individual zones anytime. |
| **Desktop icon grid calibration** | Calibrates against real `SysListView32` desktop icon cell widths and row gaps with grid snapping, magnetic alignment guides, and automatic collision separation (including upward-extending title headers). |
| **Templates & named profiles** | Includes 5 grid templates (**2×2 Quad**, **Left Focus**, **3 Columns**, **Bottom Dock**, **Ultrawide 5**) and supports saving up to 24 named layout profiles. |
| **Multi-monitor snapshots** | Automatically remembers up to 12 monitor topology configurations and restores the matching layout whenever displays are connected or switched. |
| **6 materials & wallpaper palette** | Choose from **Blur** (real background blur), **Liquid Glass**, **Acrylic (Frosted)**, **Outline**, **Soft Card**, and **Classic**; includes 4 curated presets plus automatic 3-palette color extraction from your current wallpaper. |
| **Dynamic wallpaper capture** | When using Wallpaper Engine or animated wallpapers, click **Capture Dynamic Wallpaper** in **Appearance & Glass** to resample the live background for sharp Blur and Acrylic zones. |
| **Full typography & styling** | Lossless 101-step opacity/transparency, blur strength (`0–12`), corner radius (`0–80 px`), border width (`0–4 px`) & alpha, soft shadows, custom zone images, subtitles, 3 title styles (**Plain / Top Bar / Pill**), left/center/right alignment, custom fonts, sizes (`10–48`), `HeaderExtra`, bold, and text shadows. |
| **Integrated taskbar control** | Manages **TranslucentTB** cleanly with **7 independent Windows trigger states** and **5 appearance modes**, hot-reloading settings JSON and exiting cleanly when DesktopZones quits. |
| **Pure Wallpaper mode** | Toggle zones only (**Ctrl+Alt+H**) or engage **Pure Wallpaper** (**Ctrl+Alt+B**) to hide all zones, desktop icons, and primary/secondary Windows taskbars at once—restoring everything seamlessly on toggle-off or exit. |
| **Modern Settings & window UX** | Frameless rounded window with live sidebar search, **Solid / Win11 Mica / Acrylic** window backdrops, 8-edge border resizing, maximize (respecting work area), **F11** fullscreen, and full **Ctrl+Z / Ctrl+Y** undo/redo history. |
| **Lightweight & bilingual** | Follows Windows display language or switches immediately between **简体中文** and **English** while keeping your zone names; can trim memory after Settings closes and offers manual **Trim RAM**, **Refresh**, and **Capture** tools. |

## Zone styles and taskbar control

### Zone Materials & Presets

- **6 zone materials**: `Blur` (live blurred wallpaper crop), `Liquid` (specular highlights & refraction depth), `Acrylic / Frosted` (Fluent micro-grain), `Outline`, `Soft Card`, and `Classic`.
- **4 built-in presets**: `Liquid Glass`, `Minimal Frost`, `Midnight Space`, and `Warm Paper`.
- **Smart wallpaper extraction**: Automatically derives 3 harmonious color schemes (clear same-tone, muted soft-mist, and high-contrast) from your active desktop wallpaper.

### 7 Taskbar States × 5 Appearances

Under **Appearance & Glass → Integrated Taskbar Transparency**, configure or toggle each Windows scenario independently (or sync one look across all 7 via **Apply to All States**):

- **7 trigger states**: `Desktop` (base), `Visible Window`, `Maximized Window`, `Start Menu`, `Search`, `Task View`, and `Battery Saver`.
- **5 appearance modes**: `Normal`, `Opaque`, `Clear`, `Blur`, and `Acrylic`.
- **Fine controls**: Per-state color picker & alpha, `BlurRadius`, bottom border visibility (`ShowLine`), and Aero Peek (`ShowPeek`).

## Global shortcuts

All 6 global shortcuts can be customized in **Shortcuts** with conflict detection, `Esc` cancel during recording, and one-click reset to defaults:

| Default Shortcut | Action |
| --- | --- |
| **Ctrl + Alt + D** | Open or focus DesktopZones Settings from any window (or double-click the tray icon) |
| **Ctrl + Alt + E** | Enter live desktop editing mode (draw, move, and resize directly on desktop) |
| **Ctrl + Alt + H** | Toggle visibility of all glass zone frames (keeps desktop icons visible) |
| **Ctrl + Alt + B** | **Pure Wallpaper** — hide all zones, desktop icons, and all taskbars together; press again to restore |
| **Ctrl + Alt + Q** | Close Settings while keeping desktop zones active |
| **Ctrl + Alt + X** | Safely restore desktop icons & taskbars and exit DesktopZones completely |

> Inside Settings, **Ctrl+Z** undoes edits, **Ctrl+Y / Ctrl+Shift+Z** redoes edits, and **F11** toggles fullscreen.

## Quick start

Download the [Windows x64 ZIP](https://github.com/hbin-max/DesktopZones/releases/latest/download/DesktopZones-Windows-x64.zip), extract it, and run `DesktopZones-Setup.exe`. Setup installs for the current user and adds DesktopZones to the Start menu. To uninstall, use **Settings → Apps → Installed apps**. Uninstalling preserves your local layouts and preferences.

If you already run a copy from another directory, turn off sign-in startup in that copy and exit it before opening the installed version. To build from source, follow the steps below.

Tested on **Windows 11 x64**, **.NET Framework 4.8 or later**, and PowerShell. The UI follows Windows display language by default (`简体中文` for Chinese systems, `English` otherwise). Build from the repository root (`app\`):

```powershell
.\build.ps1
```

Place `build\DesktopZones.exe` in a fixed, writable directory before regular use. Layouts are saved by default next to the executable in `data\layout.json` (UTF-8 without BOM).

1. Select **Edit on desktop** (or press **Ctrl+Alt+E**) to draw new zones or drag/resize existing ones directly over your wallpaper; select **Done** when finished.
2. Or arrange and multi-align zones inside the **Zones & Layout** interactive preview, or apply one of the 5 **Quick Grid Templates** under **Profiles & Backup**.
3. Drag your desktop icons into any zone using Windows as usual.

## Sign-in, backup, and exit

### Sign-in & Startup Recovery Guard

First launch registers two tasks for the current Windows user: the main app launches silently in the background ~10 seconds after sign-in, while a separate `StartupGuard` check runs after ~60 seconds to verify health and prompt if recovery fails.

- Turn off **Launch at Sign-in** in **General** to disable both scheduled tasks.
- Use **Repair** under Startup Diagnostics after moving `DesktopZones.exe` to a new folder (installations under the same Windows user share task names; disable auto-start and quit old copies before replacing).
- Exit via **Quit** in Settings, the tray menu, or **Ctrl+Alt+X** to cleanly restore desktop icons/taskbars and stop any managed TranslucentTB process.

### Atomic Persistence & JSON Backup

- History defaults to daily snapshots. Choose weekly or off in Profiles & Backup. With automatic backup on, DesktopZones also records pre-edit snapshots. Plain-text notes live in `data/notes.json` and the move ledger in `data/icon-ledger.json`. Keep the data folder when upgrading a portable copy. Setup does not import portable data automatically.

- Saves are written to `data\layout.json.tmp`, validated by round-trip deserialization, and atomically swapped with `data\layout.json.bak` retention; damaged primary files fall back to `.bak` automatically.
- **Profiles & Backup** supports full JSON **Export** and **Import** (undoable via **Ctrl+Z**). Language preference and scheduled tasks are managed per-machine; custom zone images store local file paths.

### Optional TranslucentTB Component

Use the automatic installer in Settings or choose **Import Portable ZIP** and select the official x64 package. DesktopZones leaves standalone TranslucentTB instances running. To switch to DesktopZones-managed styling, first quit the standalone instance from its own tray menu. [TranslucentTB releases](https://github.com/TranslucentTB/TranslucentTB/releases) · [Upstream GPL-3.0 license](https://github.com/TranslucentTB/TranslucentTB/blob/release/LICENSE.md)

## Repository layout

```text
DesktopZones/
├── src/               # Core C# source and self-tests
├── installer/         # Per-user Windows installer source
├── build.ps1          # One-command build script (zero NuGet dependencies)
├── package.ps1        # Build setup executable and ZIP
├── CHANGELOG.md       # Bilingual release history
├── README.md          # English documentation
├── README.zh-CN.md    # Simplified Chinese documentation
└── LICENSE            # MIT License
```

## Development

Written in pure **C#**, **WinForms**, **GDI+**, and **Win32 APIs**. Builds directly with the x64 C# compiler shipped with .NET Framework—no NuGet restore required.

```powershell
.\build.ps1
$test = Start-Process -FilePath .\build\DesktopZones.exe -ArgumentList '--selftest' -WindowStyle Hidden -Wait -PassThru
Get-Content .\build\selftest-result.txt
if ($test.ExitCode -ne 0) { throw 'DesktopZones self-test failed.' }
```

Self-tests cover layout persistence, grid alignment, caption and font handling, capsule transitions, notes, double-click hiding, inbox rules, file archiving and restore, and wallpaper monitor mapping. Run `.\package.ps1` to build the installer ZIP.

## License

The source code and documentation in this repository are licensed under the [MIT License](LICENSE).
