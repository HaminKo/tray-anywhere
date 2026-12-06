# tray-anywhere

## Goal
Windows 11 shows tray icons (next to the clock, and the hidden "overflow" ones behind the arrow) only on the primary monitor's taskbar. tray-anywhere shows those icons in a popup grid on a secondary monitor, split into "Pinned" and "Overflow", and passes left and right clicks on them to the real icons. One user (the owner), on one PC.

The owner's hard rules:
- No third-party software, libraries or NuGet packages: only what ships with Windows or .NET (UI Automation, WinForms, Win32 P/Invoke, System.Text.Json).
- Small, readable code: the owner wants to read and understand every line. Plain code over clever code; comments say why.
- The tray-reading code stays isolated in its own files, so a Windows update that changes the taskbar's UI Automation tree is easy to fix.
- Target: Windows 11 24H2/25H2 and later, several monitors with different scaling.

Don't build what's under "Later" in docs/todo.md until asked.

## User and environment
- Windows 11 (this PC: 26H2, build 26300). The laptop screen is primary; two external monitors.
- C# on .NET 10 (LTS) with WinForms; SDK 10.0.404, installed with winget.
- Shell: PowerShell 5.1 in the VS Code terminal.
- Real paths: docs/local.md (gitignored).

## Working style
- One to-do per chat, built with the /build-todo skill (`/build-todo N`, or `/build-todo N, step B` for one step of a bigger to-do); new to-dos are written with /add-todo.
- Commit after each working step; end a step with the finish-step skill.

## Build specifics
- Checks, run from the project folder (TrayAnywhere.slnx there builds every project):
  - After edits: `dotnet build` (warnings are errors), ~10 s.
  - Once per step: `dotnet format --verify-no-changes`, ~11 s; and, from To do 2 on, the tray dump on the live taskbar: `dotnet run --project src/TrayDump`.
  - Once per step, each its own call: the GUI test, `dotnet run --project src/GuiTest`, ~50 s (exit 0; runs beside the owner's tray-anywhere; needs a secondary monitor). A UI change gets a step in it (src/GuiTest/Program.cs), in the same build step.
  - Screenshots, only for a step that changes the look: `dotnet run --project src/GuiTest -- screenshots [DISPLAYn]`, ~10 s, needs a secondary monitor and tray-anywhere not running: ask the owner to Exit it. Per secondary monitor the settings window and the grid with its button, `$env:TEMP\tray-anywhere-gui\settings-DISPLAYn.png` and `grid-DISPLAYn.png` (paths printed), ~400 tokens for all four (estimate).
- Docs to update when behaviour changes: README.md (headline features, install, how to use as a short list, Start with Windows, build from source, known limitations, Credits) and the docs/ pages it links to (docs/guide.md for the details, How to use's included); docs/research/uia-tray.md when the taskbar's UI Automation tree or the reading code changes; docs/research/notifications.md when Windows' toast window or ToastMover changes; docs/research/full-screen.md when FullScreen's rules change; docs/images/grid.png (the README's picture) when the grid's look changes: retake it as docs/decisions.md 2026-11-22 says.
- Must keep working: `dotnet run --project src/TrayDump` lists every icon on the primary taskbar's tray and in the overflow, with each app icon's program (exit code 0; 1 if a read fails); `-- click N` / `-- rclick N` then left- or right-click icon N, overflow icons included, without opening the flyout. `dotnet run --project src/TrayAnywhere`: Alt+` (or the hotkey set in the settings window) opens the grid ("Pinned", "Overflow") on the mouse's monitor and closes it again: on a monitor with a floating button always at it, where the button's arrow points (^ above, v below in the monitor's top half); on one without (by default the main monitor), bottom right, or where it was last dragged there; each button does the same and has Settings... and Exit on right-click, the menu at the click on that monitor (left of or above it where there's no room); Settings... opens the settings window in the middle of that monitor (one at a time: again there it comes to the front, from another monitor it moves there), and its X and Escape close it; at its top it draws each monitor as a box at its place, like Windows' Display settings, with "Main", "Left", "Right" in them and the picked one's full name under them ("Main monitor", or by place from the left, with its size and "(this one)"), and starts at its own; "Show the floating button" turns the picked monitor's button on or off (kept in settings.json; on for secondary monitors and off for the main one by default); under it that button's color (Dark, Windows' accent color, Blue, Green, Orange, Red, Purple; the arrow dark where the light one would barely show), size (Small, Medium, Large; the arrow grows, a dragged place stays) and Always on top (on by default), greyed while the button is off, kept in settings.json by monitor name; a change makes the button again, and a grid open there opens again next to it; the button and the open grid move together while either is dragged; a button hides while a full-screen window is in front on its monitor (also while another monitor has the focus) and shows again after it; the buttons' places and the grid's place on a monitor without a button are kept in settings.json across restarts; the grid stays on top; its X and Escape close it, a click elsewhere doesn't; the gear at its top right closes it and opens Settings... on that monitor; left and right clicks on its icons reach the real ones; a tile dragged within its section moves there without a click, and that order stays across refreshes and restarts (settings.json) until Reset icon order in the right-click menu or the settings window (greyed there while no order is dragged); while open it follows icons that come and go; Steam's tray menu, Windows' own and Qt programs' menus and Malwarebytes' panel open at the click on every monitor (not an elevated program's), a submenu at its item; Windows' notifications show at the bottom right of the mouse's monitor while it is on a secondary one; right-click on its background: the same menu; Start with Windows ticked in the settings window writes the running exe to the per-user Run key, unticked deletes it; it shows no tick while Task Manager's Startup apps has it turned off, and a click clears that. Its "Hotkey:" box shows the keys; a click on it waits for new ones (Escape or leaving the window keeps the old; a letter, digit or other typing key only with Ctrl, Alt or Win; F1 to F24 also alone), which become the hotkey at once and after restarts (settings.json), unless another program has them (the old ones stay, a note says so); Default brings back Alt+`; a saved hotkey another program has taken: a message at start, and the app runs without one (quits only with no floating button). `dotnet publish src/TrayAnywhere -o publish` makes the folder to run from. The GUI test checks these, except the real hotkey and mouse (dragging a button or a tile, a click elsewhere), real programs' menus (it checks windows like Steam's and Qt's menus), a real full-screen video or game (it checks a see-through window of its own), the main monitor's dragged grid place, the grid's menu, "Settings..." a second time, dragging the settings window, signing in with Start with Windows on, where menus appear, and notifications while Windows hides them (a full-screen program) or the mouse is on the main monitor, and a click on a moved one, and a button in Windows' accent color following a change of that color, and the dark arrow on a light accent color, and in the hotkey box keys with Ctrl, Alt or Win, keys another program has, and a hotkey taken at start: those stay in the user's test checklist when a step touches them.
- Review checklist: none yet: the built-in code-review skill.

## Status
Now and next: the "Where we are" block at the top of docs/todo.md.

## Decisions
Reasons, who decided and what was rejected: docs/decisions.md.
- C# on .NET 10 with WinForms; no NuGet packages.
- The grid opens with a global hotkey and with a small floating button, on the monitor the mouse is on.
- Refresh: read everything when the grid opens; while it is open, re-read all icons every 2 s while the mouse is over the grid, else every 10 s (checked every 0.5 s). The overflow is read from its hidden window; the flyout is opened only once, when Explorer hasn't created that window yet, never by the refresh. No window and no arrow: an empty overflow, or an error naming Settings' "Hidden icon menu" while that is off.
- Clicks act on the tray button itself (Invoke; ShowContextMenu through COM UI Automation), not a simulated mouse click; overflow icons without opening the flyout.
- Overflow icons show Windows' stored snapshot (the icon's first picture): no live picture exists without opening the flyout (To do 12's dead ends in docs/research/uia-tray.md).
- An icon's program and stored picture: matched to Windows' tray list by name, then by order; where extra programs run, only those Explorer shows an icon for take part, else no program (generic picture beats a wrong one).
- Settings in `$env:APPDATA\tray-anywhere\settings.json`; autostart via the per-user Run registry key, set by Start with Windows in the settings window for the running copy, which runs every day from `publish/`; a click there wins over a \"turned off\" in Task Manager's Startup apps.
- Checks: `dotnet build` (warnings as errors) and `dotnet format`; no unit tests at first.
- Layout: src/Tray holds only the code that reads and clicks the tray and is the only app project that uses UI Automation (`<UseWPF>`); src/TrayDump is the console tool; src/TrayAnywhere is the app (To do 3); src/GuiTest is the GUI test, which uses UI Automation on the app's own windows.
- GUI test: works the real app through posted window messages and UI Automation, never the real mouse or keyboard; clicks only a tray icon of its own; writes only to `$env:TEMP\tray-anywhere-gui` and its own registry key HKCU\Software\tray-anywhere-gui (the app's `--registry-key`), never Windows' Run or Startup apps keys; runs beside the owner's copy (the app's `--gui-test`: its own lock, no hotkey, and it also moves the test's own window like Steam's menu).
- Tests run at the app's real speed: no test-only option that shortens its timers or waits.
- Tray menus that open far from the click are moved to it by one mover on a WinEvent hook (MenuMover), known kinds only: Steam's menu (misplaced on scaled monitors), Windows' (`#32768`) and Qt's menus of any program and Malwarebytes' panel (opened at the point Explorer sends, below the main monitor for a hidden icon); only the first one within 1 s of a click. No mover for other programs' windows, except Windows' toast window; elevated programs' menus can't be moved; no code for an app that moves its menu away again itself (X-Rite: a Windows DPI setting, in the guide).
- The app's own right-click menu is placed by AppMenu.OpenAtClick (at the click, on that monitor, left of or above it where there's no room), not by WinForms.
- Windows' notification popups (toasts and tray balloons) move to the mouse's secondary monitor: a mover only for the shell's toast window (hook on ShellExperienceHost; move, never resize); always on. Nothing to move while Windows shows none (a full-screen program on the main monitor).
- Releases: a zip of the framework-dependent `dotnet publish` on a GitHub release, version in TrayAnywhere.csproj (docs/releasing.md); no installer, not self-contained, not signed.
- License: MIT (LICENSE), copyright "the tray-anywhere authors", never a personal name or login.
- The repo goes public as it is, its full history and the owner's own commit email included (no clean repo, no noreply address).
- README.md's How to use lists each feature in one or two lines, linking to its section in docs/guide.md, which holds the full text.
- Implicit usings off; a short hand-written .editorconfig.
- Grid: a hotkey, Alt+` by default, set in the settings window (a box that records the keys, and Default); dark; app icons only, tooltip on hover; reads the tray before it shows; stays on top until its X, Escape or the hotkey; draggable within its monitor; a settings gear inside it at the right of its first line (not beside the X: Windows draws that title bar), which closes it and opens Settings. Floating button: one per monitor that has it on (each secondary monitor by default, the main one only if turned on); hidden while a full-screen window is in front on its monitor, checked every 0.5 s (no WinEvent hook). A settings window ("Settings..." in the right-click menu) holds Start with Windows, the hotkey, Reset icon order (greyed while no order is dragged) and, for the monitor picked in it (an outline like Windows' Display settings, at the top), that monitor's button: on or off, color (a row of squares), size, always on top.
- Icon order: the grid's own, dragged within each section, kept in settings.json by the program's file name (else the icon's name); new icons at the end; Windows' order and sections are never changed.

## Project docs
- README.md: for visitors: what it does, install, how to use, autostart, build from source, known limitations, credits, license.
- CHANGELOG.md: user-visible changes per version (Keep a Changelog, plain headings, no version links); the date is set at release (docs/releasing.md).
- docs/guide.md: for users: details the README leaves out, linked from it.
- docs/releasing.md: how to make a release zip and upload it.
- docs/local.md: this PC's paths and copy-ready commands (gitignored).
- docs/todo.md: the to-do list. docs/todo/: one file per to-do. docs/archive/: finished to-dos' files (read only when a to-do names one).
- docs/decisions.md: decisions with reasons.
- docs/research/: one file per topic; the taskbar's UI Automation tree is in uia-tray.md, WinForms and per-monitor scaling in winforms-dpi.md, Task Manager's Startup apps marker in startup-apps.md, release packaging in release.md, Windows' notification window in notifications.md, full-screen windows and the z-order in full-screen.md, the hotkey's key names and key capture in hotkey.md, the docs review before the first release in docs-review.md.

## Never in tracked files
- Personal paths (the user folder, drive paths): they go in docs/local.md.
- The GitHub login used for pushes: it goes in docs/local.md; current files only, old commits that hold it are fine.
