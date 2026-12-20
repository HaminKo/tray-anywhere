# To do 32: Dividers to group the grid's icons (medium)
Model: Opus 5.5 (changes the tile layout, dragging and the saved order's format)

The user: "a divider that you can insert to better sort items" (asked together with To do 31's search).

## Problem / Goal
Dragging icons into an order (To do 14) helps, but a long section still reads as one block. Wanted: dividers the user inserts within a section to split its icons into groups. Example: in Overflow, a divider after the chat apps (Discord, Teams) and another after the hardware tools (Logitech, X-Rite), so each group is easy to find.

## Read first
- src/TrayAnywhere/GridForm.cs: `LayOut`, `AddSection`, `Slot`, `Rows`, `NearestPlace`, `MoveDragged`, `Drop`, the `Reordered` event; the background right-click menu.
- src/TrayAnywhere/IconOrder.cs: `Key`, `Sort`, `Merge` (it uses `Distinct`, so several dividers need keys that differ).
- src/TrayAnywhere/Settings.cs: `PinnedOrder`, `OverflowOrder`, `SetOrder`, `ResetOrder`, `HasOrder`.
- src/TrayAnywhere/App.cs: `grid.Reordered` (line ~125), the sort before a read shows (~334), `ResetIconOrder`, `NewMenu`.
- src/TrayAnywhere/AppMenu.cs `Create`; src/TrayAnywhere/IconTile.cs (dragging a tile).
- docs/decisions.md 2026-11-19 "Drag to reorder"; docs/todo/31-search.md (a search hides the dividers).
- src/GuiTest/Program.cs: the order steps.

## Approach
- A divider is an entry in the section's saved order list (`PinnedOrder` / `OverflowOrder`) with a key no program or icon name can have, numbered so each is unique (for example `|divider|1`). Old settings files keep working: they just have none.
- It shows as a thin line across the grid; the tiles after it start on a new row. `Slot` and `NearestPlace` then count rows per group instead of one block, which is the main change to the drag code.
- Insert: "Add divider" in the grid's background right-click menu adds one at the end of the section under the click (Pinned if not over one); the user then drags it to its place like a tile.
- Remove: right-click on a divider shows "Remove divider".
- A divider stays in its section, like the tiles. "Reset icon order" removes the dividers too (they are part of the order).
- Dividers stay out of src/Tray: the tray-reading code doesn't know them. App and GridForm deal with a list of icons and dividers per section.
- While To do 31's search is on, the dividers are hidden.

## Ask the user
- A line that starts a new row, or a narrow mark that takes one tile's place in the row? Suggested: a line that starts a new row: groups read clearly; the tile-sized mark would reuse the drag code as it is but can end up at a row's end, where it groups nothing.
- Can a group have a name (a small title above it, like "Pinned")? Suggested: no for now; a plain line, a name later if missed.
- Where is "Add divider": the grid's right-click menu, the settings window, or both? Suggested: only the grid's right-click menu, as the dividers live in the grid.
- A divider at the start or end of a section, or two in a row: show them or hide them? Suggested: show them, so the user can see and drag or remove them.
- Does the build come after To do 31? Suggested: yes, so the search's layout change is already there.

## Test
- Claude: `dotnet build`, `dotnet format --verify-no-changes`, the GUI test with a new step (add a divider through the menu, check the rows after it by the tiles' places, check settings.json, remove it, Reset icon order removes it), screenshots of the grid with a divider (the look changes).
- The user: add dividers in both sections, drag a divider and tiles across it by hand, the order and dividers stay after a refresh and a restart, remove one, Reset icon order clears them.

## Decided (user 2026-12-20, Claude's suggestions)
- A divider is a line across the grid; the icons after it start a new row. No group names.
- "Add divider" only in the grid's right-click menu: at the end of the section under the click (Pinned if over neither). "Remove divider" in the divider's own right-click menu.
- Dividers at a section's start or end, or two in a row, are shown.
- Built before To do 31; the search hides the dividers when it comes (noted in 31's file).
- New icons go at the end of their section: into the last group.
- Going with: a dragged divider moves up and down and snaps to the gap between icons nearest the mouse; tiles drag across dividers; dividers aren't reached with Tab; dividers stay out of src/Tray.

## Progress
- [x] Step A (2026-12-20, tested by the user): refactor, no visible change. src/TrayAnywhere/DragButton.cs holds the press/drag/drop code (`Dragging`, `DragMoved`, `Dropped`); IconTile builds on it. GridForm: `Slots(top, tiles)` walks the list (a divider makes the walk start a new row in step B); `NearestPlace(section, tile)` tries each place and takes the nearest slot, rows first, then columns (tuple compare), so the empty end of the last row still means "last". For step B: give DragButton the pointer's x for a dragged divider (it moves only up and down; its anchor is the right edge of the icon before it, compared with the pointer, by row first), and let Section hold DragButtons.
  - Checks that day: build and format passed; the tray dump failed ("no tray buttons", 0 pinned icons; also without StarCraft's full-screen window, a first guess that was wrong) and the GUI test failed at changing steps in the settings window (button color, size, hotkey box; also on the code before step A); the drag steps passed every run. Neither is from this to-do; a separate session was suggested for the tray dump.
- [ ] Step B: dividers (~300 lines). IconOrder: divider keys (`|divider|N`, unique per section), placing them among the sorted icons, Merge never puts a removed divider back. A divider control (a line, hover border, dragged up and down, snapping by the mouse's x to the gap after an icon); "Add divider" in the grid's menu, "Remove divider" on the divider; Reset icon order clears them (it empties the lists). GUI test step: add through the menu, the next tile starts a new row, settings.json holds the key, remove, Reset clears one; a screenshot with a divider. Docs: README How to use, guide.md, decisions.md, CHANGELOG, CLAUDE.md's must-keep line. Model: Opus 5.5 at high effort (the divider's snapping).
