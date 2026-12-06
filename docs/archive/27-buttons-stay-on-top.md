# To do 27: The floating buttons stay on top (small)

## Problem / Goal
Owner, 2026-12-06: "So tray anywhere doesn't seem to be always on top - why is that? I do have windows powertoy installed, could that be causing an issue?"

Seen and measured that day (docs/research/winforms-dpi.md "2026-12-06: buttons sunk below normal windows with the flag still set"):
- Always on top was on for every monitor. Two of the three floating buttons still had `WS_EX_TOPMOST` but sat below normal windows (VS Code, Discord) that covered them. The third was in front only because it had just been clicked.
- `TopWindow.KeepOnTop` acts only when the flag is gone, so nothing lifts a button that sank with the flag kept.
- Not tray-anywhere alone: OBS's main window and one of Explorer's windows had sunk the same way. What sinks them is unknown. PowerToys Always On Top had pinned no window; it is not ruled out as the trigger.
- `SetWindowPos(HWND_TOPMOST)` with `SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE` lifted both sunk buttons back in front, the focus unchanged (measured once, from another process).

Goal: a button with Always on top on, and the open grid, are back in front of normal windows within about 0.5 s after sinking, without taking the focus. Example: VS Code maximized on DISPLAY4 covers that monitor's button; half a second later the button shows in front of it again.

## Read first
- docs/research/winforms-dpi.md: "2026-11-14: the grid not always on top" (why KeepOnTop exists, and why it lifts only when needed) and the 2026-12-06 section.
- src/TrayAnywhere/TopWindow.cs `KeepOnTop`.
- src/TrayAnywhere/App.cs: `fullScreenTimer`, `HideUnderFullScreen`, `ShowUnlessFullScreen` (the 0.5 s check per button).
- src/TrayAnywhere/FloatingButton.cs `OnShown` and its `onTop` field; GridForm.cs `OnShown` and `ShowState` (KeepOnTop at each refresh).
- src/TrayAnywhere/FullScreen.cs: the same front-to-back walk over the windows, and which windows it passes over (hidden, cloaked).
- src/GuiTest/Program.cs: the "always on top" checks of the buttons and the grid; `AppWindow.IsOnTop` (src/GuiTest/AppWindow.cs) reads only the flag.

## Approach
- `KeepOnTop` lifts the window also when it has sunk: a visible, uncloaked window without the flag is in front of it (walk from the window towards the front with `GetWindow(GW_HWNDPREV)`, or `EnumWindows` until it). Still only when needed, so it doesn't jump in front of other always-on-top windows, such as notification popups, at every check.
- Call it every 0.5 s from the full-screen timer for each button that is shown and on top (after `ShowUnlessFullScreen`, so a button hidden under a full-screen window stays hidden), and for the open grid.
- Cost: a walk over about 400 windows per window, like FullScreen's 0.1 to 0.2 ms (measured); fine every 0.5 s.

## Ask the user
- The grid too, though only the buttons were seen sinking? Suggested: yes, it's the same call.
- Find out first what sinks them (a logger running for a day, or PowerToys quit for a day)? Suggested: no, the fix works whatever the cause.

## Test
- Claude: build, format, the GUI test. A new step that sinks a button on purpose and waits for it to be back in front. How to sink one is not known yet: `SetWindowPos` with a normal window as `insertAfter` is documented to clear the flag instead, which tests only the old path. Try it in a probe first; if nothing sinks a window with its flag kept, the step checks only that a covered button comes back in front, and sinking stays a hand test.
- User: run the new build for a day or two as usual. The buttons stay in front of other windows; clicking in another window keeps the focus there; a notification popup in the button's corner still shows in front of it; a full-screen video still hides the button.
