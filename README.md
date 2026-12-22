# tray-anywhere

Windows 11 shows tray icons (next to the clock, and the hidden ones behind the arrow) only on the main monitor's taskbar. tray-anywhere shows the apps' icons from there (not Windows' own, such as network, volume and the clock) in a small popup on another monitor. Clicking an icon there clicks the real one, with the left or the right mouse button. A row at the bottom of the popup changes Windows' volume and the sound device it plays on.

It uses only what comes with Windows and .NET: no extra libraries.

![The tray-anywhere popup, with its Pinned and Overflow icons, above its floating button](docs/images/grid.png)

## Status
Early. The popup shows the icons and passes clicks on them to the real ones, and the app can start with Windows.

## Install
You need Windows 11 and the .NET 10 Desktop Runtime, free from Microsoft. Install the runtime once:

```powershell
winget install Microsoft.DotNet.DesktopRuntime.10
```

1. Download the newest tray-anywhere zip from the [Releases](../../releases) page.
2. Unzip it into a folder of its own that you keep, for example `Documents\tray-anywhere`.
3. Run `TrayAnywhere.exe` from that folder. tray-anywhere isn't signed, so the first time Windows may say "Windows protected your PC": choose More info, then Run anyway.

To update, choose Exit tray-anywhere (see below), unzip the new version into the same folder, replacing the files, and run it again. Your settings and Start with Windows stay.

To uninstall, turn Start with Windows off, choose Exit tray-anywhere and delete the folder. Your settings stay in `%APPDATA%\tray-anywhere` (paste that into File Explorer's address bar); delete that folder too if you like.

## How to use
- **[The popup](docs/guide.md#the-popup):** press Alt+` (Alt and the key left of 1 on a US keyboard). It opens on the monitor the mouse is on; its X, Escape or the same keys close it. Left- or right-click an icon as you would in the real tray.
- **[Volume](docs/guide.md#volume):** the row at the bottom of the popup changes Windows' volume. Drag the slider; click the speaker to mute or unmute; click the arrow at its right end to pick the sound device.
- **[The floating button](docs/guide.md#the-floating-buttons):** each monitor other than the main one gets a small arrow button just above the clock. Click it to open or close the popup there.
- **[Settings and Exit](docs/guide.md#the-settings-window):** right-click a floating button or the popup's background, then choose Settings... or Exit tray-anywhere. The settings window holds the hotkey, Start with Windows and each monitor's button.
- **[Notifications](docs/guide.md#notifications):** while the mouse is on a monitor other than the main one, Windows' notifications show at its bottom right.

More details, such as searching the popup by typing, dragging icons into your own order, dividing them into groups or using the popup with the keyboard: [docs/guide.md](docs/guide.md).

## Start with Windows
Right-click a floating button or the popup's background, choose Settings... and tick Start with Windows. Windows now starts tray-anywhere from its folder each time you sign in. Untick it to turn it off. If you move the folder, tick it again from the new place.

## Build from source
You need the .NET 10 SDK:

```powershell
winget install Microsoft.DotNet.SDK.10
```

Then download the source (Code > Download ZIP on this page, or `git clone` with the address shown there) and, in that folder:

```powershell
dotnet run --project src/TrayAnywhere
```

`dotnet run` runs the app from its build folder, which the next build replaces. For every day, publish it to a folder of its own and start it from there:

```powershell
dotnet publish src/TrayAnywhere -o publish
.\publish\TrayAnywhere.exe
```

To update, choose Exit tray-anywhere, get the new source (`git pull`, or download it again) and run both lines again.

A console test lists the tray icons the app can find, with the program behind each one:

```powershell
dotnet run --project src/TrayDump
```

Add `-- pictures` to also save each icon's picture to a temp folder, or `-- click 5` / `-- rclick 5` to left- or right-click icon 5 of the list.

A GUI test starts the app with a settings file of its own, works its buttons and popup, and checks what they show. It needs a second monitor, can run while tray-anywhere is running, and shows a test tray icon of its own for a few seconds. It never uses your mouse or keyboard. It does change Windows' volume by 1 % for a moment, then puts it back exactly; it never changes the sound device:

```powershell
dotnet run --project src/GuiTest
```

Add `-- screenshots` to save pictures of the settings window and of the popup on each secondary monitor to a temp folder. Close tray-anywhere first: the pictures are copies of the screen.

How the release zip is made: [docs/releasing.md](docs/releasing.md).

## Known limitations
- Some apps open their right-click menu next to the real tray on the main monitor, not at the popup. tray-anywhere moves the menus it knows to the popup: Steam's, Windows' own, those of apps built with Qt (like Battle.net), and Malwarebytes' window. Others, like OneDrive's window, still open on the main monitor.
- An app that runs as administrator keeps its menu on the main monitor: Windows doesn't let tray-anywhere move it.
- Icon pictures may look a little different from the real tray icons. Hidden icons show the picture Windows saved when the app first showed its icon, so a badge or status change (like a red dot) may be missing.
- The floating button stays on top, so it covers a corner of the window under it (not of a full-screen one: there it hides). Drag it somewhere else, untick "Always on top" for that monitor in Settings... (then any window over it hides it; the hotkey still works), or turn the button off there.
- tray-anywhere isn't signed. With Smart App Control turned on (Windows Security > App & browser control), Windows may block it, and Windows has no way to allow a single app there.
- Keys another program already uses can't be the hotkey: Windows gives them to that program, so the settings window doesn't see them. If another program takes tray-anywhere's hotkey while it is closed, it says so at start and runs without one; pick other keys in the settings window. With no floating button on any monitor, it closes instead; delete [settings.json](docs/guide.md#where-your-settings-are-kept) to go back to Alt+`.
- A Windows update can change how the taskbar is built and break icon detection until tray-anywhere is updated. The same goes for picking the sound device, which uses a part of Windows that Microsoft doesn't document; if it breaks, a note says so and the device stays as it was.
- While a full-screen app or game runs on the main monitor, Windows shows no notifications at all (Do Not Disturb turns on by itself), so there is nothing to move. Settings > System > Notifications > "Turn on do not disturb automatically" can change that, but then notifications also show over your game.
- On Windows in another language than English, notifications don't move, and hidden icons show only after you open the arrow on the main taskbar once after each sign-in: tray-anywhere finds those parts of Windows by their English names.
- When tray-anywhere starts (with Start with Windows, at each sign-in), the hidden-icons panel on the main taskbar may flash open for a moment, and the keyboard focus moves to the taskbar: Windows makes its list of hidden icons only once that panel has been opened.
- With Windows' "Hidden icon menu" turned off (Settings > Personalization > Taskbar > Other system tray icons), hidden icons can't be read after you sign in or Windows restarts the taskbar. Turn it back on to see them.

## Credits
- [.NET](https://dotnet.microsoft.com) and WinForms by Microsoft, MIT license.
- Windows UI Automation, part of Windows.
- How to set Windows' sound device (the undocumented `IPolicyConfig` interface's IDs and method order): as published by [EarTrumpet](https://github.com/File-New-Project/EarTrumpet) (MIT) and [SoundSwitch](https://github.com/Belphemur/SoundSwitch) (GPL-3.0); no code taken from either.

## License
MIT: see [LICENSE](LICENSE).
