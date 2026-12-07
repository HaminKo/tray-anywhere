# To do 28: Change the volume from the grid (medium)

## Problem / Goal
Owner, 2026-12-06: "I want to be able to also adjust the volume from tray anywhere, thoughts?"

Windows' Volume button sits only in the main monitor's tray, and the grid leaves out Windows' own buttons (network, volume, clock) since To do 3 (docs/decisions.md 2026-11-14 "The grid app", "Content: app icons only"). So on a secondary monitor the volume is reachable only through the keyboard's volume keys, if it has them.

Goal: the grid has a volume row: a speaker button that mutes and unmutes, a slider, and the level in percent. It changes the volume of Windows' default output device, the same one Windows' own volume slider changes, and follows changes made elsewhere (the volume keys, Windows' slider) while the grid is open. Example: a video plays, the mouse is on DISPLAY4; Alt+` opens the grid there, the slider shows 40 %; dragging it to 20 % makes the sound quieter at once, and nothing opens on the laptop screen.

## Read first
- docs/decisions.md 2026-11-14 "The grid app" ("Content: app icons only"): this to-do adds a control, not Windows' icons; the entry gets a note.
- src/TrayAnywhere/GridForm.cs: the constructor, where the gear is made once (`gear`, `IconTile.UseFlatLook`), and `LayOut`, which throws away and remakes every tile at each refresh: the volume row must be made once like the gear and only placed in `LayOut`, or a refresh would drop a slider in mid-drag.
- src/TrayAnywhere/App.cs `refreshTimer` and `RefreshIfDue`: the 0.5 s tick, where the slider can re-read the level.
- src/GuiTest/Program.cs: the gear's step, a model for finding the row with UI Automation.
- Microsoft Learn: `IMMDeviceEnumerator::GetDefaultAudioEndpoint` and `IAudioEndpointVolume` (`GetMasterVolumeLevelScalar`, `SetMasterVolumeLevelScalar`, `GetMute`, `SetMute`), Windows' Core Audio API.

## Approach
- A new file src/TrayAnywhere/Volume.cs holds all the sound code: the Core Audio COM interfaces declared with `[ComImport]` (part of Windows and .NET, no package), and four small calls: get and set the level (0 to 100 %), get and set mute. It asks Windows for the default output device at every call, so plugging in headphones needs no extra code. About 80 to 100 lines, mostly the interface declarations (estimated). Like the tray code, it stays in its own file so a Windows change is fixed in one place.
- The grid: one row at the bottom, under Overflow, as wide as the tiles: the speaker button (a Segoe Fluent Icons symbol, crossed out while muted), a slider (WinForms `TrackBar`, 0 to 100), the percent. Made once in the constructor, placed in `LayOut`.
- Following outside changes: re-read the level and mute at each 0.5 s tick while the grid is open, but not while the slider is being dragged. A read is a quick COM call, not a tray read.
- No output device (all disabled or unplugged): the row shows "No sound device" and the slider is greyed.
- Look: a `TrackBar` takes `BackColor` but draws its thumb and channel in Windows' own style. Check it in the screenshots first; draw a slider by hand (about 60 lines, estimated) only if it looks wrong on the dark grid.
- Rejected:
  - Showing Windows' own Volume button in the grid and passing the click on: it opens Windows' Quick Settings, which most likely opens at the main monitor's taskbar (not checked), and moving that panel would need a new mover for one of Windows' own XAML windows, which is fragile.
  - Simulated volume keys (`SendInput` with the volume-up and volume-down keys): fewer lines, but no slider that shows the level, steps of 2 %, Windows' volume popup on a monitor it chooses itself, and the project avoids simulated input.
  - A Core Audio callback (`IAudioEndpointVolumeCallback`) instead of re-reading: it calls back on another thread and needs more COM code, while a read every 0.5 s already looks instant.
  - A volume mixer for each program and picking the output device: much more code; Windows' Quick Settings already has both.

## Ask the user
- Our own slider (above), or Windows' Volume button in the grid (its full panel with mixer and output device, but probably opening on the main monitor)? Suggested: our own slider.
- Where in the grid? Suggested: one row at the bottom, under Overflow. Alternative: on the first line, left of the gear (no extra height, but a short slider).
- Mouse wheel over a floating button changes the volume? Suggested: not in this to-do; easy to scroll by mistake. A new to-do if the slider is too slow.
- A switch in the settings window to hide the row? Suggested: no, always shown; add one only if it gets in the way.
- The GUI test so far changes nothing outside its own folder and registry key. May it change the real volume: one step of 1 % and back, put back even when the test fails, mute never touched? Suggested: yes; otherwise it can only check that the slider shows the current level.

## Test
- Claude: build, format, the tray dump, the GUI test with a new step: the volume row is there, its slider shows the level Windows reports, and moving it one step changes Windows' level (then put back, if the owner agrees above). The look changes: screenshots (the owner exits tray-anywhere first), and retake docs/images/grid.png as docs/decisions.md 2026-11-22 says.
- User: with sound playing, on each monitor: drag the slider, the sound follows; click the speaker, it mutes and unmutes; with the grid open, change the volume with the keyboard keys or Windows' own slider, the grid's slider follows within about a second; switch to headphones or another output device, the slider now changes that one; the row looks right on monitors with different scaling.

## Progress
- Step A (2026-12-06): built and tested by the owner; done. The owner took every suggestion above (docs/decisions.md 2026-12-06 "A volume row"). Volume.cs, VolumeRow.cs, the row in GridForm, the GUI test step (SoundLevel.cs), docs, docs/images/grid.png retaken on DISPLAY1. The slider is WinForms' `TrackBar` in Windows' own look (docs/research/volume.md "The slider").
- Step B (a hand-drawn slider) not needed: the owner found the `TrackBar`'s look fine. To do 28 done.
