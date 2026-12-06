# To do 25: Leave other apps' menus alone after a grid click (small)

## Problem / Goal
Found by the code review of To do 23 step B, not seen by anyone: for 1 s after a click in the grid, the menu mover moves the first Windows menu (`#32768`) or Qt menu that any program shows, not only the clicked icon's. Example: a left click on a tile that opens a main window rather than a menu, then within 1 s a right click in Notepad: Notepad's menu jumps to the grid. Owner, 2026-12-05: "Add the todos" (Claude's suggestion: Someday).

## Read first
- src/TrayAnywhere/MenuMover.cs `IsMenu`, `OnWinEvent`; App.cs `ClickIcon`.
- docs/decisions.md 2026-12-04 (any program's `#32768` and Qt menus, the first one only).
- docs/research/uia-tray.md "In the code (To do 23 step B)".

## Approach
- Not by the clicked icon's program: Safely Remove Hardware's menu belongs to explorer.exe and Steam's to steamwebhelper, not to the icon's program, and some icons have no program (To do 9).
- Options for the build session: end the watch at the user's next mouse click outside the grid (a low-level mouse hook, set only during the 1 s watch); or watch only after right clicks (loses Safely Remove Hardware's left-click menu).

## Ask the user
- Worth building before anyone has seen it? Suggested: only once it happens.

## Test
- Claude: the GUI test still passes; a check where a second test window of a Qt class, opened by the test itself (not by its icon) within 1 s of a left click, isn't moved.
- User: left-click a tile that opens a window, then right-click in another app at once: its menu stays at the mouse.
