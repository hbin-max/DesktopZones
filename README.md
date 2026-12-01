<h1 align="center">DesktopZones</h1>

<p align="center"><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center"><strong>Give your Windows desktop a place for everything.</strong><br>Arrange existing icons with movable, translucent zones that sit between the wallpaper and the desktop icons.</p>

<p align="center"><a href="#product-walkthrough">Walkthrough</a> · <a href="#what-you-can-do">Features</a> · <a href="#quick-start">Quick start</a> · <a href="#sign-in-and-exit">Sign-in and exit</a> · <a href="#development">Development</a></p>

## Product walkthrough

https://github.com/user-attachments/assets/4a54acd6-bf72-4d92-afbe-a92784b29b99

The walkthrough shows the Simplified Chinese interface.

## Why DesktopZones

A crowded desktop makes routine files harder to find. DesktopZones lets you draw translucent sections, name them, and place your existing desktop icons where you want them. When you move or remove a zone, your icons and files stay where they are.

## What you can do

| Feature | What it does |
| --- | --- |
| **Arrange zones** | Add, rename, move, and resize zones on the desktop or in the settings preview. |
| **Snap to the icon grid** | Align zone boundaries with the Windows desktop icon grid, or turn snapping off to position them freely. |
| **Style each zone** | Set the background color, opacity, corner radius, title font, title transparency, and bold setting independently. |
| **Open settings from the tray** | Double-click the notification-area icon or press **Ctrl+Alt+D**. |
| **Switch the interface language** | In settings, choose **Follow Windows**, **简体中文**, or **English**. The app remembers your choice and keeps existing zone names. |
| **Recover at sign-in** | A check can restart DesktopZones if it did not start, then prompts you if recovery fails. |

## Quick start

Use **Windows 11 x64**, **.NET Framework 4.8 or later**, and PowerShell. The app follows the Windows display language by default and uses English for display languages other than Chinese. Build from the repository root:

```powershell
.\build.ps1
```

Run `build\DesktopZones.exe` from a writable location. For regular use, place the executable in a fixed folder first. The layout is saved locally in `data\layout.json` next to the executable.

1. Choose **Edit on desktop** to edit directly on the desktop or arrange zones in the settings preview.
2. Drag a zone to move it or drag its lower-right corner to resize it. Select **Done** when you finish editing on the desktop.
3. Arrange your existing icons inside the zones using Windows as usual.

## Sign-in and exit

The first launch registers two tasks for the current Windows user. The application starts about 10 seconds after sign-in. A separate check runs after about 60 seconds and attempts recovery if needed.

- Clear **Start at sign-in** in settings to turn off both tasks.
- Use **Repair startup** after moving the executable. Copies under the same Windows user share the task names. Disable startup in the old copy and quit it before replacing it.
- Choose **Exit** in settings or use the tray exit command to end the current session.

DesktopZones uses the desktop background layer provided by Windows Explorer. Behavior can vary with Windows builds and dynamic wallpaper software.

## Development

C#, WinForms, GDI+, and Windows APIs. The build uses the x64 C# compiler shipped with .NET Framework and has no NuGet package restore step.

```powershell
.\build.ps1
$test = Start-Process -FilePath .\build\DesktopZones.exe -ArgumentList '--selftest' -WindowStyle Hidden -Wait -PassThru
Get-Content .\build\selftest-result.txt
if ($test.ExitCode -ne 0) { throw 'DesktopZones self-test failed.' }
```

The self-tests cover layout persistence and recovery, grid geometry, title rendering and settings, and task definitions. Self-test mode leaves sign-in tasks alone.

## License

The source code and accompanying documentation in this repository are available under the [MIT License](LICENSE).
