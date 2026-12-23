Moved to issue #34 on 2026-12-23; this copy is no longer updated.

# To do 34: An old NVIDIA driver entry still counts as running (small)
Model: Opus 5.5 (first find out whether the case exists on this PC; then a small change)

Found by the code review in To do 31 (2026-12-22), not seen by the user: "an old copy of a SYSTEM program's tray entry can still count as running".

## Problem / Goal
`IconOwners.ProcessesOf` counts a tray entry as running by its file name when the process runs as SYSTEM (its path can't be read), but only while the entry's exe still exists (To do 33). After an NVIDIA driver update, Windows can keep the previous driver package under `C:\Windows\System32\DriverStore\FileRepository`, so an entry for the old folder can still pass the exe check. Then two `NVDisplay.Container.exe` entries count as running for the one process, the order matching sees one candidate too many, and icons matched by order after it can get the wrong program and stored picture. Goal: only one entry per name-only process takes part.

## Read first
- src/Tray/IconOwners.cs: `ProcessesOf`, `RunningPrograms`, and where the candidates go into the order matching (`MatchInOrder`).
- docs/research/uia-tray.md "In the code (To do 33)": the measurements behind the name-only rule.
- docs/decisions.md 2026-12-20 "A program that runs as SYSTEM counts by its name".

## Approach
- First check whether it happens here: `dotnet run --project src/TrayDump` and Windows' tray list (the IconSettings entries for NVDisplay.Container.exe): how many entries are there, and how many of their exe paths exist? If only one exists, write that down in docs/research/uia-tray.md and stop (stopping rule: no case seen).
- If several exist: when several entries match one name-only process, let only one take part: the last of them in Windows' list (its newest entry), or the folder written last.

## Ask the user
- Build it only if the tray dump shows two existing entries? Suggested: yes, otherwise record the finding and close it.
- Which entry wins: the last in Windows' list, or the newest folder? Suggested: the last in Windows' list (no file dates to read).

## Test
- Claude: `dotnet build`, `dotnet format --verify-no-changes`, the tray dump (NVIDIA's icon still has its program and picture; no icon matched by order changes program).
- The user: open the grid and check that NVIDIA's icon and the icons after it in Overflow show the right pictures.
