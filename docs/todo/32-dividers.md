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
