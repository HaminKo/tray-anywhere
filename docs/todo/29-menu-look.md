# To do 29: The right-click menu in OmniTab's Windows 11 look (medium)

## Problem / Goal
Owner, 2026-12-06: "can we update the gui on right clicking the app to look like the gui of [OmniTab.exe]?" OmniTab is the owner's other app (its folder: docs/local.md). The "gui on right clicking" is the app's right-click menu (Settings..., Reset icon order, Exit tray-anywhere), on the floating buttons and on the grid's background. Today it is WinForms' plain `ContextMenuStrip`: square corners and a light grey background, next to the dark grid and the dark settings window.

OmniTab's tray menu has Windows 11's look since its To do 7 step B (its TrayMenu.xaml; read from its code, not seen on screen in this project):
- a box with 8 px rounded corners, a 1 px border and a shadow;
- Windows 11's dark menu colours: background #2C2C2C, white text, a faint white highlight (alpha 0x0F) with 4 px rounded corners, thin separators (white, alpha 0x15);
- Segoe UI at 14 px (WPF units), rows 49 px apart at 150 % (measured in OmniTab);
- a tick column and a chevron from Segoe Fluent Icons (tray-anywhere's menu has neither ticks nor a submenu).

Goal: the same look for tray-anywhere's menu. Its behaviour stays: the same items, where it opens (at the click on that monitor, left of or above it where there is no room: To do 26), the menu key and Shift+F10, Escape.

## Read first
- OmniTab's folder: src/OmniTab/TrayMenu.xaml (sizes, margins, shadow), the colours at the top of src/OmniTab/TrayMenu.cs, docs/research/tray-menu.md (WinForms' menu beside WPF's Windows 11 style; where WPF places a menu), and docs/decisions.md 2026-12-06 "The tray menu is a WPF menu in a Windows 11 style of OmniTab's own" (why OmniTab didn't restyle its `ContextMenuStrip`).
- OmniTab's menu on screen: `dotnet run --project src/GuiTest -- screenshots menu` in OmniTab's folder saves `$env:TEMP\omnitab-gui\menu.png` (with its Look submenu open, about 2,700 tokens: estimate).
- src/TrayAnywhere/AppMenu.cs: `Create` (the items) and `OpenAtClick` (places the menu by its real size once it shows); FloatingButton.cs and GridForm.cs set it as their `ContextMenuStrip` and call `OpenAtClick` from WndProc.
- docs/research/winforms-dpi.md "2026-12-06: the right-click menu opens on the next monitor" (To do 26's measurements of the menu's size and place on monitors with other scaling).
- src/TrayAnywhere/SettingsForm.cs and GridForm.cs: the dark colours the app already uses; DarkTitleBar.cs: the app's DWM attribute call, the pattern for rounded corners.
- src/GuiTest: `TestedApp.Menus()` and `MenuItem()` find the menu through UI Automation (ControlType.Menu); Program.cs `MenuAtEdge`, `ResetIconOrder` and the Exit step use it.

## Approach
Suggested: keep the WinForms `ContextMenuStrip` and restyle it.
- A `ToolStripRenderer` of the app's own for the background, the rounded highlight, the separator and the text colour, in OmniTab's colours; padding, font and row height like OmniTab's.
- Windows 11's rounded corners and shadow from DWM on the menu's window (`DWMWA_WINDOW_CORNER_PREFERENCE`, as DarkTitleBar sets an attribute on title bars). Not tried on a `ToolStripDropDown`: check first.
- Why this way: `AppMenu.OpenAtClick` already places this menu right on monitors with other scaling (To do 26, measured), the GUI test finds it as it is, and the app stays without WPF. Three items without ticks or a submenu leave little to draw by hand; OmniTab rejected this way for a menu with ticks, headings and a submenu.

The other way: OmniTab's WPF menu (TrayMenu.xaml) ported as it is. Closest to OmniTab, but:
- it adds `<UseWPF>` to the app, which changes a decision (CLAUDE.md: src/Tray is the only app project with it);
- WPF placed OmniTab's menu in the primary monitor's scale, and a monitor with another scale is "not tried" there: tray-anywhere's menu opens on exactly such monitors, so To do 26's placement would be redone for WPF.

So the build starts with a probe of the suggested way (outside the repo): the restyled menu on a 150 % and a 100 % monitor, a screenshot of each beside OmniTab's menu.png. If it can't get close, the WPF way, with the owner's go-ahead.

## Ask the user
- Dark always, like the grid and the settings window? Suggested: yes; OmniTab's light colours only if a light look ever comes.
- Only the right-click menu, not the settings window? Suggested: only the menu; the settings window's look would be its own to-do.
- Rows as tall as OmniTab's (about 1.5 times today's)? Suggested: yes, they are Windows 11's size and easier to hit.
- A separator above "Exit tray-anywhere", as OmniTab has above its Exit? Suggested: yes.
- OmniTab's empty tick column in front of the text? Suggested: no, the menu has no ticks; the text starts at a normal margin, as in Windows 11's menus without icons.

## Test
- Claude: `dotnet build`, `dotnet format --verify-no-changes`, and the GUI test passes as before (the menu found by UI Automation, at the monitor's edge left of and above the click, Reset icon order, Exit). A new check in the GUI test: the menu is dark (a pixel in its margin, as OmniTab's test reads one). Screenshots: this step changes the look, so the screenshots mode gets the menu opened on each secondary monitor's button (`menu-DISPLAYn.png`), compared with OmniTab's menu.png. The README's picture (docs/images/grid.png) shows no menu: not retaken.
- User: right-click a floating button and the grid's background, on a 150 % and a 100 % monitor: the menu looks like OmniTab's (dark, rounded, shadow, rounded highlight under the mouse) and opens at the click as before, left of or above it at a monitor's edge; the menu key and Shift+F10 open it; Escape closes it; Settings..., Reset icon order and Exit work.
