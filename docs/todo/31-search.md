# To do 31: Search the grid's icons (medium)
Model: Sonnet 5.5 (a clear design; mostly layout and key handling in one form)

The user: "add a search for items" (asked together with To do 32's dividers: "and a divider that you can insert to better sort items").

## Problem / Goal
With many tray icons, finding one in the grid means scanning every tile. Wanted: type part of a name and see only the icons that match. Example: the grid open with 16 icons, the user types "ste": only Steam's tile shows; Enter left-clicks it.

## Read first
- src/TrayAnywhere/GridForm.cs: `LayOut` (the first line with the gear, then the sections), `AddSection`, `Slot`, `Rows`, `ProcessCmdKey` (Escape closes the grid), `ShowState` (a newer read while open), `MoveDragged` / `Drop` (dragging a tile).
- src/TrayAnywhere/IconTile.cs: what a tile shows; its tooltip text is `TrayItem.Name`.
- src/Tray/TrayItem.cs: `Name` (the tooltip, can be several lines or empty) and `ExePath`.
- src/TrayAnywhere/IconOrder.cs `Key`: the program's file name, the same thing a search could also match.
- docs/guide.md "Using the popup with the keyboard"; docs/decisions.md 2026-11-19 "Drag to reorder".
- src/GuiTest/Program.cs: the grid's steps, to add one for the search.

## Approach
- To do 32 (dividers) is built first: while a search is on, the dividers are hidden and the sections laid out without them.
- A search box on the grid's first line, left of the gear; the "Pinned" title moves to the line under it (or the box gets a line of its own above the sections, the gear at its right: pick what reads better in the screenshot).
- Typing a letter or digit while the grid has the focus goes into the box, so no click on it is needed. The box starts empty each time the grid opens.
- A match: the text appears in the icon's tooltip text or its program's file name, ignoring case. Tiles that don't match are hidden and the sections laid out again without them; a section with no match is left out; no match at all shows "No icons match." on the problem line.
- Enter in the box left-clicks the first match. Down or Tab moves to the tiles, as the keyboard does now.
- Escape with text in the box clears it; Escape with an empty box closes the grid, as now.
- A refresh while a search is on keeps the search: the new read is filtered too.
- Dragging a tile is off while a search is on (the order of hidden tiles would be unclear).
- The grid's size: keep the width; the height shrinks with the rows, or stays (see Ask the user).

## Ask the user
- Honest note for the build chat: with about 16 icons, scanning is often as quick as typing; the search pays off when there are many. Still wanted? Suggested: yes, keep it small.
- Hide or dim the tiles that don't match? Suggested: hide them, so the matches move to the top left.
- Does the grid shrink while filtering? Suggested: no, it keeps its size while open, so it doesn't jump under the mouse.
- Match the program's file name too, or only the tooltip text? Suggested: both.

## Test
- Claude: `dotnet build`, `dotnet format --verify-no-changes`, the GUI test with a new step (type text through posted messages, check that only matching tiles are there by their UI Automation names, Escape clears, Enter on a match clicks the test's own tray icon), screenshots of the grid with a search on (the look changes).
- The user: with the real keyboard, open the grid with Alt+` and with a floating button, type a few letters without clicking the box, Enter clicks the match, Escape once clears and twice closes; an icon that comes or goes while a search is on; dragging is off while searching and works again after clearing.
