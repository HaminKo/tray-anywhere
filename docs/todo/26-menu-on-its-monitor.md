# To do 26: The right-click menu opens on its own monitor (small)

## Problem / Goal
Owner, 2026-12-06: "when tray anywhere is on the right side of a monitor, and I right click it, the settings show up on another monitor instead of on the same monitor the app is on." The "settings" here is the right-click menu (Settings..., Reset icon order, Exit). Example: the floating button at the right edge of the left monitor (DISPLAY1); its menu opens on the main monitor to its right, pushed to that monitor's left edge, not at the mouse (owner's screenshot). Goal: the menu opens on the monitor that was clicked, to the left of the mouse when there is no room to the right, as Windows' own menus do.

Seen and ruled out (docs/research/winforms-dpi.md "2026-12-06: the right-click menu opens on the next monitor"):
- WinForms' `ContextMenuStrip` opens to the right of the click, then keeps the menu inside the monitor that holds most of it (measured: shown at x = -25 on DISPLAY1, it went to x = 0..229 on DISPLAY2).
- Not the app's code: "Settings..." already opens the settings window on the button's monitor; MenuMover doesn't touch WinForms' menus.

## Read first
- docs/research/winforms-dpi.md, the section above.
- src/TrayAnywhere/AppMenu.cs (the one menu); FloatingButton.cs and GridForm.cs set it as their `ContextMenuStrip` (GridForm's constructor, "A right click on the grid's background").
- src/GuiTest/Program.cs: how the test opens the menu by a posted message (`RightClick`, `AfterRestart`, `ResetIconOrder`, the settings window steps); it must keep working.

## Approach
- In AppMenu, one place for both the buttons and the grid: show the menu at the click with `ToolStripDropDownDirection.BelowLeft` (or the Above... directions near the bottom) when it doesn't fit to the right inside the click's monitor's free area, else as now. Not tried yet: check first that WinForms then keeps it on the click's monitor.
- Keep the keyboard's menu key and Shift+F10 working, e.g. by keeping `ContextMenuStrip` and changing only where it opens, if WinForms allows that; else handle the right click and the menu key both.

## Ask the user
- Where at the right edge: to the left of the mouse, like Windows' menus? Suggested: yes.
- The grid's background menu too? Suggested: yes, it is the same menu.

## Test
- Claude: the GUI test still passes; a new check where a button at its monitor's right edge, with a monitor to its right, opens its menu inside its own monitor (skipped when no monitor has one to its right).
- User: drag the left monitor's button to its right edge and right-click it: the menu opens left of the mouse on that monitor; the same on the grid's background near the right edge; the menu key still opens it.
