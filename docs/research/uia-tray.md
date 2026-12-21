# The tray in UI Automation (and what Windows stores about tray icons)

How the Windows 11 taskbar's tray looks to UI Automation, and other places that hold tray icon data. Updated in place; wrong findings are marked wrong, not deleted.

## 2026-11-14: first probe (build 26300.9711, 26H2)
Method: PowerShell 5.1 with System.Windows.Automation, `FindAll(Descendants, ControlType = Button)` under the top-level window with class `Shell_TrayWnd`. Read-only; the overflow flyout was not opened.

### Taskbar windows (measured)
- `Shell_TrayWnd`: the primary taskbar.
- `Shell_SecondaryTrayWnd`: one per other monitor (two here). Not searched for buttons yet.

### Tray buttons on the primary taskbar (measured)
All are XAML (`FrameworkId = XAML`) and support only `Invoke` and `ScrollItem`.

| AutomationId | ClassName | What |
|---|---|---|
| `NotifyItemIcon` | `SystemTray.NormalButton` | App icons (OneDrive, Session Inbox, one with an empty name) |
| `SystemTrayIcon` | `SystemTray.NormalButton` | "Show Hidden Icons" (the overflow arrow), the input indicators |
| `SystemTrayIcon` | `SystemTray.AccentButton` | Network, Power (battery) |
| `SystemTrayIcon` | `SystemTray.OmniButtonCenter` / `Left` / `Right` | Volume, Clock, Notifications |
| `SystemTrayIcon` | `SystemTray.ShowDesktopButton` | Show Desktop |

- The `Name` is the tooltip text, often several lines, e.g. "OneDrive - Personal\nBacked up and synced". One app icon had an empty name.
- Every element reports the same `ProcessId`: explorer's. So UI Automation does not say which app owns an icon.
- Only `Invoke` (a left click) is offered: no pattern for a right click.
- Odd: the Session Inbox icon's rectangle was 613 px wide (others 48). Still not explained after spike step A; details there.
- Time: ~0.5 s for the whole primary taskbar (all buttons, task list included), measured once with a Stopwatch in PowerShell. A search limited to the tray is faster: measured in spike step A below.

### Coordinates (measured numbers, interpretation inferred)
In the same PowerShell process, UI Automation gave the primary taskbar as `0,1528,2560,72`, while WinForms `Screen.AllScreens` gave the primary screen as 1707x1067. So UI Automation returned physical pixels and WinForms returned values scaled by 150 %. The app must be per-monitor DPI aware and use one kind of coordinates throughout.

### Windows' tray icon list in the registry (measured)
`HKCU\Control Panel\NotifyIconSettings` holds one subkey per tray icon Windows has seen (51 here). Values: `ExecutablePath`, `IconGuid`, `IconSnapshot`, `InitialTooltip`, `IsPromoted`, `Publisher`, `UID`.
- `IconSnapshot` is a PNG (178 to 3607 bytes seen): a picture of the tray icon, possibly older than the current one.
- `IsPromoted = 1` means "shown on the taskbar" (OneDrive and powershell.exe here); missing means hidden in the overflow.
- `InitialTooltip` is often empty.
- Old entries stay: one exe can have several (claude.exe 6, vlc.exe 3). So this is "icons ever seen", not "icons now".
- Undocumented: may change in a Windows update.
- Possible use (untested): match tray items to entries to get the owning exe and a real icon picture, instead of the exe's own icon.

## 2026-11-14: Referencing UI Automation from .NET 10 (measured, SDK 10.0.404)
- `System.Windows.Automation` (UIAutomationClient.dll, UIAutomationTypes.dll) is in the `WPF` profile of the Windows Desktop framework: `FrameworkList.xml` in the SDK's `packs\Microsoft.WindowsDesktop.App.Ref\10.0.15\data`.
- A `net10.0-windows` library with only `<UseWindowsForms>true</UseWindowsForms>`: build fails, CS0234 "The type or namespace name 'Automation' does not exist in the namespace 'System.Windows'". With `<UseWPF>true</UseWPF>`: builds. Used in src/Tray/Tray.csproj.
- A project that only references src/Tray (TrayDump, a plain console program without UseWPF) still gets `Microsoft.WindowsDesktop.App` in its runtimeconfig and runs.
- `AutomationElement.RootElement.Current.Name` is an empty string on this PC, so it is no use as a check. Finding `Shell_TrayWnd` among the root's children works from the .NET 10 console.
- Not tried: `<FrameworkReference Include="Microsoft.WindowsDesktop.App" />` (the whole framework, both profiles).

## 2026-11-14: Spike step A: the visible tray items (build 26300.9711)
Method: read-only PowerShell probes (a tree dump that skips the task list, the same read with and without DPI awareness, the read split into timed phases), then TrayDump (C#, .NET 10) on the live taskbar.

### Where the tray buttons are (measured)
- Path: `Shell_TrayWnd` → child pane with class `Windows.UI.Input.InputSite.WindowClass` → the tray buttons are that pane's **direct children**, left to right. Read with `FindAll(TreeScope.Children, AutomationId = NotifyItemIcon or SystemTrayIcon)`. Used in src/Tray/Taskbar.cs. **Changed on 2026-12-20 (build 26300.10251):** the buttons are now `TaskbarFrame`'s children; see "2026-12-20: tray buttons inside TaskbarFrame".
- The same pane also holds `TaskbarFrame` (class `Taskbar.TaskbarFrameAutomationPeer`): Widgets, Start, Search, Task View and the task list buttons. Searching only the pane's direct children never walks into it.
- Other children of `Shell_TrayWnd`: `TrayNotifyWnd` (the old Win32 tray window, covering the tray area, no UI Automation children) and `ReBarWindow32` → `MSTaskSwWClass` "Running applications". Neither holds tray buttons.
- 12 buttons here: 3 `NotifyItemIcon` (Session Inbox, one with an empty name, OneDrive) and 9 `SystemTrayIcon` (Show Hidden Icons, two input indicators, Network, Volume, Power, Clock, Notifications, Show Desktop). The tray shows these 12 in the same order (compared with the probe's output, not yet by the owner).
- App buttons have a 24x24 `Image` child: the icon itself.
- Session Inbox, still odd: the button is 613 px wide (x 1947 to the screen's right edge, 2560), but its first `Image` child is a normal 24x24 at 1959,1552; a second `Image` (`MainVisual`) reports an empty rectangle (infinite values). Cause unknown. It matters for a simulated click at the button's centre (step D): that point lands on the Volume button. The `Image` child's rectangle is the better target.
- Names: the tooltip text. Lines are separated by `\r` and/or `\n`. The clock's date holds invisible format characters (Unicode category Cf; they print as "?" in PowerShell and vanish when TrayDump drops Cf characters; probably left-to-right marks, inferred). The Session Inbox name changes while it runs (it is that tool's own tooltip).

### Coordinates and DPI (measured)
- The same rectangles with and without `SetProcessDpiAwarenessContext(PerMonitorV2)` (PowerShell probe): the XAML tray buttons report physical pixels either way. So TrayDump needs no DPI manifest. The app (To do 3) still needs to be per-monitor aware for its own window and screen coordinates (see "Coordinates" above).
- The InputSite pane itself reports `0,1528,1706,48` in both modes: width and height scaled by 150 %, the position not. Not used.

### Time (measured)
- Phases, PowerShell, 4 runs, the later 3 warm: finding `Shell_TrayWnd` with UI Automation among the desktop's 35 top-level windows (`RootElement.FindFirst(Children, ClassName)`) 97 to 371 ms; Win32 `FindWindow` + `AutomationElement.FromHandle` 1 to 5 ms; finding the pane 7 to 9 ms; `FindAll` of the buttons 11 to 13 ms; reading Name, AutomationId and BoundingRectangle of 12 buttons 10 to 12 ms.
- TrayDump with the UI Automation desktop search: first read 248 to 308 ms, second read 125 to 148 ms (3 runs).
- TrayDump with `FindWindow` (the code now): first read 106 to 136 ms (includes loading UI Automation), second read 16 to 29 ms in 3 of 4 runs; one 246 ms, not explained. So the planned 2 s refresh of the visible icons costs about 20 to 30 ms.
- Result: src/Tray/Taskbar.cs finds `Shell_TrayWnd` with `FindWindow` (Win32 P/Invoke) and uses UI Automation from there.

## 2026-11-14: Spike step B: the overflow (build 26300.9711)
Method: read-only PowerShell probes with the flyout closed (Win32 `EnumWindows` / `EnumChildWindows` for hidden windows, then UI Automation from the window handles). The flyout was not opened by a probe.

### Where the overflow items are (measured, flyout closed)
- Top-level window: class `TopLevelWindowForOverflowXamlIsland`, title "System tray overflow window.", owned by explorer, **exists while the flyout is closed** (not visible).
- Its Win32 child `Windows.UI.Composition.DesktopWindowContentBridge` has a child `Windows.UI.Input.InputSite.WindowClass` (same class as the taskbar's tray pane). Both are hidden.
- `AutomationElement.FromHandle(top-level window)` shows **no** descendants while hidden (UI Automation skips hidden windows when walking down). `FromHandle(InputSite window)` works: its **direct children** are the overflow buttons, 12 here, all `NotifyItemIcon`, class `SystemTray.NormalButton`, each with an `Image` child. The same as on the taskbar.
- So the overflow can be read **without opening the flyout**: no flicker. Path: `FindWindow` → `FindWindowEx` (bridge) → `FindWindowEx` (InputSite) → `FromHandle` → `FindAll(Children, NotifyItemIcon)`. `FindWindowEx` from the top-level window straight to InputSite finds nothing: it is a grandchild.
- While closed, every button and image reports `BoundingRectangle` empty and `IsOffscreen = true`. So no positions until the flyout opens.
- Names: the tooltip, as on the taskbar. Some start with a space (" Claude", " Discord", " Phone Link - Connected"); the dump trims it.
- The 12 here: Claude, Copilot, Discord, New quick note, Phone Link, Java Update, Google Drive, Safely Remove Hardware, Malwarebytes, Steam, Battle.net, Windows Security. Not yet compared with the open flyout.
- Time: 16 to 28 ms per read (PowerShell, 4 runs, warm), including the three window lookups.
- Explorer had been running for a while, and the flyout had probably been opened in that session. Unknown yet: whether the items are there right after Explorer starts, before the flyout is first opened.

### The hidden list is live (measured)
Method: a ~40-line test program (WinForms `NotifyIcon`, compiled with the .NET Framework `csc.exe` that ships with Windows, in a temp folder) shows a tray icon, changes its tooltip A → B → C → D every 6 s, writes the time of each change to a log, then removes the icon. A PowerShell probe read the hidden overflow meanwhile; the flyout stayed closed throughout (`IsWindowVisible` false at every read).
- A new icon from a new exe went into the overflow (Windows' default for new icons here) and was in the hidden list at the first read, 0.4 s after start.
- Tooltip changes: with reads every 300 ms, each change showed 54 to 240 ms after the program made it (4 changes). With one read 3 s after each change: every read current (4 of 4).
- Removal: gone from the hidden list at the next read after the program removed it (within 1 s, and in the sparse run 3 s later).
- So the overflow can be refreshed as often as the visible icons, without the flyout: the app's refresh decision changed with this (docs/decisions.md).
- One earlier run (one read per phase, exe compiled seconds before) read stale names twice: "A" 2.5 s after B was set, "A B" 2.5 s after C was set. Not reproduced in the two later runs with a logging exe. Most likely the brand-new exe started late (a virus scan of a new file is a usual cause; inferred, not measured), so the program's changes came later than the probe assumed. That run had no log of its own to check.

### Name after a tooltip change (measured)
- The `Name` is the icon's **first tooltip, a space, then the current tooltip**: "TrayProbe A" while the tooltip is still the first one; "TrayProbe A TrayProbe B", then "... A TrayProbe C", "... A TrayProbe D". Not every change appended: only the first tooltip and the current one.
- Fits the leading spaces above (" Claude", " Discord"): an empty first tooltip, a space, then the current one (inferred).
- The new icon's `NotifyIconSettings` entry has `InitialTooltip = 'TrayProbe A'`, the first tooltip. Possible use in step C: match an item by its name starting with an entry's `InitialTooltip` (untested). One test exe got no entry at all within the test (TrayProbeIcon3, shown 15 s); not explained.
- The visible taskbar follows the same rule (one case seen): Session Inbox read "Session Inbox: all clear Session Inbox: 1 session needs you\nvideo-downloader" in TrayDump, its first tooltip and its current one. OneDrive's "OneDrive - Personal\nBacked up and synced" has a line break, not a space: probably one two-line tooltip (inferred).

### After an Explorer restart: no overflow window until the flyout opens (measured)
- Owner's test (2026-11-14): Explorer restarted from Task Manager, tray icons back, arrow not touched: TrayDump found no `TopLevelWindowForOverflowXamlIsland`. Still none about 15 minutes later: a probe listed every window of the shell's Explorer, top-level and nested, and none had "Overflow" or "XamlIsland" in its class. So Explorer creates the window the first time the flyout opens, not at start or after a delay.
- Opening it by script: `InvokePattern.Invoke()` on the "Show Hidden Icons" button. First opening after the restart: window visible after 124 ms, its 12 buttons readable at 163 ms. Invoking the arrow again closes it: hidden 55 ms later. Once the window exists: open 61 ms, closed 123 ms after the first invoke. So the flash lasts about 0.1 to 0.2 s.
- After closing, the window stays (hidden) with its 12 buttons, as before the restart.
- Focus: while open, the flyout is the foreground window; after closing, the taskbar (`Shell_TrayWnd`) is, not the window that had the focus before (a browser window in the probe). `SetForegroundWindow(previous window)` from the probe returned false and changed nothing: Windows doesn't let a background program take the focus.
- The arrow has no language-independent mark: AutomationId `SystemTrayIcon` and class `SystemTray.NormalButton` are shared with the input indicators, `HelpText` and `AccessKey` are empty, patterns only Invoke and ScrollItem. Only its `Name`, "Show Hidden Icons" on this English Windows, tells it apart. It was the first button of the tray pane in every read so far.

### Names after an Explorer restart (measured)
- After the restart, 4 of 12 overflow buttons had an empty `Name`: by their place in the list, probably Claude, Copilot, Discord and Windows Security (inferred; they had names before). Empty while the flyout was hidden, while it was open for 1.5 s, and after it closed again. So it is not the hidden read: most likely those apps added their icons again after the restart without a tooltip (inferred; Windows asks running apps to add their icons again when the taskbar comes back).
- Java Update's icon did not come back; Task Manager's did (it was running, opened for the restart).

### In the code
- src/Tray/Taskbar.cs `ReadOverflowItems(openIfMissing, out openedFlyout)` follows the path above; items get kind `Overflow` and an empty rectangle. Taskbar and overflow share one button reader, and every window lookup uses Win32 `FindWindowEx`.
- If the overflow window is missing and `openIfMissing` is true: invoke the arrow (found by its name), wait up to 3 s for the window to show (else an error, so a slow opening isn't left open), invoke the arrow again to close it, then read. TrayDump passes true and prints a line when it did this.
- TrayDump on the live taskbar: 12 on the taskbar, 12 in the overflow (the same 12 as the probes); overflow read 19 ms, after the taskbar reads in the same process.

## 2026-11-14: Spike step C: owner exe and icon picture (build 26300.9711)
Method: read-only PowerShell probes (registry, processes, COM, PrintWindow), compared with TrayDump on the live tray: 3 app icons on the taskbar (the crash monitor with no name, Session Inbox, OneDrive) and 12 in the overflow (4 with no name since the Explorer restart).

### NotifyIconSettings, in more detail (measured)
- 43 subkeys now (the first probe noted 51; not explained). Root values: `Version` = 3, `MigrationStatus` = "Migration started", and `UIOrderList`.
- `UIOrderList` (REG_BINARY, 344 bytes) is 43 numbers of 8 bytes, little-endian: each is a subkey's name, every subkey once. So it is an order of all entries.
- `ExecutablePath` is either a plain path or `{known-folder GUID}\rest`, e.g. `{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}` = Program Files (x86), `{6D809377-6AF0-444B-8957-A3773F02200E}` = Program Files. All 43 resolved with `SHGetKnownFolderPath` (shell32).
- `IconSnapshot` pictures are 16x16 to 48x48 PNGs. Drawn on one sheet they look like the apps' tray icons.
- One entry per exe and `UID` (or `IconGuid`): two PowerShell scripts with a tray icon each (the crash monitor and Session Inbox, both `powershell.exe`, both UID 1, inferred from the WinForms default) share **one** entry. Its snapshot is the crash monitor's warning triangle; Session Inbox shows a grey circle (seen in a PrintWindow render, below). So one of the two would get the wrong picture.
- An exe that runs doesn't always have an icon: `jucheck.exe` (Java Update) runs, but its icon didn't come back after the Explorer restart. `explorer.exe` has 3 entries (a plug icon with UID 0; Safely Remove Hardware, IconGuid `{7820AE78-…}`; Bluetooth, `{6DA68F06-…}`) and shows 1 icon now. `Malwarebytes.exe` has 2 entries (UID 1 and 2).
- A running check by full path through WMI (`Win32_Process.ExecutablePath`) missed Task Manager: the path is empty for it, probably because it runs elevated (inferred). `QueryFullProcessImageName` with limited query rights may work there (untested).
- Last-write times of the subkeys: 22 of 43 are 2025-04-03 20:29:49 (the same second, probably a migration; inferred), including Steam, Battle.net and OneDrive, whose icons are in the tray now. So entries are not rewritten when an icon is added again, and the time doesn't tell which have an icon now.

### Order (measured, one comparison)
- The overflow's order in step B (names read before the Explorer restart): Claude, Copilot, Discord, New quick note, Phone Link, Java Update, Google Drive, Safely Remove Hardware, Malwarebytes, Steam, Battle.net, Windows Security.
- Today's `UIOrderList`, keeping only entries whose exe runs and that aren't promoted: Discord, Claude, Copilot (`copilotapp.exe`), Malwarebytes (UID 2), New quick note, Phone Link, Java Update, explorer (plug), Google Drive, Task Manager, explorer (Safely Remove Hardware), Malwarebytes (UID 1), Steam, Battle.net, Windows Security, explorer (Bluetooth).
- The flyout's order is that list with the extra entries skipped, **except Discord** (first there, third in the flyout). Discord's subkey was written today at 12:36, after step B's reads, so it may have moved since; unknown. Promoted entries that run: powershell.exe, then OneDrive: the taskbar's order too.

### Dead ends (measured)
- **ITrayNotify** (the undocumented COM interface Chromium used to list and promote tray icons): `CLSID_TrayNotify` `{25DEAD04-1EAC-4911-9E3A-AD0A4AB560FD}`, `ITrayNotifyWin8` `{D133CE13-…}` and the callback `INotificationCB` `{D782CCBA-AFB0-43F1-94DB-FDA3779EACCB}` are registered (proxy in ActXPrxy.dll). `RegisterCallback` returns S_OK with handle 0; Explorer asks the callback for `INotificationCB` but never calls `Notify`, within 2 s of pumping messages (one probe). Chromium's code says the calls came during `RegisterCallback` on older Windows. Not usable here.
- **UI Automation**: every supported property of an app button and its `Image` child, dumped: nothing names the owner (ProcessId is explorer's; RuntimeId is opaque).
- **Win32**: `TrayNotifyWnd` has no child windows on this build, so the Windows 10 way (a `ToolbarWindow32` with each icon's window handle and ID) is gone.
- **Screen copy** (`CopyFromScreen` of the tray area): returned a full-screen window that covered the taskbar at the time, not the icons.
- **The hidden overflow window** has a 0x0 rectangle: `PrintWindow` has nothing to render. Partly wrong (2026-11-18): once the flyout has been opened, the hidden window keeps a rectangle, but `PrintWindow` draws it black, also when it is shown off-screen. See "To do 12".

### The open flyout, captured (measured, 13:10)
- With the owner's OK, a probe opened the flyout, rendered it with `PrintWindow` (it has a rectangle while open: 351x231 here, buttons on a 60 px grid) and cut out each button's `Image` child. Real order: Discord, Claude, Copilot, New quick note, Phone Link, Google Drive, Task Manager, Safely Remove Hardware, Malwarebytes, Steam, Battle.net, Windows Security.
- That is exactly the `UIOrderList` order above with the extra entries skipped: 12 of 12, Discord included. So step B's Discord difference was a move since then. The order holds (one comparison).
- Snapshots can be old: Windows Security's live icon has a green check, its snapshot a yellow warning; Discord's live icon has a red badge, its snapshot none. The other 10 looked the same.
- While the flyout is open, the arrow's `Name` is "Show Hidden Icons Hide" (its tooltip changed to "Hide"; the naming rule from step B), so a search for exactly "Show Hidden Icons" fails then. After closing it is "Show Hidden Icons" again (TrayDump).
- Probe mistake, for later probes: PowerShell passes `$null` to a `string` P/Invoke parameter as an empty string, so `FindWindowEx(..., 'TopLevelWindowForOverflowXamlIsland', $null)` looks for an empty title and found nothing (this window's title is "System tray overflow window."). The probe then took the window as missing and left the flyout open for a few minutes. Use `[NullString]::Value`. The C# code passes a real null.

### Program descriptions as a name hint (measured)
- `FileVersionInfo.FileDescription` of the tray programs: Google Drive, Malwarebytes, Steam, Task Manager, Copilot, Claude, Discord match their icon's name; "Microsoft Phone Link", "Microsoft OneDrive", "Windows PowerShell", "Windows Security notification icon" don't; Battle.net's has an odd character. 17 files in 32 ms (PowerShell, first read).
- Without the description, "Google Drive" has no hint (the exe is `GoogleDriveFS.exe`, no first tooltip), and an order-only guess gives it Java Update's entry.

### PrintWindow renders the taskbar (measured)
- `PrintWindow(Shell_TrayWnd, PW_RENDERFULLCONTENT)` (flag 2) rendered the taskbar with its icons while a full-screen window covered it: arrow, warning triangle, grey circle, OneDrive cloud. 34 to 59 ms for the 2560x72 taskbar (5 runs, PowerShell). The `Image` child's rectangle (24x24 here) gives each icon's place in that picture. It is the live picture, on the taskbar's background (not transparent). Taskbar icons only.

### In the code (step C)
- src/Tray/IconSettings.cs reads the entries in `UIOrderList` order and resolves known-folder paths. src/Tray/IconOwners.cs matches: candidates are entries whose program runs (full paths through `QueryFullProcessImageName` with limited query rights, so elevated programs count) and whose `IsPromoted` fits the icon's place. An icon whose name starts with an entry's first tooltip, or holds its exe's file name or `FileDescription`, takes the first such candidate after the previous match; icons without such a name take the candidates between two matches in order. Each `TrayItem` gets `ExePath`, `OwnerFoundBy` (Name, Order, None) and `Picture` (PNG bytes).
- Taskbar icons: `Taskbar.ReadVisibleItems` draws the taskbar once per read and cuts out each app icon's `Image` rectangle. The thread is made per-monitor DPI aware for `GetWindowRect` and `PrintWindow`, so it works from TrayDump, which isn't DPI aware (24x24 crops, measured). `Bitmap` builds with only `<UseWPF>` in Tray.csproj. Overflow icons: the matched entry's snapshot.
- Result on the live tray (TrayDump, 13:16, Task Manager closed by then): 14 app icons, 6 found by name, 7 by order, 1 not found (Session Inbox: its exe's only entry was already taken by the crash monitor). All 13 right, compared with the flyout capture and the names. The pictures were right too, except Windows Security's old snapshot (yellow warning; live: green check).
- Owner's test (2026-11-14): the saved pictures match the taskbar and the open flyout, except overflow icons with a notification badge (Discord's red dot is missing from its snapshot). Session Inbox's live taskbar picture showed its current "2" badge. Stored snapshots come in different sizes (16 to 64 px; Malwarebytes' is 64), so the grid must scale them to one size.
- Time, warm, release build, about 36 % CPU load from other programs: `ReadVisibleItems` 77 to 104 ms with the pictures (5 runs; it was 16 to 29 ms without them), of which `PrintWindow` alone was 24 to 58 ms. Overflow 15 to 28 ms. `IconOwners.Find` 43 to 51 ms (registry 1 to 2 ms; the rest is the processes and the exes' version info). So a full refresh costs about 150 ms. First runs were slower (taskbar 238 to 264 ms, owners 83 to 90 ms).
- Known limits, not seen here (code review): a short exe name or description inside an unrelated tooltip (e.g. "Code" in "Unicode") is a false name match and shifts the order matches after it; a running program without an icon that sits before the last unnamed icon of a gap shifts the icons after it (seen later with VLC, "Pictures between reads"; fixed in To do 9, below); an entry without `IsPromoted` that Windows shows on the taskbar would count as overflow (new icons went to the overflow here, measured in step B).

## 2026-11-14: Spike step D: left and right clicks (build 26300.9711)
Method: a probe (C# console on .NET 10, per-monitor DPI aware, in a temp folder) clicks one tray button, then lists the visible top-level windows that are new or changed 0.3, 1 and 2 s later, with process, class, rectangle and monitor, plus the foreground window and the mouse position. The mouse was on an external monitor (DISPLAY5 or DISPLAY6) for every click. The owner was using the PC meanwhile, so foreground changes after about 1 s may be theirs (inferred). Only OneDrive, Steam and Discord were clicked (owner's OK).

### Left click: InvokePattern (measured)
- `Invoke()` returned after 31 to 64 ms (3 clicks).
- OneDrive (taskbar): its "Activity Center" window opened on DISPLAY1 just above the icon and became the foreground window within 1 s.
- Discord (overflow, flyout closed, icon with no name): Discord's main window came to the front on DISPLAY6, where it was, as the foreground window.
- Steam (overflow, flyout closed): Steam's tray menu (process steamwebhelper, class `SDL_app`, title "Menu", 253x455) opened on DISPLAY6 at the mouse. A real left click on Steam's icon shows the same menu (owner's test). The menu did not get the foreground and stayed open after the probe ended; posting `WM_KEYDOWN`/`WM_KEYUP` Escape to its window closed it. 0.3 s after the click a hidden Search window (SearchHost) had the foreground, and at 2 s the overflow flyout was open with the mouse on the arrow: not explained, possibly the owner (inferred).
- So **Invoke works on overflow buttons while the flyout is closed**: no flyout, no flash. This was untested before step D.

### Right click: IUIAutomationElement3::ShowContextMenu (measured)
- Returned S_OK after 17 to 26 ms (2 clicks).
- Discord (overflow, flyout closed): Discord's tray menu (class `Chrome_WidgetWin_1`, 224x218, no title) opened on DISPLAY6 at the mouse and got the foreground. A left click opened the main window instead, so ShowContextMenu is a real right click here, and it works while the flyout is closed.
- OneDrive (taskbar): the Activity Center again, the same as a left click. A real right click on OneDrive's icon does the same (owner's test).
- Not needed, so not built: a simulated mouse click on the icon (moves the mouse, needs the icon on screen, and lands in a full-screen window that covers the taskbar), and opening the flyout for overflow clicks.

### Where the menu or window appears (measured, 3 apps)
- Up to the app: Steam and Discord put their menus at the mouse, on the external monitor; OneDrive puts its Activity Center above its icon on the primary taskbar. So in the grid most menus should open next to the mouse (inferred from 2 of 3 apps).
- Wrong (2026-12-03): many apps (Qt programs such as OBS, Windows' own such as Windows Security) open their menu at the point Explorer sends with the click, which is on the main monitor. See "2026-12-03: right-click menus on the main monitor".

### Calling ShowContextMenu from .NET (measured)
- .NET's System.Windows.Automation has no right click, and UIAutomationCore.dll exports no plain function for it (its name appears only in the DLL's type information). So it takes COM UI Automation: create `CUIAutomation` (CLSID `{FF48DBA4-60EF-4201-AA87-54103EEF594E}`), get the pane with `IUIAutomation::ElementFromHandle(pane window)`, find the button among its children, ask it for `IUIAutomationElement3` (`{8471DF34-AEE0-4A01-A7DE-7DB9AF12C296}`) and call `ShowContextMenu`.
- `ShowContextMenu` is entry 91 of the interface's method table (3 of IUnknown, 82 of IUIAutomationElement, 6 of IUIAutomationElement2, from uiautomationclient.h). The probe called it there and Discord's menu opened, which confirms the number.
- The overflow now had 11 icons (Task Manager closed); 3 with no name (Discord, Claude, Copilot, by order).

### In the code (step D)
- `Taskbar.ReadButtons` stores each item's button and its pane's window in an internal `TrayButton` on `TrayItem`. src/Tray/TrayClicks.cs: `LeftClick` invokes the stored button; `RightClick` creates `CUIAutomation`, walks the pane's children (control view) to the one with the stored button's runtime ID, and calls `ShowContextMenu` at entry 91. Any failure becomes an InvalidOperationException.
- TrayDump on the live tray: `rclick` on Discord (overflow) opened its menu, `rclick` on OneDrive (taskbar) and `click` on Discord ran without error; 29 to 82 ms per click, start of the COM object included. A bad number prints a message, exit 1.
- Owner's test (2026-11-14): `click` and `rclick` on Steam, Discord and OneDrive did what a real click on each icon does, and each menu appeared where expected (Steam and Discord at the mouse on the external monitor, OneDrive above its icon).
- Probe mistake, for later probes: pressing Escape with `keybd_event` to close a menu goes to whatever window has the focus; twice the menu had already closed and the key went to another program. Post the key to the menu's own window instead (worked for Steam's menu), or leave the menu to the owner.

## 2026-11-14: To do 3 step B: the grid's 2 s refresh (build 26300)

### Pictures between reads (measured)
- `TrayDump pictures` three times, 2 s apart, without the tray changing: 13 of 14 app icons gave byte-for-byte the same PNG each time (taskbar icons drawn live, and overflow snapshots). So the grid can compare picture bytes to tell whether an icon changed.
- The 14th, Copilot's overflow icon (empty name, matched by order), was Copilot's picture in the first read and VLC's in the next two, with `vlc.exe` as its program. VLC had just been started (by another session) and showed no tray icon. So a program that runs, has an entry in NotifyIconSettings and no icon now can take the place of an icon matched by order: a wrong picture and program in the grid, not only in TrayDump. Seen once; the order matching is in `IconOwners.Find` ("Spike step C"). Cause and fix: "To do 9" below.
- That run, Discord, Claude and Copilot had empty names in the overflow (they had names earlier in the day), so 7 of 14 icons were matched by order, which makes such mix-ups likelier. See "Names after an Explorer restart" above.

### CPU of the 2 s refresh (measured, one run)
- A probe (console, .NET 10, Release, in a temp folder) did the grid's read (`ReadVisibleItems`, `ReadOverflowItems(false)`, `IconOwners.Find`) every 2 s for 60 s, with 60 s without reading before and after. CPU time from `Process.TotalProcessorTime`; Explorer is the sum of all explorer.exe processes.
- Reading: the probe 3938 ms CPU in 60 s (6.6 % of one thread, about 130 ms per read); Explorer 7547 ms (12.6 %). Not reading: Explorer 2766 ms and 4547 ms (4.6 % and 7.6 %); the probe under 50 ms. So the reads cost Explorer about 6 % of one thread (estimated from the difference; the owner and another session were using the PC). Reads took 119 to 368 ms, median 187 ms (30 reads).
- 2026-11-15, To do 8: this 6 % is not reliable. Explorer's own load, with the grid closed, wanders between 0 and about 14 % of one thread in waves lasting tens of seconds, so one minute against the next can differ by that much without any read. See "To do 8: the slower refresh" below.

### Steam's menu didn't open (measured, cause unknown yet)
- Owner's test of the grid, about 16:10: a right click on Steam's tile showed nothing. Then `TrayDump rclick 20` and `click 20` (Steam, overflow) each returned without error (59 and 54 ms), but no Steam window became visible (all visible top-level windows of steam.exe and steamwebhelper.exe listed 0.3 to 2 s later). In To do 2 step D (before 13:55) both opened Steam's menu. One steamwebhelper process had started at 13:52. Owner's tests right after: a real right click on Steam's real icon (laptop, overflow arrow) opened its menu; a right click on Discord's tile in the grid opened Discord's menu. So only Steam ignores the forwarded clicks now.
- Possible causes: (1) Steam now shows its menu only if it may take the foreground. A real click comes while Explorer is the foreground program, which can pass that right on; a forwarded click comes while another program is in front. (2) A forwarded click sends Steam other messages than a real one, and Steam now reacts only to the real ones. (3) A stale Steam button: ruled out, TrayDump reads afresh and lists one Steam icon. Test for (1): TrayDump `rclick` fired 5 s after start, with the owner clicking the laptop's taskbar meanwhile (Explorer in front) and once without.
- Result (owner, about 16:15): with Explorer in front, Steam's menu appeared, though not at the mouse; without, nothing. So (1) is the cause: Steam shows its menu only if it may come to the front. Probably Explorer passes that right on when it is in front itself (inferred). Why it worked in To do 2 is not known; the steamwebhelper that started at 13:52 may draw the menu differently (inferred).
- Fix: `TrayClicks` calls `AllowSetForegroundWindow(ASFW_ANY)` before each click, which works when the caller is the program in front (the grid, just clicked). Confirmed by the owner's retest: Steam's menu opened from the grid.

### Where Steam's menu opens (measured, 5 right clicks from the grid, 17:18)
- Method: a logger (PowerShell, per-monitor aware, physical pixels) listed every visible top-level window of every program every 200 ms with the mouse position, while the owner right-clicked Steam's tile. The menu is steamwebhelper's `SDL_app` "Menu" window, per-monitor aware, 378x682 at 150 % and 248x456 at 100 %.
- Top-left monitor (100 %, top-left corner 640,-1080): the menu's corner at the mouse, 2 of 2 (menu opened up and to the left near the right edge, up and to the right near the left edge).
- Right monitor (150 %, top-left corner 2560,-865): the menu's corner at the mouse plus (1280, -432.5), 3 of 3 to within 2 px: menu opening upward and to the right of that point with the grid at the monitor's left edge (left 4038 and 4011), to its left with the grid at the right edge (right edge 7442, beyond the monitor's 6400: off-screen).
- Fits all 5: the corner lands at mouse + monitor's top-left corner x (scale - 1). So at the mouse on the 100 % monitor and on the laptop screen (corner 0,0), and moved on any monitor with other scaling that isn't at 0,0. Why (inferred): two parts of Steam convert between scaled and physical pixels with different origins for that monitor. Steam's own bug; a real click never meets it, because the real tray is on the laptop screen.

## 2026-11-15: To do 7 step A: moving Steam's menu (build 26300)
Method: a logger (C# console, .NET 10, per-monitor aware, physical pixels, in a temp folder, not committed) listed every top-level window that became visible, every 50 ms, with program, class, styles, owner, DPI awareness, place, and the time since the last mouse button release (read with GetAsyncKeyState every 10 ms). 1.5 s after Steam's "Menu" window showed, it moved it with `SetWindowPos` (no size change, no z-order change, no activation) so that a corner sat at the mouse, opening up and to the right, flipped where there was no room. The owner right-clicked Steam's tile twice on the right monitor (150 %), and clicked Discord's and OneDrive's tiles.

### Steam's menu (measured, 2 right clicks)
- One window for every menu: steamwebhelper, class `SDL_app`, title "Menu", 380x682, styles POPUP, CAPTION, SYSMENU, MINIMIZEBOX; extended styles TOPMOST and TOOLWINDOW; owned by another steamwebhelper window; per-monitor aware. Created at the first right click, then hidden and shown again: the second click showed the same window.
- Timing: visible 157 and 281 ms after the button release. The first time it showed at 32767,32767 and was put in place 80 ms later; the second time it showed at its previous place and was put in place 76 ms later. So a mover must not act on the first place it sees.
- Place: mouse 6325,991, menu (7225,-124)-(7605,558): its bottom-right corner at mouse + (1280, -433), fully off-screen (the monitor ends at 6400). Mouse 3155,1004, menu (4436,-111)-(4816,571): its bottom-left corner at mouse + (1281, -433). Both fit the formula in "Where Steam's menu opens" to within 1 px.
- The move worked: `SetWindowPos` returned true, and the menu stayed where it was put (no move back while open). The owner saw it appear at the mouse ("steam menu moves"). When the menu closed, Steam first moved it back to its wrong place, then hid it (78 ms).
- Hover and a click on an item after the move (owner, 2026-11-16, setting back on): the highlight follows the mouse, and "Store" works. In the first two tries the menu was closed by a click outside it.
- It took the foreground when it showed.

### Moving it at once (measured, 2026-11-16 00:42, setting on, 16 right clicks)
- The logger looked for Steam's menu by class and title (`FindWindow("SDL_app", "Menu")`) every ~15 ms during 1.5 s after a right click, and moved it whenever it was visible and the click wasn't within 50 px of it.
- First move 51 to 246 ms after the button release, as soon as the menu showed at its previous place; Steam then put it at its wrong place 13 to 35 ms later, and the logger moved it again. So two moves per opening.
- On every close, Steam first moves the menu back to its wrong place while it is still visible, then hides it 30 to 90 ms later (seen on every close in this run and the earlier ones).
- Owner (2026-11-16): "it feels instant, but if I spam I can see a flash at a wrong spot very briefly". The flash comes from Steam's own moves (at opening and before closing): a mover outside Steam can only correct them after they happen, here within ~15 ms (one check), about one frame at 60 Hz (estimate).

### Moving it from a WinEvent hook (measured, 2026-11-16 01:04, setting on, 49 openings)
- Instead of checking every 15 ms, the logger set two out-of-context WinEvent hooks (`SetWinEventHook`: EVENT_OBJECT_SHOW to EVENT_OBJECT_HIDE, and EVENT_OBJECT_LOCATIONCHANGE; WINEVENT_SKIPOWNPROCESS), handled on its own message loop. For a window event (OBJID_WINDOW) of class `SDL_app`, title "Menu", process steamwebhelper, it moved the menu whenever it was visible and the mouse wasn't within 50 px of it. Nothing runs inside Steam.
- Lag from Steam's event to the move, by `GetTickCount` (15.6 ms steps): at show, 0 ms in 41 of 49 and one step (15 to 16 ms) in 8; after Steam's own move, 0 ms in 59 of 60 and one step in 1. Our own move raises a LOCATIONCHANGE too; the menu is then near the mouse, so it is left alone (no loop).
- Owner, spamming right clicks with the grid in the left half of the right monitor: "much better - spamming makes it only flash very briefly every like 15 spam clicks or so" (with 15 ms checks: a flash at most spam clicks). The remaining flashes may be the late corrections (inferred, not matched one by one).

### Other windows in the same run (measured)
- Discord's tray menu (right click): `Chrome_WidgetWin_1`, no title, 416x479, POPUP; TOPMOST and TOOLWINDOW; no owner; shown 264 ms after the click at (6009,512)-(6425,991) with the mouse at 6045,937: at the mouse, 25 px past the monitor's right edge (probably its shadow, inferred). Discord's main window was already open, so the left click showed no new window.
- OneDrive's Activity Center (left click): `OneDriveReactNativeWin32WindowClass`, 540x960, POPUP; TOOLWINDOW, not TOPMOST; no owner; system DPI aware; on the laptop screen, 265 ms after the click.
- Unrelated popups that came and went during the run: the owner's Session Inbox popups (POPUP; TOPMOST, TOOLWINDOW, NOACTIVATE), in the bottom-right corner of both external monitors, at times unrelated to any click. They look like menus by their styles and sit on the grid's monitor far from the mouse, so a rule for any program's menu would move one that appears within the watch time after a click. Explorer's own popups (overflow flyout, tooltips) appeared on the laptop screen.

### Steam's "Scale text and icons to match monitor settings" off (measured, 23:51, same logger, nothing moved)
- The owner turned the setting off (Steam > Settings > Interface) and restarted Steam. The menu window is now 248x456 on every monitor (380x682 on the 150 % monitor before), still per-monitor aware: Steam no longer scales its content, so the menu is small on 150 % monitors (owner: "the steam menu is small now on my right monitor").
- Right monitor (150 %): at the mouse in 6 of 6 left and right clicks, with the grid in the left half and in the right half (a corner within 15 px of the mouse, 5 of them within 2 px). So the setting removes the offset.
- Top-left monitor (100 %), mouse at 2526,-164, 34 px from its right edge: the first right click opened the menu at the mouse; the second opened it at (2649,-536)-(2897,-80), 123 px right of the mouse and on the right monitor. Seen once; cause unknown. With the setting on, that monitor gave the menu at the mouse 2 of 2 (To do 3).
- So the only upstream fix in reach costs Steam's scaling on the 150 % monitors.

### Where the wrong place comes from
- The forwarded click carries no position: UI Automation's Invoke and ShowContextMenu take no point, and Discord's menu, sent the same way, opens at the mouse. So the app can't be giving Steam a wrong point (inferred from the code and the Discord measurement).
- Known to Steam's users: since Valve moved the tray menu into Chromium (June 2023), it can open in the wrong place with display scaling above 100 %. A 2023 beta's changelog says it fixed "systray menu opening at wrong location for certain Windows scaling settings or when scaling is disabled in Steam" (as quoted in the forum threads, not checked in Valve's own notes). Users report that turning off "Scale text and icons to match monitor settings" (Steam > Settings > Interface, restart needed) fixed it (one user). Tested: see the section above.
- Why real clicks rarely show it (inferred): the real tray is on the primary monitor, whose top-left corner is 0,0, so the offset corner x (scale - 1) is zero there.
- Sources: https://steamcommunity.com/discussions/forum/0/6516193260168858474 (tray menu and Chromium with display scaling), https://steamcommunity.com/discussions/forum/0/6516193260165168475, https://steamcommunity.com/groups/SteamClientBeta/discussions/0/3826413850815275817 (Steam Client Beta threads).

### In the code (To do 7 step B)
- src/TrayAnywhere/SteamMenu.cs: `App.ClickIcon` calls `Watch(point)` before each left or right click goes out. It sets two out-of-context WinEvent hooks (EVENT_OBJECT_SHOW to EVENT_OBJECT_HIDE; EVENT_OBJECT_LOCATIONCHANGE; WINEVENT_SKIPOWNPROCESS) if they aren't set. A menu that shows within 1 s of the last click is moved, and so is every move of it until it hides; one that shows later (from Steam's real icon) isn't. A 1 s timer removes the hooks once the last click is at least 1 s old and no menu being moved is open. Not when the menu hides: a second click on Steam's tile closes the open menu, and its "hidden" event can come in after the second click set its watch (owner's choice).
- Filter at show, cheapest first: OBJID_WINDOW and CHILDID_SELF, class `SDL_app`, title "Menu", then the program's name (hide and move events count only for that window): steamwebhelper (with `--gui-test` also GuiTest). A menu within 50 px of the point is left alone; else its corner goes to the point, up and to the right, flipped left or down where the monitor's free area has no room, then kept inside that area; no move if it is there already.
- The point (`GridForm.MenuPoint`): the mouse if it is over the grid, else the tile's centre (Enter, the menu key, the GUI test's posted right click).
- GUI test: its tray icon, on a right click, opens a window of class `SDL_app` titled "Menu" (src/GuiTest/SteamLikeMenu.cs: RegisterClass, CreateWindowEx, shown without activation) 1280 px right of and 433 px above the tile's centre; the test checks that the app moves it so a corner is at that centre (passed, 2026-11-16, first run).

## 2026-11-15: To do 8: the slower refresh (build 26300)
The grid now reads every 2 s only while the mouse is over it, else every 10 s (docs/decisions.md, 2026-11-15).

### CPU with the grid open and unused (measured)
- Method: a PowerShell script (not kept) started the published Release app with a temp settings file, measured 60 s with the grid closed, opened the grid with a posted `WM_HOTKEY`, waited 1 s, measured 60 s with it open, closed it and measured 60 s again. CPU time from `TotalProcessorTime`, sampled every second; Explorer is the sum of all explorer.exe processes. The grid was never in front and the mouse never over it (sampled every second). The same run then measured the previous commit's app (2 s refresh). 26 icons in the tray then (16 app icons).
- The app, grid open and unused: new 1359 ms in 60 s (2.2 % of one thread), old 2891 ms (4.8 %). An earlier run of the new one: 1141 ms (1.9 %). Closed: 0 to 31 ms per minute for both.
- Reads every 10 s, as meant: the app's CPU came in single seconds 9 to 10 s apart (6 reads), 110 to 330 ms each. With the old 2 s refresh, 60 to 140 ms each (30 reads). So a read after a 10 s pause costs about twice a read 2 s after the last (inferred: caches gone cold), and the app's CPU fell by about half rather than to a fifth (Claude's estimate before measuring: 1.3 %, too low).
- Explorer: closed 5.0 %, open 5.9 %, closed again 6.6 % (new); 2.5 %, 8.5 %, 2.4 % (old); and in the first run of the new one 2.4 %, 8.5 %, 2.6 %. The per-second values show no burst at the reads; Explorer's own load rose and fell in waves of tens of seconds in every phase, grid open or not (0 to about 200 ms per second). So the reads' cost to Explorer is below what a minute's measurement can show, for both refresh rates (inferred from the three runs).

## 2026-11-16: To do 9: which entries have an icon now (build 26300)
Method: read-only PowerShell probes (C# through Add-Type for the timed loops), compared with TrayDump on the live tray: 3 app icons on the taskbar, 13 in the overflow (Discord, Claude and Copilot with empty names).

### The order mix-up, reproduced (measured)
- `UIOrderList` holds two VLC entries: a portable VLC (another project's own copy) at position 6, between Claude (5) and Copilot (10), and the installed VLC at 11.
- With the portable VLC started without its interface (`-I dummy`, no tray icon), TrayDump gave Copilot's overflow icon `vlc.exe (order)`; stopped, Copilot again. So the measured case of "Pictures between reads" is this: three unnamed icons, four running candidates in their gap, the extra one in the middle.
- Without VLC the matches were all right, but only because every running program without an icon (Java Update, explorer's plug entry, Malwarebytes' second entry) sat after the unnamed icons of its gap.

### Windows' list has no "shown now" field (measured)
- The 45 subkeys hold only the 7 values from the first probe (`ExecutablePath`, `IconGuid`, `IconSnapshot`, `InitialTooltip`, `IsPromoted`, `Publisher`, `UID`); the root only `Version`, `MigrationStatus`, `UIOrderList`. Last-write times don't tell either ("Spike step C").

### Shell_NotifyIconGetRect answers "is this icon in the tray now" (measured)
- Documented (shellapi.h). It takes an icon's GUID, or a window and the icon's number (uID), and asks Explorer; it works from another process. For entries with `IconGuid`, the GUID alone answers (window ignored).
- For entries with `UID`: asked with each window of the running program (top-level, hidden included, and message-only windows) and the stored UID. S_OK for 11 of the 13 overflow and 2 of the 3 taskbar icons; E_FAIL (0x80004005) for every running entry without an icon: Malwarebytes' UID 2, Java Update, explorer's plug (UID 0) and its Bluetooth entry, MoNotificationUx, the portable VLC.
- The rectangle: an overflow icon gets the overflow arrow's rectangle (1851,1528 48x72, all 11) while the flyout is closed; a taskbar icon gets its own place, the same as its UI Automation rectangle (2 of 2). So it says "there", not where in the overflow.
- **A stale UID gives a false "no"** (2 of 16 icons): Task Manager's entry stores UID -1 (0xFFFFFFFF), but its icon answers to 0. The crash monitor's script makes a new WinForms `NotifyIcon` for each notification, and WinForms numbers them 1, 2, 3... per process, so its live number has moved on from the stored 1 (no answer for 0 to 5, 9, 100, 501). A "yes" was never wrong.
- The icons' windows (from a brute-force run, every window with 10 numbers): Qt `...TrayIconMessageWindowClass` (Battle.net, OBS), `Chrome_StatusTrayWindow` (Copilot), `Electron_NotifyIconHostWindow` (Claude), `TrayiconMessageWindow` (Task Manager), WinForms windows (PowerShell, Malwarebytes), `vguiPopupWindow` (Steam). All top-level or message-only; none needed child windows (Task Manager's 59 and PowerShell's children tried: no answers).
- Time: listing windows (473 top-level, 615 message-only) and processes 21 to 30 ms; 440 GetRect calls 30 to 50 ms (about 0.1 ms each; 3 runs, warm, C# loop). explorer.exe alone has about 180 windows, so its plug entry (no icon) costs about 180 calls each time it's asked.

### In the code (To do 9)
- src/Tray/ShownIcons.cs lists every window once (top-level and message-only, by process) and asks Explorer about one entry: by its GUID, else with each window of its program and the stored UID. src/Tray/IconSettings.cs now also reads `UID` (as unsigned: -1 is 0xFFFFFFFF) and `IconGuid`.
- `IconOwners.PairInOrder` asks only in a gap with unnamed icons and more candidates than icons: it keeps the candidates Explorer shows, and pairs them in order if that leaves one per icon; otherwise the gap's icons get no program (generic picture in the grid). Name matches still use every running entry, so Task Manager's stale UID doesn't matter while its name matches.
- TrayDump, release build, portable VLC running headless: the old build gave Copilot `vlc.exe (order)`, the new one `copilotapp.exe (order)`; without VLC both gave the same 17 app icons.
- Owner's test (2026-11-16): the published app's grid, with the portable VLC started headless while it was open and refreshing: no VLC picture anywhere; Copilot kept its picture.
- Time of `IconOwners.Find` in TrayDump (its first call in the process), alternating builds: old 60 to 64 ms, new 78 to 114 ms (7 pairs, release). So about 20 to 50 ms more per read on this PC, where three gaps need asking at every read.
- Message-only windows can only be listed with a `FindWindowEx(HWND_MESSAGE, previous)` loop: `EnumChildWindows(HWND_MESSAGE)` found 0 of 612 (measured). The loop ends early if the window it is at closes meanwhile; that read may then miss an icon (code review; not seen).
- Known limits, not seen here (code review): an unnamed icon whose stored UID is stale (like Task Manager's) in a gap with an extra program now gets no program, where the old order match may have been right; a gap with as many programs as unnamed icons isn't checked, so an icon without an entry plus a program without an icon in the same gap still shift (both together needed). Seen 2026-12-05 with a second copy's icon as the "icon without an entry"; that case is fixed by To do 24 (it now takes its entry by name), other icons without an entry still shift.

## 2026-11-17: To do 6: no arrow (build 26300)
Method: a read-only PowerShell probe (invokes nothing): the tray pane's buttons on the taskbar through UI Automation, and the overflow window through `FindWindowEx` and its button count. The owner changed the settings by hand.

### Settings' "Hidden icon menu" switch (measured)
- The switch exists on this build: Settings > Personalization > Taskbar > Other system tray icons > Hidden icon menu. Before: the arrow on the taskbar, 4 app icons there, overflow window hidden with 13 buttons.
- Turned off (probe 00:52, no Explorer restart): the arrow is gone from the taskbar's tray pane at once (the first system button is now the microphone indicator). The 13 hidden icons do **not** move to the taskbar: still 4 app icons there, and the overflow window still exists, hidden, with its 13 buttons. So with the switch off, icons are still hidden; the owner just has no way to reach them on the taskbar. "No arrow" does not mean "nothing hidden".
- The switch's value: `HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\TrayNotify`, `SystemTrayChevronVisibility` (DWORD), 0 while off (found by searching HKCU for "Chevron"). Not in `Explorer\Advanced` nor in `NotifyIconSettings`. Undocumented.
- Explorer restarted with the switch off (owner, from Task Manager; probe 00:53): no arrow, and **no overflow window**. 3 app icons on the taskbar. Today's TrayDump: "12 on the taskbar, 0 in the overflow", "Overflow not read: Found no tray button named "Show Hidden Icons"", exit code 1. So in this state the hidden icons can't be read at all: there is no window, and no arrow to make Explorer create one.

### Every icon turned on (measured)
Method: the same probe as a watcher every 2 s, logging each change (01:11), while the owner turned the switch back on and then each hidden icon on in Settings, without an Explorer restart.
- Switch on: the arrow is back at once and `SystemTrayChevronVisibility` is 1. Still no overflow window.
- Turning icons on moved them to the taskbar one by one (3, 4, 6, 8, 9, 11 app icons). With 11 there, the overflow window appeared, hidden, with the 5 still-hidden buttons. Neither the probe nor the owner opened the flyout (the owner turned switches only), so Explorer created the window on its own here; why then, unknown. It then lost one button per icon turned on.
- With the last icon on: **the arrow disappears**, 16 app icons on the taskbar, the overflow window stays with **0 buttons**. Today's TrayDump: "0 in the overflow", exit code 0 (the window exists, so nothing fails).
- Explorer restarted in this state (owner, 01:13): no arrow, **no overflow window**, 16 app icons on the taskbar, `SystemTrayChevronVisibility` 1. Today's TrayDump: "0 in the overflow", "Overflow not read: Found no tray button named "Show Hidden Icons"", exit code 1: the bug this to-do is about.

### So (measured states, switch and restart)
| Hidden icon menu | Icons hidden | Since Explorer started | Arrow | Overflow window |
|---|---|---|---|---|
| on | some | flyout opened once | yes | yes, with them |
| on | some | not opened yet | yes | none |
| on | none | window made earlier | no | yes, 0 buttons |
| on | none | restarted so | no | none |
| off | some | window made earlier | no | yes, with them |
| off | some | restarted so | no | none: they can't be read |

No arrow and no window means "nothing hidden" only while the switch is on; the switch's registry value tells the two apart.

### In the code (To do 6)
- src/Tray/Taskbar.cs `ReadOverflowItems`: when the overflow window is missing it looks for the arrow first (also on refresh reads). No arrow: switch off (`SystemTrayChevronVisibility` = 0) throws an error that names the switch; otherwise (1, or no value on a Windows without the switch) an empty list. With the arrow: as before. `FindArrow` is shared with `OpenAndCloseOverflow`.
- Tested on the live taskbar, the window missing since the 01:13 restart (no extra restart needed): switch off (01:18), TrayDump exit 1 with the switch's message; switch on and every icon on (01:19; this time Explorer created no window while the icons were turned on), TrayDump "25 on the taskbar, 0 in the overflow", exit 0. The watcher saw no window appear during either run, so nothing was opened.
- Owner's test (2026-11-17, the published app): every icon on, no window: the grid showed only Pinned, no problem line, nothing flashed. Switch off, then the 13 icons hidden again (the watcher saw no window appear): Pinned and the switch's message. Switch on: the grid's opening flashed the flyout once and created the window (13 buttons), Overflow shown. Then TrayDump 13 in the overflow, exit 0, and the GUI test passed.
- Known limits, not seen here (code review): while Explorer starts, a read can find the tray pane before its arrow and return an empty overflow for that read (the old icons' buttons are gone by then anyway); the switch off with every icon on reads as an error although nothing is hidden (the message says "hidden icons, if any").

## 2026-11-18: To do 12: live pictures for overflow icons (build 26300)
Method: throwaway probes (a .NET 10 console program in a temp folder, not in the repo). A test tray icon of its own (a WinForms `NotifyIcon`, new exe, so it went to the overflow) changed its colour every 6 s and read its own `NotifyIconSettings` entry every second: the snapshot's colour and the subkey's last-write time (`RegQueryInfoKey`). The owner allowed probes to open the flyout and to show Explorer's overflow window off-screen or transparent for a moment. Result: no way found; the to-do closed as not possible (docs/decisions.md 2026-11-18).

### The snapshot is the icon's first picture (measured)
- The entry, with its `IconSnapshot`, was written 0.1 s after the icon first appeared: a 32x32 PNG of the first picture (red).
- It was **not rewritten** in 75 s: 12 picture changes (`NIM_MODIFY`), the flyout opened and closed once (the open flyout showed the current colour), the icon removed. A second run of the same exe 2 min later, starting with another colour (a new `NIM_ADD`), and a third 6 min later: still red, same last-write time.
- So an overflow icon's snapshot shows how the icon looked when Windows first saw that program's icon, which can be long ago (22 of 43 entries were last written on one day in 2025, "Spike step C"). Not tested: whether something else rewrites it (sign-out, an Explorer restart, a change in Settings); Discord's subkey was rewritten once on 2026-11-14 without its badge in the snapshot.

### ITrayNotify sends nothing (measured)
- A C# program on an STA thread with a WinForms message loop: `CoCreateInstance(CLSID_TrayNotify)` works and gives the Windows 8+ interface (`ITrayNotifyWin8`, not the Windows 7 one). `RegisterCallback` returns S_OK with handle 0, then **0 calls** to `INotificationCB::Notify` in 85 s, while the test icon appeared, changed 12 times and went away. `UnregisterCallback` S_OK.
- On Windows 7 (Geoff Chappell's notes) `RegisterCallback` reported every known icon at once, each with its `HICON` and window. On this build the interface is still registered but sends nothing. Confirms "Spike step C" (2 s from PowerShell) with a longer, proper message loop.

### The hidden overflow window can't be made to draw itself (measured)
- Correction to "Spike step C": the hidden window doesn't always have a 0x0 rectangle. After the flyout has been opened once, it keeps its last one (351x231 here, at the flyout's place) while hidden. `PrintWindow(PW_RENDERFULLCONTENT)` then succeeds but draws plain black. Its input window (`Windows.UI.Input.InputSite.WindowClass`) stays 0x0, and the buttons' `BoundingRectangle` stays empty.
- Its styles: `WS_POPUP | WS_CLIPSIBLINGS`, extended `WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOREDIRECTIONBITMAP` (composition content, no window bitmap).
- **Shown off-screen** (`SetWindowPos` at -6000,-6000 with `SWP_SHOWWINDOW | SWP_NOACTIVATE`) for 650 ms: `IsWindowVisible` true, no focus change, but `PrintWindow` plain black at 50, 200 and 600 ms, and the buttons' rectangles stayed empty: the XAML content wasn't laid out or drawn. The same with its input window also sized to 351x231. Afterwards the window was hidden and put back; rectangle and styles read the same as before.
- **Cloaked** (`DwmSetWindowAttribute(DWMWA_CLOAK)`, which would keep it composed but invisible): E_ACCESSDENIED (0x80070005) from another process, so nothing was shown.
- **Transparent** (`WS_EX_LAYERED` with alpha 0) not tried: the off-screen run already showed that showing the window doesn't make Explorer lay out its content, so transparency wouldn't change that (inferred), and it would change the styles of Explorer's own window.
- **Opened by the arrow** (`InvokePattern`, as in "Spike step B"): the buttons get rectangles (60x60) at once, and `PrintWindow` draws the real icons, Discord's red badge and Windows Security's green check included. So only Explorer's own opening draws the content. That is the flash that was already rejected (docs/decisions.md 2026-11-14).
- Not tried, and why: Windows.Graphics.Capture and DWM thumbnails need a window that draws something, and Windows.Graphics.Capture needs WinRT projections from a NuGet package. Hooking `Shell_NotifyIcon` or reading Explorer's memory needs code injected into Explorer (native code, invasive, not "only what ships with Windows").

### Seen once: the flyout stayed open (measured, cause unknown)
- In 1 of 3 open-and-close runs (invoke the arrow, wait, invoke again), the second invoke didn't close the flyout. It stayed open for about 30 s until a probe invoked the arrow again. That run came 15 s after the off-screen probe; the next run closed normally. The app's `OpenAndCloseOverflow` does the same two invokes once per Explorer start; no case seen there.
- Invoke now opens the flyout before it returns: the window was visible at the first check (0 ms; 61 to 124 ms in "Spike step B").

## 2026-11-19: To do 14: where a new icon goes (build 26300)
- A new program's icon (the GUI test's) showed first in the overflow's UI Automation order, before the owner's 13 icons, in 4 GUI test runs (measured). The grid keeps a dragged order and puts icons it doesn't know at the end of their section instead (docs/decisions.md, 2026-11-19).

## 2026-12-03: right-click menus on the main monitor (build 26300)
Owner's report: OBS, Battle.net, Windows Security, Safely Remove Hardware and Malwarebytes open their right-click menu on the main monitor, not at the grid. Monitors that day: DISPLAY2 the laptop screen (primary, 0,0 to 2560,1600), DISPLAY1 on the left (-3840,-559), DISPLAY3 on the right (2560,0), all three at 150 %.

Possible causes, each with its test:
1. The app opens its menu at the point Explorer sends with the click (with NOTIFYICON_VERSION_4 the callback's wParam holds a point), not at the mouse. Test: a tray icon of our own with version 4, clicked through TrayClicks, prints what it gets.
2. The app reads the mouse, but Windows' scaling for apps that aren't per-monitor aware shifts it, as Steam's own bug does. Test: the menu window's DPI awareness, and whether the menu follows the mouse.
3. The app asks Windows where its icon is and puts a window there. Test: where the window lands against the main monitor's work area.

### Where each menu opened (measured)
Method: a probe (C# console, .NET 10, per-monitor aware, physical pixels, in a temp folder, not committed) right-clicked each icon through `TrayClicks.RightClick`, logged every top-level window shown in the next 1.5 s with out-of-context WinEvent hooks, then posted Escape to it. The mouse was on DISPLAY1 every time (at four different places); the flyout was closed; all five icons are in the overflow. The probe wasn't the program in front, so the apps couldn't take the foreground.
- Windows Security (SecurityHealthSystray): class `#32768` (Windows' own popup menu), per-monitor aware, (176,1384)-(573,1600) on the main monitor, 44 ms after the click. Escape closed it.
- Safely Remove Hardware (explorer.exe): `#32768`, per-monitor aware, (236,1470)-(585,1600). Escape closed it.
- OBS (obs64, Qt 6.11): `Qt6111QWindowPopupDropShadowSaveBits`, title "obs64", per-monitor aware, (116,1233)-(398,1601). Neither Escape nor WM_CLOSE posted to it closed it; it was gone some minutes later (closed by the owner, probably).
- Battle.net (Qt 5.15): `Qt5151QWindowPopupSaveBits`, title "Battle.net", per-monitor aware, (116,909)-(478,1601); hidden again 1.4 s after the click (cause not known).
- Malwarebytes: not a menu but a WPF window, class `HwndWrapper[Malwarebytes;;<GUID>]`, title "ModernTrayView", 606x885, owned by another Malwarebytes window, per-monitor aware. Shown at (152,152), moved 13 ms later to (1954,643)-(2560,1528): the bottom-right corner of the main monitor's work area, above the tray. Both times it was gone again within 1.5 s (it probably closes when it doesn't get the focus; inferred).
- The four menus touch the main monitor's bottom edge, at x 116 (OBS and Battle.net), 176 and 236: 60 px apart, the size of an overflow button ("To do 12").

### The point Explorer sends (measured)
- A second probe added a tray icon of its own (`Shell_NotifyIcon`, then `NIM_SETVERSION` 4), which went to the overflow, and clicked it through TrayClicks with the flyout closed and the mouse on DISPLAY1 at -1821,1067:
  - ShowContextMenu: WM_RBUTTONDOWN, WM_RBUTTONUP, WM_CONTEXTMENU, each with the point 56,1857 in wParam (twice).
  - Invoke: WM_LBUTTONDOWN, WM_LBUTTONUP, NIN_SELECT, each with 56,1857.
  - `GetCursorPos` and `GetMessagePos` in the handler: the real mouse, -1821,1067.
- So cause 1. Explorer sends the icon's place, as Microsoft documents for version 4. For an overflow icon with the flyout closed, that point is below the main monitor (y 1857; the screen ends at 1600), and its x follows the icon's column in the closed flyout (56 for this icon, the menus above at 116, 176, 236; inferred from the 60 px steps). Apps that open their menu at that point (the Qt programs and Windows' own here) get it on the main monitor, pushed up onto the screen by Windows or Qt. Apps that read the mouse (Steam, Discord) get it at the mouse.
- Cause 2 ruled out: every window was per-monitor aware, and no menu followed the mouse.
- Cause 3 fits Malwarebytes only: its window goes to the corner of the work area, not to the point.
- For a pinned icon the point is the icon on the main taskbar (Microsoft's documentation; not measured here), so the menu opens there too.

### What could fix it (not built yet)
- Sending the click with the mouse's point instead: needs the program's callback message number, which only Explorer holds (no API reads it; ITrayNotify sends nothing on this build, "To do 12"). Not possible.
- Moving the window after it shows, as SteamMenu does for Steam's menu, by window class: `#32768` (Windows' menu class, used only by menus), Qt's popup class (`Qt…QWindowPopup…`), and Malwarebytes' "ModernTrayView". The owner's Session Inbox popups, the reason a mover for any menu was rejected on 2026-11-16, are WinForms windows with neither class. Not tested yet: whether a moved `#32768` or Qt menu still takes hover and clicks, and how a menu moved to a monitor with other scaling looks (all three monitors are at 150 % now). Step A below: moving works, except for a program that runs as administrator (OBS here).
- Sources: NOTIFYICONDATA, `uVersion` (with version 4, wParam holds the X and Y of the mouse event, or the icon's upper-left corner when the keyboard caused it): https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ns-shellapi-notifyicondataw

### To do 23 step A: moving them (measured, 2026-12-04)
Method: a WinForms probe (per-monitor aware, in a temp folder, not committed) on DISPLAY1 with one button per app. A click read the tray, right-clicked the app's icon through `TrayClicks.RightClick`, and moved the first window of the planned kinds (`#32768`, `Qt…QWindowPopup…`, "ModernTrayView" of Malwarebytes) shown within 1 s to the click, as SteamMenu does: `SetWindowPos` without size, z-order or activation, a corner at the click, later moves corrected until it hides. The owner clicked the probe's buttons, so the probe was in front, as the grid is. All five icons in the overflow, the flyout closed.
- Battle.net: Qt menu shown at (56,909) 16 ms after the click, moved to the click.
- Windows Security: `#32768` at (115,1384), 31 ms, moved.
- Safely Remove Hardware: `#32768` at (176,1470), 47 ms, moved.
- Malwarebytes: the panel showed at (152,152) at 140 ms and was moved; Malwarebytes moved it to its own corner (1954,643) 16 ms later, and the hook moved it back. It stayed open until the next button click, unlike in the first probe (there the probe wasn't in front; inferred).
- OBS: Qt menu at (56,1233); `SetWindowPos` failed with error 5 (access denied), 7 times of 7. It stayed on the main monitor.
- Owner: "OBS is still showing up on my main monitor, the other 4 work".
- Second run, 22:25 (owner): "other 4 works, but battlenet im not seeing anything show up". Battle.net's menu now opened at (-361,910)-(1,1602), the bottom-right corner of DISPLAY1 (the icons had moved up two overflow places: Windows Security at x 236, Safely Remove at 296), and was moved to the click without an error, 5 times.
- Battle.net, measured by Claude (22:29 to 22:31, the probe started from the terminal with a fixed click point, 3 right clicks, once not moved): the menu window is visible, topmost, a tool window with per-pixel alpha (`WS_EX_LAYERED`, drawn with `UpdateLayeredWindow`: `GetLayeredWindowAttributes` fails), not cloaked, and takes the foreground. But a hit test at its centre falls through to the window behind it, a screen capture of its rectangle (BitBlt with `CAPTUREBLT`) shows only the windows behind, and `PrintWindow` gives a black picture, at 150 ms and 600 ms after it shows, moved or not. It hides itself 0.7 to 1.0 s after the click with no click or key. So it draws nothing, also unmoved: not caused by the move. After the move Qt moved it 1 px down (its own rounding at 150 %). In the morning run (opened on the main monitor at 56,909) the owner saw it at the click.
- Owner, 22:40: the real tray showed nothing for Battle.net either. After a restart of Battle.net its menu opened on the main monitor again, at (176,909), was moved, and showed ("I restarted the program and it works for battlenet now"). So Battle.net's own glitch, not the move. Whether the place on DISPLAY1 came from the glitch or caused it is not known.
- OBS: the owner leaves it running as administrator (2026-12-04); the README's known limitations name programs that run as administrator.
- Why OBS fails (measured): obs64 runs elevated (token elevation read with `GetTokenInformation`), because its exe has the per-user "Run this program as an administrator" compatibility flag (`HKCU\...\AppCompatFlags\Layers`, `RUNASADMIN`). Battle.net, SecurityHealthSystray, explorer, Malwarebytes and Steam run unelevated. Windows' User Interface Privilege Isolation stops a process from changing windows of a process with a higher integrity level (Microsoft's documentation; error 5 fits it). The click itself still reaches OBS: Explorer delivers it.
- Ways to move an elevated program's menu, none tried: tray-anywhere running as administrator (it then needs a scheduled task to start at sign-in, as Windows doesn't start elevated programs from the Run key; not tested), or `uiAccess` in its manifest (needs a signed exe installed under Program Files, against the 2026-11-18 release decision). Or the owner runs OBS without the flag.
- Source: Windows Integrity Mechanism Design, "User Interface Privilege Isolation": https://learn.microsoft.com/en-us/previous-versions/dotnet/articles/bb625963(v=msdn.10)

### In the code (To do 23 step B, 2026-12-05)
- src/TrayAnywhere/SteamMenu.cs became MenuMover.cs; hooks, timing and placement as in "In the code (To do 7 step B)". The filter at show (`IsMenu`), cheapest first: class `#32768`, or a class starting "Qt" and containing "QWindowPopup", of any program; then the title: class `SDL_app` titled "Menu" of steamwebhelper (with `--gui-test` also GuiTest); title "ModernTrayView" of the program Malwarebytes (process name measured 2026-12-05; the class isn't checked).
- Only the first matching window that shows within 1 s of a click is moved (a flag reset by `Watch`): a submenu that opens later stays at its item. A later show is ignored; the menu hid before it, which ended its moves.
- Since To do 25 (2026-12-06): that first window isn't moved if it shows within 50 px of the mouse but neither within 50 px of the click point nor of where the mouse was at the click (`OpenedElsewhere`; `Watch` notes the mouse): the user opened it in another program.
- First version (without the mouse at the click), GUI check `CheckMenuAtMouse`: right after a left click on the test's tile, the test opened a `Qt0QWindowPopupSaveBits` window at the mouse itself (skipped within 100 px of the grid, or more than 0.8 s after the click) and checked it was still there 1 s later. Measured: on the code before the fix it failed (the window, opened at the mouse at (-354,533), moved to the tile, its corner at (4276,-1413)); with the fix it passed twice. The code review then found that it also left alone a menu at the resting mouse after a keyboard click on a tile, which the mover moved before; hence the mouse at the click.
- Now, GUI check `CheckMenuAtRestingMouse`: the same window at the resting mouse after the test's click (UI Automation, like a keyboard click) must be moved to the tile, a corner at its centre. The user's own case (the mouse moved away) can't be made by the test, which never moves the mouse. Passed in 3 of 3 runs (2026-12-06).
- GUI test (src/GuiTest/Program.cs `CheckQtMenus`): a second right click on the test's tile opens two windows of class `Qt0QWindowPopupSaveBits` (TestWindow.QtLikeMenu) at the main monitor's bottom left, side by side. Checked: the first is moved so a corner is at the tile's centre, and the second is still where it opened 1.5 s later. Passed the first run (2026-12-05).
- Also elevated on 2026-12-05 (token read as in step A): Borderless Gaming (both processes), so its menu can't be moved either. Not elevated: X-Rite Color Assistant (a 32-bit Qt 6 program: Qt6Widgets.dll in its folder), VLC, Malwarebytes.
- X-Rite Color Assistant (2026-12-05, owner's test): once its menu stayed about 1900 px left of the tile, in the middle of the left monitor (owner's screenshot). Measured after (a WinEvent logger, PowerShell with C# through Add-Type): its menu is class `Qt642QWindowPopupDropShadowSaveBits`, positioned while hidden at (-2365,763)-(-1919,1321), then shown, 44 to 213 ms after the click. A right click posted to its tile in the owner's grid: moved to the tile 25 ms after it showed. The owner's 3 real right clicks a few minutes later (5 menus, the owner clicking fast): each new menu window moved to the tile within about 25 ms. So the first failure wasn't reproduced; cause unknown. If it comes back: run the logger again and note what came just before. (Wrong: the menus were moved, but not to the tile; they ended about (-1920,-280) from it, which was read as the logger's mouse being off. Replaced by "X-Rite's menu, measured" below.)
- That logger's `GetCursorPos` gave the mouse shifted by about (+1920,+280) from the tile's physical place, the monitor's top-left corner times (1 - scale) as in Steam's bug, while `GetWindowRect` gave physical places: powershell.exe's own DPI setting wins over the script's `SetProcessDpiAwarenessContext` (inferred). Read mouse points from such a probe with care. (Wrong: the mouse was right; the menu was off by DISPLAY1's top-left corner, then (-3840,-560), times 0.5. What is right: `SetProcessDpiAwarenessContext` fails in powershell.exe, so a probe calls `SetThreadDpiAwarenessContext` instead, as the logger below does.)

### X-Rite's menu, measured (2026-12-05 evening)
- Owner: "The x-rite menu opens at [the wrong] spot from every monitor", with screenshots from the left monitor (the menu in its upper middle, the grid at its bottom right) and the right one (the menu cut off at its top right).
- Monitors that evening (physical pixels): DISPLAY2, the laptop, main, (0,0)-(2560,1600) at 150 %; DISPLAY1, left, (-3840,-1440)-(0,720) at 150 %; DISPLAY4, the wide one above the laptop, (0,-1440)-(3440,0) at 100 %; DISPLAY3, right, (3440,-1440)-(5360,-360) at 100 %.
- Logger in physical pixels (`SetThreadDpiAwarenessContext` per-monitor v2; right clicks read by polling the button, no hook): one right click on X-Rite's tile per monitor. Its menu showed 113 to 141 ms after the click and the app moved it each time. It ended where the app sent it only on the laptop. Elsewhere it ended at 1.5 × (O + (N - O) / s): N the point the app sent, O the top-left of the monitor N is on, s that monitor's scale. That is N + (-1920,-720) on DISPLAY1, 1.5 × N on DISPLAY4 and DISPLAY3 (from DISPLAY4 it landed on DISPLAY3). 4 of 4 fit; the earlier run's 3 fit too, with DISPLAY1 then at (-3840,-560).
- Why (measured): X-Rite's windows are system DPI aware (`GetWindowDpiAwarenessContext`: 1, `GetDpiForWindow` 144); X-Rite's exe sets it itself (it imports `SetProcessDpiAwarenessContext`; no qt.conf, nothing in its manifest or Windows' compatibility flags). Every other Qt program here (Battle.net Qt 5.15, OBS Qt 6.11, a Python Qt 6.12 program) and Steam's helper are per-monitor aware (2). A system-DPI-aware window of a probe's own (WinForms), moved the same way from a per-monitor-aware thread, ended exactly where sent on all 4 monitors. So Windows places it right and X-Rite (Qt 6.4) then puts its menu somewhere else itself (only one "moved" event follows the app's move).
- What it means (inferred from the formula): X-Rite can't show its menu anywhere 1.5 × (O + (N - O) / s) can't reach, which includes the right half of DISPLAY1 (x from -1920 to 0), where the owner's grid is. Its own places fit this: the bottom-right corner of that reachable part, (-2365,-558)-(-1919,0) that evening and (-2365,763)-(-1919,1321) with the earlier layout. So no move by the app can bring it to a tile there.
- Fixed without code (2026-12-06): the owner ticked "Override high DPI scaling behavior: Application" on X-Rite's exe (Windows' `HIGHDPIAWARE` flag in HKCU's AppCompatFlags\Layers, read after) and also updated X-Rite from 2.31 to 2.70 (Qt 6.4.2 to 6.8.3, its window classes now `Qt683...`). Its windows are now per-monitor aware (awareness 2, measured), and its menu opens at the click on every monitor (owner: "the windows setting fixed it"). Which of the two fixed it is not known: not tested apart. Decision: docs/decisions.md 2026-12-06.
- Side note for probes: X-Rite's menu opened with TrayDump `rclick` and moved once by a probe closed 0.5 s after it opened, and X-Rite's main window opened (once; cause not known). A probe that wants the menu open longer should not open it this way.

## 2026-12-05: wrong pictures from a program with two icons (measured)
Owner, during To do 23 step B's test: two Malwarebytes tiles in the grid; a click on the left one reached VLC.
- TrayDump: two VLC icons, "VLC media player" (`vlc.exe (name)`) and "VLC media player 2026-12-04 21-05-29.mkv - Paused" (`Malwarebytes.exe (order)`); two "Borderless Gaming" icons, the first `(name)`, the second `SamsungMagician.exe (order)`; then Samsung Magician's icon `dotnet.exe (order)`. Three icons with another program's picture.
- Running: two vlc.exe (both the installed VLC, started 2026-12-04 21:55 and 23:10) and two BorderlessGaming.exe, each process with its own icon. Windows' list has two vlc.exe entries (the installed and the portable VLC, both stored as "VLC media player"), one BorderlessGaming.exe entry, two Malwarebytes.exe entries (UID 1 "Malwarebytes Free", UID 2 "Malwarebytes"; Malwarebytes shows one icon) and a dotnet.exe entry (the GUI test's icon from a run as `dotnet GuiTest.dll`; dotnet.exe runs for the build server).
- So (read in src/Tray/IconOwners.cs `MatchInOrder`): candidates are the entries whose exe runs, one per exe path, so both copies of a program share one entry (only the installed VLC runs, twice; the portable VLC's entry isn't a candidate). The first copy's icon takes that entry by name; the second copy's name points to it too ("VLC media player 2026-..." starts with the stored "VLC media player"), but the search starts after the last match, so the icon waits for the order pairing. In its gap a program without an icon (Malwarebytes' UID 2, dotnet.exe) has an entry, the counts match, so Explorer isn't asked, and the icons are paired in order: To do 9's known limit "both together needed". (First written as "VLC's name holds the file and state, so it doesn't match by name": wrong, the name does match; replaced by this.)
- Fix idea (To do 24): an icon whose name points to an entry already matched takes that entry too.

### In the code (To do 24, 2026-12-06)
- `IconOwners.MatchInOrder`: an icon whose name points to no candidate after the last match looks back at every candidate before it (taken or skipped), nearest first, and takes the first one its name points to, `(name)`. It doesn't move the search on or end the gap: a second copy has no entry of its own, so it says nothing about Windows' order. Only icons whose name points nowhere wait for the order pairing.
- With the second copy out of the gap, the gap has more candidates than icons, so Explorer is asked (To do 9) and drops the program without an icon.
- TrayDump on the live tray (measured, 2026-12-06 00:19, two Borderless Gaming copies, VLC not running): before, icon 18 "Borderless Gaming" `SamsungMagician.exe (order)` and icon 19 "Samsung Magician" `dotnet.exe (order)`; after, icon 18 `BorderlessGaming.exe (name)`, icon 19 `SamsungMagician.exe (order)`; the other 21 app icons unchanged. Programs: 38 ms before, 39 to 45 ms after (3 warm runs; one cold run right after the build took 446 ms).
- The VLC case (two copies, Malwarebytes' UID 2 in the gap) wasn't running; read in the code, it takes the same path (not measured; the owner's test). Measured later the same day (01:23): two copies of the installed VLC started by Claude (idle, minimized; closed after), TrayDump of the code before the fix and after it on the same tray. Before: icon 23, the second "VLC media player", `Malwarebytes.exe (order)`, and icons 18 and 19 as above (18 by name, 6 by order). After: icons 22 and 23 both `vlc.exe (name)`, 18 `BorderlessGaming.exe (name)`, 19 `SamsungMagician.exe (order)` (20 by name, 4 by order); the other icons unchanged.
- Known limits, not seen here (code review): an icon whose name mentions another running program found earlier ("syncing to OneDrive") now takes that program by name, as the forward search already did for one found later; a gap that now gets asked can drop an unnamed icon with a stale UID (To do 9's first known limit), which leaves it the generic picture where the old order pairing gave the second copy a wrong one; a program with two entries (Malwarebytes) running twice gives the second copy the nearer entry's picture, which may be the other icon's.

## 2026-12-20: tray buttons inside TaskbarFrame (build 26300.10251)
The owner's grid showed only Overflow, with "Taskbar not read: UI Automation found no tray buttons ... under Windows.UI.Input.InputSite.WindowClass"; TrayDump failed the same way. Of two explorer.exe processes, one started 12-18 and one at 2:36 that night (which one runs the taskbar wasn't checked); no Windows update in the event log touched the shell (an Insider build can turn a change on without one; inferred).

### The new tree (measured, control view)
- `Shell_TrayWnd` → InputSite pane → `TaskbarFrame` → Widgets, Start, Search, Task View, the task list's buttons, **then the tray buttons** (Show Hidden Icons, the app icons, Privacy, input indicators, Network, Volume, Power, Clock, Show Desktop). The pane's only child is `TaskbarFrame`.
- Same AutomationIds (`NotifyItemIcon`, `SystemTrayIcon`) and classes (`SystemTray.NormalButton` etc.); the app icons still have an `Image` child. `TaskbarFrame` and the buttons have no window of their own (handle 0).
- `TrayNotifyWnd` and `ReBarWindow32` are unchanged. The overflow window's pane still holds its buttons directly.

### In the code
- src/Tray/Taskbar.cs: `TrayButtonsParent` reads the pane's children if any is a tray button (the old layout), else `TaskbarFrame`'s. The arrow is looked for there too. `ReadButtons` gets the pane's window separately, as `TaskbarFrame` has none.
- src/Tray/TrayClicks.cs: the right click's COM search for the button by runtime ID now looks two levels below the pane.
- Result: TrayDump lists 11 taskbar buttons and 23 overflow icons (exit 0); the GUI test passes (2 pinned, 23 overflow). Right clicks on a real taskbar icon: in the owner's test list.

### Why some overflow pictures differ from the flyout (measured, same day)
The owner compared the grid with the open flyout: NVIDIA without its icon, Little Big Mouse missing, Discord without its dot, also Windows Security's warning (live: green check) and OBS without its red recording dot.
- Discord, Windows Security, OBS: the stored snapshot is the icon's first picture ("The snapshot is the icon's first picture" above); no live picture without opening the flyout (To do 12). Known limitation.
- Little Big Mouse (`LittleBigMouse.Ui.Avalonia.exe`): matched right (by order), but its `IconSnapshot` is a 112-byte 32x32 PNG with nothing in it (fully transparent), so its tile looks empty.
- NVIDIA ("NVIDIA GeForce RTX 4090 Laptop GPU ..."): no program found, so the generic picture. `NVDisplay.Container.exe` runs twice, in session 0 and in the owner's session 1, both as SYSTEM: reading its path fails for both from a normal user (correction, To do 33: already `OpenProcess` with `PROCESS_QUERY_LIMITED_INFORMATION` fails, error 5, not `QueryFullProcessImageName`), so `IconOwners.RunningPrograms` doesn't list it and none of its entries is a candidate. Its entries: 3 for `NVDisplay.Container.exe` (two driver-store folders, `nvlt.inf_…` and `nvlti.inf_…`; one with UID 1051 and first tooltip "NVIDIA Settings", a 128x128 NVIDIA logo; two with a GUID, 16x16 GPU-activity grids) and 1 for `nvcontainer.exe` (GUID, 16x16 grid). The process name (`NVDisplay.Container`) can still be read without rights.

### In the code (To do 33, measured 2026-12-20)
- Which NVIDIA entry is shown (`Shell_NotifyIconGetRect`): only the GUID entry `D36B22A6-…` in the `nvlt.inf_amd64_3f46…` folder (the GPU-activity icon; its snapshot a grey 16x16 chip grid). Not shown: the UID 1051 "NVIDIA Settings" logo (asked with each of the user-session process's 8 windows), the `nvlti.inf_…` GUID entry (that driver folder is gone from disk) and `nvcontainer.exe`'s (not running). So the right picture is the grey chip, not the green logo.
- `IconOwners.RunningPrograms` keeps processes whose path can't be read by their name (`Process.ProcessName` comes with the process list), only those in this session (another signed-in user's programs aren't ours; NVIDIA has a copy in session 1). `ProcessesOf` counts an entry as running by that name only while its exe exists on disk: the stale `nvlti` entry, counted as running, would have joined Windows Security's order group (after Battle.net) and could have cost it its program if Explorer's check failed there. NVIDIA's icon then matches by order, between Malwarebytes and Battle.net. Before/after dump on the same taskbar: only NVIDIA changed (`?` to `NVDisplay.Container.exe (order)`).
- `WithOwner`: a snapshot with no pixel whose alpha is above 0 counts as none; then the exe's icon (`Icon.ExtractAssociatedIcon`, 32x32, as PNG; `TrayItem.PictureFromExe`, counted in TrayDump's summary), else no picture (the grid's generic one). Little Big Mouse now shows its exe's mouse icon.

## Open questions for the spike (To do 2)
- Overflow, step B: answered in "Spike step B". The hidden list is live; it doesn't exist after an Explorer start until the flyout opens once; its order matched the open flyout (owner, 2026-11-14).
- Right click: does `IUIAutomationElement3::ShowContextMenu` (COM UI Automation; not in the .NET System.Windows.Automation wrapper) open the app's menu? Otherwise a simulated right-click on the real icon. Step D: yes, also for overflow icons while the flyout is closed (Discord's menu, measured); no simulated click needed. Details in "Spike step D".
- Owner exe: can tray items be matched to NotifyIconSettings entries reliably? Known answer to test step C against: the icon with the empty name is the owner's crash-monitor script, a .bat that runs a PowerShell script in `powershell.exe` (owner, 2026-11-14; path in docs/local.md). That fits the `IsPromoted = 1` entry for powershell.exe. Step C: no exact link exists (every other source is a dead end), so matching is a best guess from name hints, running exes, `IsPromoted` and `UIOrderList`. It found 13 of 14 app icons, all right (measured once). Details in "Spike step C".
- Session Inbox's 613 px rectangle (step A): why, and does it matter for clicks? In step C's dump it was 48 px wide, like the others. Step D: clicks don't use rectangles (Invoke and ShowContextMenu act on the element), so it doesn't matter for them; still not explained.

## Sources
- UI Automation for Win32: https://learn.microsoft.com/en-us/windows/win32/winauto/entry-uiauto-win32
- System.Windows.Automation (.NET): https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation
- IUIAutomationElement3::ShowContextMenu: https://learn.microsoft.com/en-us/windows/win32/api/uiautomationclient/nf-uiautomationclient-iuiautomationelement3-showcontextmenu
- NotifyIconSettings: no official documentation; own observation on this PC.
- ITrayNotify and INotificationCB: Chromium's chrome/browser/ui/views/status_icons/status_tray_state_changer_win.h (interface layout as Chromium used it; undocumented by Microsoft).
- ITrayNotify::RegisterCallback on Windows 7 (reports every known icon at once): Geoff Chappell, https://geoffchappell.com/studies/windows/shell/explorer/interfaces/itraynotify/registercallback.htm
- DWMWA_CLOAK: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute
- PrintWindow and PW_RENDERFULLCONTENT: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-printwindow
- Shell_NotifyIconGetRect: https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shell_notifyicongetrect
