# Windows' volume (Core Audio) and the grid's volume row

The grid's volume row (To do 28) reads and sets the volume of Windows' default output device. Code: src/TrayAnywhere/Volume.cs (Core Audio) and VolumeRow.cs (the row); the GUI test has its own copy in src/GuiTest/SoundLevel.cs.

## The API
- `MMDeviceEnumerator` (COM class) → `IMMDeviceEnumerator::GetDefaultAudioEndpoint(eRender, eConsole)` → `IMMDevice::Activate(IID_IAudioEndpointVolume)` → `IAudioEndpointVolume`: `GetMasterVolumeLevelScalar` / `SetMasterVolumeLevelScalar` (0.0 to 1.0) and `GetMute` / `SetMute`.
- The scalar is "a normalized, audio-tapered value" (Microsoft Learn). Windows' own slider most likely shows the same scale (0.18 as 18); not checked yet: the owner's test compares the two.
- eConsole: the default device, as in Microsoft's examples. Windows' Sound settings set the default device for every role at once, so eMultimedia would give the same device.
- No device enabled and plugged in: `GetDefaultAudioEndpoint` fails with E_NOTFOUND (0x80070490), a `COMException` in .NET; a device unplugged during a call fails with AUDCLNT_E_DEVICE_INVALIDATED (both from Microsoft Learn, not seen here). The app shows "No sound device" for any `COMException`, until the next read.
- The COM interfaces are declared by hand (`[ComImport]`), methods in the header's order, unused ones as placeholders, as for UI Automation in src/Tray/TrayClicks.cs. `IAudioEndpointVolume::GetMute` is its 13th method.
- The event-context argument of the set methods is left empty (`IntPtr.Zero`, allowed): it only tells callbacks who made a change.

## Measured (2026-12-06, this PC, a probe in Release with the app's Volume.cs)
- First read in a process: 13 ms (21 ms in a second run). Then 2.0 ms per read, averaged over 200 reads, each creating and releasing the enumerator, the device and the volume object. Setting the level: 2.7 ms.
- So the row's read every 0.5 s costs about 0.4 % of one thread while the grid is open (estimated from the 2 ms).
- The GUI test's run put the level back exactly: 0.17999999 before and after (probe).
- A set is done when the call returns: 50 times a level set and read back at once, 0 reads gave another level. So the row's 0.5 s read (on the same thread) can't pull the slider back to an older level during key repeats or the wheel (a code review's worry, ruled out).

## The slider (WinForms `TrackBar`)
- UI Automation (measured with the GUI test): .NET 10's `TrackBar` shows as ControlType Slider with only the Value pattern, its value as text ("18"); no RangeValue pattern. The test reads that text.
- A `WM_KEYDOWN` with an arrow key, posted to the slider's window, moves it by 1 and raises `ValueChanged` (GUI test): WinForms asks the slider (`WM_GETDLGCODE`), which wants the arrow keys, so the grid doesn't take them for moving between tiles.
- `ValueChanged` comes for every change, also one made by the code; `Scroll` only for the user's. The row uses `ValueChanged` with a flag while it shows a read, so a read isn't written back rounded (40.37 % shown as 40 would set 40 %).
- `TabStop = false`: otherwise WinForms gives the slider the focus in a grid without icons, and after a refresh that disposes the focused tile (it moves the focus to the next tab stop), so the arrow keys meant for the icons would change the volume (code review; not seen). A click still gives it the focus.
- `slider.Capture` is true while the user holds the thumb (the native slider holds the mouse then); the row doesn't re-read then.
- Look (screenshots 2026-12-06, DISPLAY4 at 100 %, DISPLAY1 at 150 %): with `TickStyle.None` the thumb still points down; it is Windows' fixed blue, not the accent color, on a light grey line; `BackColor` takes the grid's dark grey. The right size at both scales with `AutoSize` off and the row's height (32 px at 100 %). Readable on the dark grid, but older-looking than Windows 11's own slider. The owner found it fine (2026-12-06), so no hand-drawn slider (about 120 lines with keys, wheel and UI Automation, estimated).

## Sources
- IMMDeviceEnumerator::GetDefaultAudioEndpoint: https://learn.microsoft.com/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-immdeviceenumerator-getdefaultaudioendpoint
- IAudioEndpointVolume: https://learn.microsoft.com/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolume
- IAudioEndpointVolume::SetMasterVolumeLevelScalar: https://learn.microsoft.com/windows/win32/api/endpointvolume/nf-endpointvolume-iaudioendpointvolume-setmastervolumelevelscalar
