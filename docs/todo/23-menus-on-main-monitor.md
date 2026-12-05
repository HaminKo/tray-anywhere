# To do 23: Open tray menus at the grid, not on the main screen (medium)

## Problem / Goal
"There are a few apps where right clicking on the tray opens the menu on the main screen instead of where the tray is - for example OBS, Battle net, Window Security, safely remove and eject hardware, malwarebytes etc - can you check why that is and if you can fix it" (owner, 2026-12-03). Example: with the grid on the left monitor, a right click on OBS's tile opens OBS's menu at the bottom left of the laptop screen, (116,1233)-(398,1601) (measured).

Cause (measured 2026-12-03; docs/research/uia-tray.md "2026-12-03: right-click menus on the main monitor"): with a forwarded click, Explorer sends the app the icon's place (NOTIFYICON_VERSION_4's wParam). For an overflow icon with the flyout closed, that point is below the laptop screen's bottom left (56,1857 for a test icon). Qt programs (OBS, Battle.net) and Windows' own (Windows Security, Safely Remove Hardware) open their menu at that point, and Windows or Qt push it up onto the screen. Steam and Discord read the mouse instead. Malwarebytes opens its own panel (a WPF window titled "ModernTrayView") at the bottom right of the main monitor's work area.

Ruled out: scaling (every window was per-monitor aware, and no menu followed the mouse); sending the click with the mouse's point (it needs the program's callback message number, which only Explorer holds).

Owner's choices (2026-12-03, Claude's suggestions): Malwarebytes' panel moves too; OneDrive's Activity Center doesn't, unless it bothers the owner later. This reverses To do 7's choice "not ones fully on another monitor (OneDrive, Malwarebytes)" for Malwarebytes, and widens docs/decisions.md 2026-11-16 (the Steam-only mover).

## Read first
- docs/research/uia-tray.md "2026-12-03: right-click menus on the main monitor" (window classes, places, the point Explorer sends), "To do 7 step A" and "In the code (To do 7 step B)".
- docs/decisions.md 2026-11-16 "Steam's misplaced tray menu is moved to the click..." (why a mover for any program's menu was rejected: the Session Inbox popups) and 2026-11-18 (the toast mover, a second exact filter).
- docs/archive/07-move-misplaced-menus.md: how the Steam mover was spiked, built and tested.
- src/TrayAnywhere/SteamMenu.cs (the whole mover); App.cs `ClickIcon`; GridForm.cs `MenuPoint`; src/Tray/TrayClicks.cs (its header comment says where menus appear); src/GuiTest/TestWindow.cs `SteamLikeMenu` and TestIcon.cs.
- The 2026-12-03 probes were in a session temp folder and aren't kept; the research section says what they did.

## Approach
- Step A, spike (one chat, a few minutes of the owner's time): a probe window (WinForms, in a temp folder) on a secondary monitor with one button per app (OBS, Windows Security, Safely Remove Hardware, Malwarebytes). The owner clicks a button, so the probe is in front and can let the app come to the front, as the grid does; the probe sends the right click through TrayClicks, waits for the window as SteamMenu does, and moves it next to the button with `SetWindowPos` (no activation). The owner checks per app: the hover highlight follows the mouse, a submenu (if there is one) opens next to its item, and a harmless item works. A kind that breaks after the move is left out; if none works, stop and only correct the README's limitation line ("can't change that").
- Step B, build: SteamMenu becomes a menu mover for several known kinds (renamed, e.g. MenuMover.cs). Hooks, timing and placement stay; the filter at show becomes a list:
  - Steam's menu: class `SDL_app`, title "Menu", program steamwebhelper (as now).
  - Windows' menus: class `#32768`, any program (Safely Remove Hardware's belongs to explorer.exe).
  - Qt menus: class starting "Qt" and containing "QWindowPopup" (the version digits change: `Qt6111QWindowPopupDropShadowSaveBits` for OBS, `Qt5151QWindowPopupSaveBits` for Battle.net).
  - Malwarebytes' panel: title "ModernTrayView", class starting `HwndWrapper[Malwarebytes;`, program Malwarebytes.
  - The owner's Session Inbox popups (WinForms windows) match none of these.
- New rule: only the first matching window after a click is moved, so a submenu (`#32768`) that opens within the second stays next to its item. Steam reuses one window, so nothing changes for it.
- Kept: a window within 50 px of the click is left alone (apps that open at the mouse); only a window that shows within 1 s of a grid click; every later move of it is corrected until it hides; a corner at the click, flipped where there is no room, inside the monitor's free area.
- Docs: README "Known limitations" (the menu line changes: OneDrive's window still opens above the real tray); docs/guide.md where it mentions menus; a decision entry that widens 2026-11-16; docs/research/uia-tray.md "In the code (To do 23)"; CLAUDE.md "Must keep working" and the Steam-mover line under Decisions; TrayClicks.cs's header comment; CHANGELOG.md under Unreleased.

## Ask the user
- If the spike shows that one kind breaks when moved: keep the kinds that work and name the others in the README's limitation? Suggested: yes.
- Malwarebytes' panel (606x885): place it like a menu, a corner at the click, flipped, kept on the monitor? Suggested: yes, the same rule as menus.
- The GUI test: the test's icon opens a Qt-like window (a registered class such as `Qt0QWindowPopupSaveBits`) at the main monitor's bottom left and checks it is moved, and that a second one right after isn't (the first-only rule); Windows' real menus (`#32768`) stay in the owner's checklist? Suggested: yes; a real Windows menu runs a modal loop on the test's thread, which is fragile to drive from the test.
- Different scaling (a menu from the 150 % laptop screen moved to a 100 % monitor) can't be tested now: all three monitors are at 150 % (docs/local.md, 2026-12-03). Accept that, and note it as open in the decision? Suggested: yes.

## Test
- Claude: build, format, TrayDump, and the GUI test (the existing Steam-like check still passes, plus the new checks).
- User: from the grid on the left monitor, the right monitor and the laptop screen, right-click OBS, Battle.net, Windows Security, Safely Remove Hardware and Malwarebytes: each opens at the click, the hover works, a harmless item works; a few quick clicks in a row; a submenu, where there is one, opens next to its item. Steam and Discord still open at the mouse; OneDrive's window still opens where it did; a Session Inbox popup isn't moved; a right click on the real icons in the laptop's tray still opens their menus there.

## Progress
Choices (owner, 2026-12-03 and 2026-12-04, Claude's suggestions; decision: docs/decisions.md 2026-12-04): Windows' menus (`#32768`) and Qt menus are moved for any program, Malwarebytes' panel only by its title and program, placed like a menu; only the first matching window after a click is moved; Steam's 1 s watch, 50 px rule, corner placement and correction of later moves stay. A program that runs as administrator (OBS) can't be moved: left as it is and named in the README's known limitations. GUI test: a Qt-like window that must be moved and a second one right after it that must not; Windows' real menus stay in the owner's checklist. Other scaling stays untested (all three monitors at 150 %).
- [x] Step A: spike (2026-12-04). A probe window moved each app's menu to the click: Battle.net, Windows Security, Safely Remove Hardware and Malwarebytes work (owner). OBS: access denied, it runs elevated. Malwarebytes moves its panel back to its corner 16 ms after showing it; the correction of later moves catches that, so keep it. Battle.net's menu once drew nothing, from the real tray too; a restart of Battle.net fixed it (its own glitch). Details: docs/research/uia-tray.md "To do 23 step A".
- [ ] Step B: the build. SteamMenu.cs becomes MenuMover.cs (the kinds above, first-only rule); App.cs and Program.cs renames; GUI test: a Qt-like window (TestWindow) and two checks; docs (README limitation, also for programs that run as administrator; docs/guide.md; decisions.md 2026-12-04 only if the build changes it; uia-tray.md "In the code (To do 23)", CLAUDE.md, TrayClicks.cs's header comment, CHANGELOG.md). About 150 to 200 lines (estimate).
