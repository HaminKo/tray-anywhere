# To do 33: Right pictures for NVIDIA's and Little Big Mouse's overflow icons (small)
Model: Opus 5.5 (the matching's order rules are easy to break; a wrong picture is worse than none)

User, 2026-12-20: "the icons don't seem identical - like nvidia doesnt have its icon, the little big mouse icon is missing". The owner agreed to both fixes below the same day.

## Problem / Goal
Compared with Windows' open overflow flyout, two of the grid's overflow tiles are wrong (measured 2026-12-20, docs/research/uia-tray.md "Why some overflow pictures differ from the flyout"):
- **NVIDIA** ("NVIDIA GeForce RTX 4090 Laptop GPU ..."): shows Windows' generic program picture. `NVDisplay.Container.exe` runs as SYSTEM (in session 0 and in the owner's session), so `IconOwners.RunningPrograms` can't read its path; none of its entries is a candidate, and the icon gets no program. TrayDump shows `?` for it.
- **Little Big Mouse** (`LittleBigMouse.Ui.Avalonia.exe`): matched right (by order), but Windows' stored `IconSnapshot` is a fully transparent 32x32 PNG (112 bytes), so the tile looks empty.

Goal: NVIDIA's tile shows one of its stored pictures, and Little Big Mouse's tile shows a visible picture, with every other icon's program and picture unchanged.

Ruled out, not in this to-do: badges and live state (Discord's red dot, OBS's red recording dot, Windows Security's green check). Overflow snapshots are the icon's first picture, and there is no live picture without opening the flyout (To do 12; docs/decisions.md).

## Read first
- docs/research/uia-tray.md: "2026-12-20: tray buttons inside TaskbarFrame" (its last part lists NVIDIA's 4 entries), "NotifyIconSettings, in more detail", "2026-12-05: wrong pictures from a program with two icons".
- src/Tray/IconOwners.cs: `RunningPrograms` (skips a process whose handle or path can't be had; its comment "protected processes; they have no tray icons" is wrong for NVIDIA), `Find` (candidates = entries whose path runs), `PairInOrder` and `ShownIcons` (picks among extra candidates), `WithOwner` (where the snapshot becomes the picture).
- src/Tray/ShownIcons.cs: asks Explorer about an entry by GUID, or by the program's windows and stored UID.
- src/TrayAnywhere/GridForm.cs `PictureAt` / `GenericPicture` (around line 728): how a picture is drawn. That file has another session's uncommitted divider work (To do 32): check git status before touching it.

## Approach
1. NVIDIA: in `RunningPrograms`, a process whose path can't be read still counts under its file name (`Process.ProcessName` reads without rights). In `Find`, an entry counts as running if its path runs, or if its exe's file name (without .exe) matches such a nameless process. First check where it fails for NVIDIA (`OpenProcess` or `QueryFullProcessImageName`), so the fallback covers that case. The existing order rules and `ShownIcons` then choose among NVIDIA's entries (two driver-store folders, a UID entry and GUID entries). If they don't leave exactly one, the icon stays generic, as now.
2. Little Big Mouse: in src/Tray (so TrayDump shows it too), a snapshot with no visible pixel (every alpha 0) counts as no snapshot. The picture then comes from the program's exe icon (`System.Drawing.Icon.ExtractAssociatedIcon`, saved as PNG); if that fails too, no picture (the grid's generic one).
3. TrayDump: show where a picture came from if that is cheap (e.g. "exe icon").

## Ask the user
- For any icon whose stored snapshot is missing or empty, use the exe's icon, not only for Little Big Mouse? Suggested: yes, any such icon; an exe icon is closer than the generic picture.
- If NVIDIA's entries can't be narrowed to one, show the NVIDIA logo entry ("NVIDIA Settings", UID 1051) anyway? Suggested: no, keep the rule "a generic picture beats a wrong one".

## Test
- Claude: `dotnet build`, `dotnet format --verify-no-changes`, `dotnet run --project src/TrayDump`: NVIDIA's icon has a program (`NVDisplay.Container.exe`), Little Big Mouse a picture; the other icons' programs unchanged (the 2026-12-20 dump: 25 app icons, 18 by name, 6 by order, 1 not found, NVIDIA). `dotnet run --project src/TrayDump -- pictures` to see the pictures. The GUI test once.
- User: open the grid and compare the overflow with Windows' flyout: NVIDIA shows a grey chip (the GPU-activity icon's stored picture; the green logo belongs to an entry Explorer doesn't show, measured), Little Big Mouse its mouse picture; left and right clicks on both still reach the real icons.

## Progress
- Built and tested by the owner 2026-12-20 (one step). Finished. Answers: the exe's icon for any icon whose stored picture is missing or empty; no green-logo fallback for NVIDIA. Also decided: a process known only by name counts only while the entry's exe exists (keeps a stale driver folder's entry out). Measurements: docs/research/uia-tray.md "In the code (To do 33)".
