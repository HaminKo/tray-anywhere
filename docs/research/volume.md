# Windows' volume (Core Audio) and the grid's volume row

The grid's volume row (To do 28) reads and sets the volume of Windows' default output device; its arrow (To do 30) picks that device. Code: src/TrayAnywhere/Volume.cs (documented Core Audio), OutputSwitch.cs (the undocumented switch) and VolumeRow.cs (the row); the GUI test has its own copy in src/GuiTest/SoundLevel.cs.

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

## 2026-12-07: picking the output device (To do 30, planning)
- Listing is documented Core Audio: `IMMDeviceEnumerator::EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE)` → `IMMDeviceCollection` (`GetCount`, `Item`) → per device `IMMDevice::GetId` and `OpenPropertyStore(STGM_READ)` → `IPropertyStore::GetValue(PKEY_Device_FriendlyName = {a45c254e-df1c-4efd-8020-67d146a850e0}, 14)`, a `VT_LPWSTR` (31) PROPVARIANT, freed with `PropVariantClear`.
- Setting the default device has no documented call. The known way is the undocumented `IPolicyConfig` of Windows' own class `CPolicyConfigClient`. Two open-source tools agree (read 2026-12-07 for the GUIDs and the method order only): class `870AF99C-171D-4F9E-AF0D-E63DF40C2BC9`, interface `F8679F50-850A-41CF-9C72-430F290290C8` ("Win7-Win8, W10_RS1-Present" in EarTrumpet's comment); `SetDefaultEndpoint(LPCWSTR id, ERole role)` is its 11th method (after 8 format/period/share-mode methods, `GetPropertyValue`, `SetPropertyValue`), then `SetEndpointVisibility`. Windows 10's first two builds had other interface GUIDs (`CA286FC3-...`, `6BE54BE8-...`), not needed here.
- Which roles: SoundSwitch's "all roles" switch calls it for eConsole, eMultimedia and eCommunications, each skipped when the device already is that role's default; EarTrumpet's flyout sets eMultimedia only. What Windows' own Quick Settings sets: not checked.
- Measured on this PC (2026-12-07, a read-only probe in PowerShell 5.1, no method of `IPolicyConfig` called): `CPolicyConfigClient` is made and answers to `F8679F50-...` on build 26300. 7 active outputs: Speakers (Realtek(R) Audio), Speakers (5- AT2005USB), three monitors' and the TV's NVIDIA HDMI outputs (Mi TV, M28U, LG ULTRAWIDE), and Steam's two virtual devices (Steam Streaming Speakers, Steam Streaming Microphone, the latter listed as "Speakers"). `EnumAudioEndpoints` gives them in id order, not by name. 39 outputs in any state (disabled, not present, unplugged), 1 unplugged. The default for all three roles: Speakers (5- AT2005USB). Listing the 7 with their names: 10.3 ms, the first Core Audio call in that process.

## 2026-12-07: as built (To do 30, measured)
- `Volume.Outputs()` in a probe that loaded the built app by reflection: 7 devices, sorted by name, the AT2005USB speakers marked default; 28.8 ms for the first call in that process (the first Core Audio call there). `Volume.DefaultName()` right after: 2.2 ms. So the menu's list costs a few tens of ms at a click, the arrow's tooltip a few ms at a hover.
- The GUI test opens the menu (7 rows, the default ticked), clicks the ticked device and reads the three roles' defaults back unchanged: `OutputSwitch.MakeDefault` skips every role the device already has, so it calls nothing then. A real `SetDefaultEndpoint` call has not run on this PC yet: the owner's test is the first.

## Sources
- IPolicyConfig as EarTrumpet declares it: https://github.com/File-New-Project/EarTrumpet/blob/master/EarTrumpet/Interop/MMDeviceAPI/IPolicyConfig.cs (and PolicyConfigClient.cs, DataModel/WindowsAudio/Internal/AudioDeviceManager.cs next to it)
- IPolicyConfig as SoundSwitch declares it: https://github.com/Belphemur/SoundSwitch/blob/dev/SoundSwitch.Audio.Manager/Interop/Interface/Policy/IPolicyConfig.cs (GUIDs in Interop/Interface/ComGuid.cs; roles in AudioSwitcher.cs)
- IMMDeviceEnumerator::EnumAudioEndpoints: https://learn.microsoft.com/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-immdeviceenumerator-enumaudioendpoints
- PKEY_Device_FriendlyName: https://learn.microsoft.com/windows/win32/coreaudio/pkey-device-friendlyname
- IMMDeviceEnumerator::GetDefaultAudioEndpoint: https://learn.microsoft.com/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-immdeviceenumerator-getdefaultaudioendpoint
- IAudioEndpointVolume: https://learn.microsoft.com/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolume
- IAudioEndpointVolume::SetMasterVolumeLevelScalar: https://learn.microsoft.com/windows/win32/api/endpointvolume/nf-endpointvolume-iaudioendpointvolume-setmastervolumelevelscalar
