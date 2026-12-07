using System;
using System.Runtime.InteropServices;

namespace TrayAnywhere;

// The volume of Windows' default output device, the one Windows' own volume slider
// changes, through Windows' Core Audio API. All the sound code is here, so a change in
// Windows is fixed in one place. Each call asks Windows for the default device again: a
// switch to headphones needs nothing more. Setting the volume this way shows no Windows
// popup (only the keyboard's volume keys do).
internal static class Volume
{
    // GetDefaultAudioEndpoint's choices: output (not recording) devices, and the default
    // device (eConsole), as in Microsoft's examples. Windows' sound settings set the
    // default device for every role at once.
    private const int Render = 0;
    private const int Console = 0;
    // Activate: the volume object may live in this process or in Windows' audio service.
    private const int ClsctxAll = 0x17;

    // The level from 0 (silent) to 1 (full) and whether it is muted; null when there is no
    // output device (none enabled and plugged in: Windows' "not found" error).
    public static (float Level, bool Muted)? Read()
    {
        try
        {
            return Use(volume => (volume.GetMasterVolumeLevelScalar(), volume.GetMute()));
        }
        catch (Exception)
        {
            // No device, or it went away during the call (unplugged), or Windows' audio
            // service is restarting: shown as none until the next read, which finds the new
            // default. Every exception type, as in TrayReader: .NET turns some of Windows'
            // errors into other types than COMException (access denied, for one), and an
            // unhandled one in the grid's 0.5 s read would end the app (code review).
            return null;
        }
    }

    // level: from 0 to 1. Mute stays as it is.
    public static void SetLevel(float level) => TrySet(volume => volume.SetMasterVolumeLevelScalar(level, IntPtr.Zero));

    public static void SetMuted(bool muted) => TrySet(volume => volume.SetMute(muted, IntPtr.Zero));

    // A change that fails (no device, as in Read) does nothing: the next read shows
    // "No sound device".
    private static void TrySet(Action<IAudioEndpointVolume> set)
    {
        try
        {
            Use(volume =>
            {
                set(volume);
                return true;
            });
        }
        catch (Exception)
        {
        }
    }

    // Runs `use` on the default output device's volume object. The COM objects are
    // released at once rather than whenever .NET's garbage collector gets to them: the
    // grid reads twice a second, and each one holds on to the device.
    private static T Use<T>(Func<IAudioEndpointVolume, T> use)
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice? device = null;
        object? volume = null;
        try
        {
            device = enumerator.GetDefaultAudioEndpoint(Render, Console);
            var id = typeof(IAudioEndpointVolume).GUID;
            volume = device.Activate(ref id, ClsctxAll, IntPtr.Zero);
            return use((IAudioEndpointVolume)volume);
        }
        finally
        {
            if (volume != null)
            {
                Marshal.ReleaseComObject(volume);
            }
            if (device != null)
            {
                Marshal.ReleaseComObject(device);
            }
            Marshal.ReleaseComObject(enumerator);
        }
    }

    // Core Audio's COM interfaces, declared by hand: .NET has no wrapper for them. A COM
    // interface is a table of methods in a fixed order, so each declaration lists the
    // methods in mmdeviceapi.h's and endpointvolume.h's order up to the last one used
    // here. The unused ones are placeholders, never called, that keep the used ones at
    // their place in the table. A failing call throws an exception made from Windows' HRESULT.

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator
    {
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints();
        IMMDevice GetDefaultAudioEndpoint(int dataFlow, int role);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object Activate(ref Guid id, int context, IntPtr activationParams);
    }

    // The event-context arguments are left empty (IntPtr.Zero): they only tell callbacks,
    // which the app doesn't use, who made a change.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify();
        void UnregisterControlChangeNotify();
        void GetChannelCount();
        void SetMasterVolumeLevel();
        void SetMasterVolumeLevelScalar(float level, IntPtr eventContext);
        void GetMasterVolumeLevel();
        float GetMasterVolumeLevelScalar();
        void SetChannelVolumeLevel();
        void SetChannelVolumeLevelScalar();
        void GetChannelVolumeLevel();
        void GetChannelVolumeLevelScalar();
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr eventContext);
        [return: MarshalAs(UnmanagedType.Bool)]
        bool GetMute();
    }
}
