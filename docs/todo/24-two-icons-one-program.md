# To do 24: Right pictures when a program shows two icons (small)

## Problem / Goal
"there are 2 malwarebyes showing up - the one on the left gets VLC media player when i click on it" (owner, 2026-12-05). Two copies of VLC run, each with a tray icon; the second copy's tile shows Malwarebytes' picture, and a click on it reaches VLC (the click is right, the picture is wrong). In the same read, the second Borderless Gaming copy's tile shows Samsung Magician's picture, and Samsung Magician's tile the GUI test's generic one (TrayDump: `Malwarebytes.exe (order)`, `SamsungMagician.exe (order)`, `dotnet.exe (order)`).

Cause (measured and read in the code, 2026-12-05; docs/research/uia-tray.md "2026-12-05: wrong pictures from a program with two icons"): both copies of a program share one entry in Windows' list. The first copy's icon takes it by name; the second's name points to it too, but `IconOwners.MatchInOrder` searches only after the last match, so that icon waits for the order pairing. In its gap a running program without an icon (Malwarebytes' second entry, an old dotnet.exe entry from the GUI test) has an entry; the counts match, so Explorer isn't asked and the icons are paired in order. This is To do 9's known limit "both together needed".

Ruled out: the click (it reaches the right program); To do 23's menu mover (it doesn't touch icon reading).

## Read first
- docs/research/uia-tray.md "2026-12-05: wrong pictures from a program with two icons" and "To do 9" (the order mix-up, Explorer's "is it shown").
- docs/decisions.md 2026-11-16 "Icons matched by order use only programs Explorer shows an icon for...".
- src/Tray/IconOwners.cs `MatchInOrder`, `PairInOrder`, `NamePointsTo`.
- docs/archive/09-wrong-order-match.md.

## Approach
- In `MatchInOrder`: an icon whose name points to no candidate after the last match, but to one already matched (a second copy of that program), takes that candidate too, by name, instead of waiting. It then counts as a match: the icons before it pair with the candidates before it as now.
- With that, both examples come out right (worked through by hand on the 2026-12-05 TrayDump, not run): VLC's second icon takes vlc.exe; Borderless Gaming's second takes its entry, which leaves Samsung Magician's icon with two candidates (SamsungMagician, dotnet), so Explorer is asked and drops dotnet.
- TrayDump shows it (`(name)`); docs/research/uia-tray.md "In the code (To do 24)".

## Ask the user
- Look back at every earlier match, or only at the one just before? Suggested: every earlier one: a new icon goes first in the overflow (To do 14), so two copies' icons needn't sit side by side.

## Test
- Claude: build, format, TrayDump with two copies of VLC running (the owner's state on 2026-12-05): both VLC icons `vlc.exe (name)`, Borderless Gaming twice `(name)`, Samsung Magician `SamsungMagician.exe`; the GUI test still passes.
- User: with two VLC windows open, the grid shows two VLC tiles with VLC's picture and no second Malwarebytes tile; each click reaches the right program.
