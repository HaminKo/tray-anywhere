# The app's right-click menu: its look

For To do 29: the right-click menu of the floating buttons and the grid (AppMenu) in the look of OmniTab's tray menu, Windows 11's dark menus. Where the menu opens is in winforms-dpi.md ("the right-click menu opens on the next monitor"). Updated in place; wrong findings are marked wrong, not deleted.

## 2026-12-06: OmniTab's menu, the model (measured on its screenshot)
- From OmniTab's `menu.png` (its GUI test's screenshots, its primary monitor at 150 %): background #2C2C2C; the highlight #383838 (white at alpha 0x0F over it); the lines between groups #3D3D3D (white at alpha 0x15), 2 px tall at 150 %; rows 49 px apart.
- From OmniTab's src/OmniTab/TrayMenu.xaml (WPF units: 1 unit is 1 px at 100 %): a box rounded 8 units with a 1-unit border (black at alpha 0x33) and 3 units of room above the first row and below the last; each row's highlight 4 units in from the box's sides and 1 unit from the next row, rounded 4 units; Segoe UI at 14 units; the shadow is a `DropShadowEffect` that WPF paints into the menu's own see-through window.

## 2026-12-06: a restyled ContextMenuStrip (probe, measured)
A probe outside the repo: .NET 10, PerMonitorV2; the main monitor and DISPLAY1 at 150 %, DISPLAY4 at 100 %; the menu over a half white, half dark backdrop; screenshots with `CopyFromScreen`, pixels read from them.
- Rounded corners: `DwmSetWindowAttribute(DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2)` in the menu's `OnHandleCreated` works on a `ContextMenuStrip`'s window (S_OK; rounded on both monitors). Windows then also draws a border: 2 px at 150 %, a see-through grey (RGB 200 over white, 66 over #202020).
- Shadow: none. This PC has Windows' visual effects on "Adjust for best performance" (`VisualFXSetting` 2, `SPI_GETDROPSHADOW` 0), so WinForms leaves out `CS_DROPSHADOW` (`DropShadowEnabled` false) and Windows draws no shadow under menus or windows. `DwmExtendFrameIntoClientArea` with 1 px margins on the menu (with `DWMWA_NCRENDERING_POLICY` enabled) gave none either. Not tried: how the `CS_DROPSHADOW` shadow looks around the rounded menu on a PC with "Show shadows under windows" on.
- WinForms' menu layout doesn't grow its spacing with the monitor's scaling: the text's padding (8, 1, 9, 1), the arrow column and its padding are the same pixels at 96 and 144 dpi (`ToolStripDropDownMenu`'s private fields, read by reflection). An item's own `Padding` changes its height, but not where the text starts or the menu's width (with 8 and 12 px at its sides the item became wider than the menu, 252 against 233 px). A `Padding` set on the menu was replaced by WinForms' own.
- So the probe set the sizes itself, in units at the menu's `DeviceDpi`:
  - the menu's width: `GetPreferredSize` overridden (WinForms sizes a drop-down with it: `AdjustSize` calls `GetSuggestedSize`, seen in a stack trace), the longest text (`TextRenderer.MeasureText`, `NoPadding`) with 16 units on each side;
  - row and line heights: `GetPreferredSize` of a `ToolStripMenuItem` and a `ToolStripSeparator` subclass, 33 and 9 units;
  - the room above the first row and below the last: `DefaultPadding` overridden, 4 units (OmniTab's 3 and its border's 1); WinForms applies it again after a DPI change;
  - the text drawn by the renderer, 16 units from the left.
- Result: 219 x 176 px at 150 %, 146 x 116 at 100 %; rows 50 and 33 px apart (OmniTab: 49 at 150 %). The same menu shown on DISPLAY4, DISPLAY1, DISPLAY4: the same sizes each time. `RescaleConstantsForDpi` runs (144 to 96) when it first shows on the 100 % monitor; WinForms turns its font from 10.5 into 7 pt there and the text shows at the right size (Segoe UI at 14 px at 100 %).
- In the probe a menu shown a second time was missing from the screenshot, though it reported itself visible; WinForms' plain menu did the same. So it's the probe (a new topmost backdrop each time), not the restyle (inferred; the app's GUI test opens the same menu more than once).

## 2026-12-06: as built (To do 29, measured)
- src/TrayAnywhere/DarkMenu.cs does what the probe did. The GUI test reads #2C2C2C above the first row on DISPLAY1 (150 %) and DISPLAY4 (100 %), and the menu still opens with its bottom-right corner at the click there (To do 26's check).
- `Graphics.FillRoundedRectangle(brush, rect, size)` (new in .NET 9): the size is the corners' width and height, twice their radius. Filled on a 40 px square with (8, 8), the corner was rounded by 4 px (the first white pixel of the top row at x = 4, of the diagonal at 2). Found by the code review.
- One `Font` for every menu is safe: after the menu showed on DISPLAY4, DISPLAY1 and DISPLAY4, WinForms had given it a new `Font` object each time, and the one it was given still worked (`ToHfont`).

## 2026-12-07: ticks, for the output devices' menu (To do 30, measured)
- `DarkMenu.AddChoice` adds a row that can be ticked; a menu with one moves every text from 16 to 40 units from the left, and draws the tick itself in `OnRenderItemText`: Segoe Fluent Icons' check mark (U+E73E), 12 units high, centred in a 16-unit box 12 units from the left, white. WinForms draws no tick of its own here: none shows in the screenshots besides the app's (the menu has no check margin, `ShowCheckMargin` off, and the renderer no `OnRenderItemCheck`). The right-click menu has no choices, so it keeps To do 29's look.
- Screenshots (GUI test, 2026-12-07): the 7 devices' menu on DISPLAY1 (150 %) and DISPLAY4 (100 %): the tick left of the default device, the texts lined up, the highlight and colors as the right-click menu's.
- A ticked row has UI Automation's Toggle (On); an unticked one without `CheckOnClick` has no Toggle (docs/research/gui-testing.md, 2026-12-07).

## Sources
- Apply rounded corners in desktop apps for Windows 11: https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-rounded-corners
- OmniTab's docs/research/tray-menu.md and src/OmniTab/TrayMenu.xaml (the owner's other app; its folder in docs/local.md).
- Own measurements on this PC (a probe in a temp folder, removed after).
