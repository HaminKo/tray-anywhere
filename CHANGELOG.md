# Changelog
All notable changes to tray-anywhere. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## Unreleased

### Added
- Dividers in the popup: right-click its background and choose "Add divider", then drag the line to split a section's icons into groups. Right-click a line to remove it.
- Search the popup: type part of an icon's name while it is open, and only the icons that match stay. Enter clicks the first one; Escape clears the search.

### Fixed
- On newer Windows 11 builds the popup showed only "Overflow" and the message "Taskbar not read": Windows moved the taskbar's tray icons. "Pinned" shows again, and its icons take left and right clicks.
- Some hidden icons showed the wrong picture or none: NVIDIA's icon now shows its own picture, and an app whose stored picture is empty (Little Big Mouse) shows its program's icon.

## 0.2.0 - 2026-12-07

### Added
- A volume row at the bottom of the popup: a slider for Windows' volume, a speaker button that mutes and unmutes, and the level. It follows changes made elsewhere, such as the keyboard's volume keys.
- Pick the sound device from the popup: the arrow at the right end of the volume row lists the devices Windows can play on, the current one ticked.

### Changed
- The right-click menu of the floating button and of the popup has Windows 11's dark look: rounded corners, a rounded highlight and larger rows.

### Fixed
- Right-click menus that opened on the main monitor now open at the popup: Windows' own (Windows Security, Safely Remove Hardware), those of apps built with Qt (Battle.net, OBS) and Malwarebytes' window. Not for an app that runs as administrator.
- When two copies of an app each show a tray icon (two VLC windows), the second one's tile no longer shows another app's picture, and the tiles after it keep theirs.
- The right-click menu of the floating button and of the popup opens at the click on its own monitor, also at that monitor's edge, where it opened on the monitor beside it.
- The floating buttons (with Always on top on) and the popup could end up behind other windows; they now come back in front within half a second, without taking the focus.

## 0.1.0 - 2026-11-23
The first release.

### Added
- A popup with the apps' tray icons from the main monitor's taskbar, in "Pinned" and "Overflow", on the monitor the mouse is on. Left and right clicks on an icon reach the real one, hidden icons included.
- It opens with a hotkey (Alt+` by default; other keys can be set) or a floating button on each monitor other than the main one.
- The popup keeps up with icons that come and go while it is open.
- Drag an icon to change the popup's order within its section; Reset icon order brings back Windows' order.
- A settings window: Start with Windows, the hotkey, Reset icon order, and for each monitor its button (on or off, color, size, always on top).
- The button and the popup move together; where they were dragged is kept.
- The floating button hides while a full-screen video or game is in front on its monitor.
- Windows' notifications show on the mouse's monitor while it is on another one.
- Steam's tray menu opens at the click on monitors with other scaling.
