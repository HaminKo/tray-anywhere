# To do 30: Change the sound output device from the grid (medium)

## Problem / Goal
Owner, 2026-12-06: "let me change which audio I'm using from the try app" (the tray app: tray-anywhere). The grid's volume row (To do 28) sets the volume of Windows' default output device, but the device itself (laptop speakers, headphones, a monitor's speakers) can only be switched in Windows' Quick Settings or Sound settings, which open on the main monitor (Quick Settings most likely; not checked).

Goal: pick the output device in the grid. Example: the mouse is on DISPLAY4 and music plays from the laptop's speakers; Alt+` opens the grid there; a click on the arrow at the right end of the volume row lists "Speakers (Realtek(R) Audio)" (ticked) and the headphones; a click on the headphones moves the sound there, and the slider now shows and sets their level. Nothing opens on the laptop screen.

This changes To do 28's decision (docs/decisions.md 2026-12-06 "A volume row at the bottom of the grid"), which rejected "picking the output device: much more code; Windows' Quick Settings has both". The owner asks for it now.

## Read first
- src/TrayAnywhere/Volume.cs: `Use` (asks for the default device at every call) and the hand-declared Core Audio interfaces (unused methods as placeholders). VolumeRow.cs: the row's controls (speaker, slider, level) and `OnResize` (their places); GridForm.cs gives the row its bounds.
- docs/research/volume.md: the API so far, measured costs, the slider in UI Automation.
- src/TrayAnywhere/AppMenu.cs: `OpenAtClick` places a menu on the click's monitor by its real size (To do 26: WinForms alone opens it on the next monitor where the scale differs; docs/research/winforms-dpi.md "2026-12-06: the right-click menu opens on the next monitor").
- docs/todo/29-menu-look.md: To do 29 restyles the app's menu and assumes it has no ticks; this menu brings ticks.
- src/GuiTest/Program.cs `VolumeInGrid` and src/GuiTest/SoundLevel.cs (the test's own Core Audio copy).
- Outside: Microsoft Learn's `IMMDeviceEnumerator::EnumAudioEndpoints`, `IMMDevice::GetId` and `OpenPropertyStore` with `PKEY_Device_FriendlyName`. For switching, the source of an open-source tool that does it (EarTrumpet, SoundSwitch), read only for the interface's GUIDs and method order, not used as code.

## Approach
Suggested:
- Listing the devices is documented Core Audio: `EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE)` gives the enabled, plugged-in outputs, as Quick Settings lists them; each one's id (`GetId`) and name (`PKEY_Device_FriendlyName`); the default device's id marks the tick.
- Switching is not documented: Windows has no public call that sets the default device. The known way is the undocumented COM interface `IPolicyConfig` (class `CPolicyConfigClient`), part of Windows itself, so within the "only what ships with Windows" rule; EarTrumpet and SoundSwitch use it (from memory, not checked: check in the build, with its GUIDs and method order on build 26300). Its `SetDefaultEndpoint(id, role)` once per role (console, multimedia, communications), as Windows' Sound settings most likely do (not checked).
- The risk: a Windows update may change an undocumented interface without notice. So it stays in its own file (src/TrayAnywhere/OutputDevices.cs), like the tray code, and a failed switch shows a short note and leaves the device as it was; the volume row keeps working.
- In the grid: a small arrow at the right end of the volume row, like the one next to Windows 11's Quick Settings slider; a left click opens a menu of the devices, the current one ticked; a click on one switches. The slider needs no change: it asks for the default device at every read (0.5 s), so it follows the switch by itself. The arrow's tooltip: the current device's name.
- The menu: a `ContextMenuStrip` placed as AppMenu places its own. `OpenAtClick` takes a WM_CONTEXTMENU message today, so its placing part gets a form that takes a point (the arrow's corner). If To do 29 is built first, its renderer draws this menu's ticks too.
- Size: about 60 lines of device code (a few new interface declarations, mostly placeholders) and 30 in the row and the menu (estimated).

The other ways:
- Open Windows' own picker: Quick Settings' sound output page (Win+Ctrl+V) or Settings' Sound page (`ms-settings:sound`). No undocumented API, but Quick Settings most likely opens at the main monitor's taskbar (the reason the grid has its own slider), Win+Ctrl+V would be simulated keys (the project avoids them), and the Settings app opens where it was last.
- The devices as rows inside the grid, under the slider, instead of a menu: no menu to place, but the grid grows, and changes its height when a device comes or goes.

## Ask the user
- Is the undocumented `IPolicyConfig` acceptable (part of Windows, no package, but Microsoft may change it in an update)? Suggested: yes, in its own file; if it breaks, the arrow shows a note and the rest of the app works.
- An arrow at the right end of the volume row that opens a menu? Suggested: yes, as Windows 11's Quick Settings does.
- Which devices: only enabled, plugged-in outputs, no microphones? Suggested: yes, as Quick Settings lists them.
- Switch the communications device too (the one calls in Teams or Discord use)? Suggested: yes, all three roles, so the sound moves as with Windows' Sound settings (check in the build what Windows does).
- Windows' device names as they are ("Speakers (Realtek(R) Audio)")? Suggested: yes, no renaming in the app.
- Before or after To do 29 (the menu's new look)? Suggested: after, so the new look covers this menu and its ticks from the start.

## Test
- Claude: `dotnet build`, `dotnet format --verify-no-changes`, the GUI test. A new GUI test step: the row has the arrow; its menu shows on the grid's monitor and lists the default device ticked (its name compared with the test's own Core Audio read); a click on the ticked device (already the default) runs the switch without changing anything. The test never switches to another device: that would move the owner's sound (CLAUDE.md: the test's one change outside its folder is one volume step). Screenshots: the row with its arrow on each secondary monitor; docs/images/grid.png retaken (the row changes).
- User: with sound playing and two outputs (speakers and headphones, or a monitor's speakers), on a 150 % and a 100 % monitor: the arrow's menu lists both, the current one ticked, on that monitor; a click on the other moves the sound there, the slider shows its level, and Windows' Quick Settings shows the same device; unplugged headphones are gone from the list the next time it opens; with one output, the list holds just it.
