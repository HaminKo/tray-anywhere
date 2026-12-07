using System;
using System.Runtime.InteropServices;

namespace GuiTest;

// The volume of Windows' default output device, the one Windows' own volume slider
// changes, through Windows' Core Audio API. Written again here, not shared with the app's
// Volume.cs, like the test's other Windows calls (see Program).
internal static class SoundLevel
{
    // Output devices, the default one (eRender, eConsole); the volume object wherever it lives.
    private const int Render = 0;
    private const int Console = 0;
    private const int ClsctxAll = 0x17;

    // The level from 0 to 1 and whether it is muted; null when there is no output device.
    public static (float Level, bool Muted)? Read()
    {
        try
        {
            var volume = DefaultVolume();
            return (volume.GetMasterVolumeLevelScalar(), volume.GetMute());
        }
        catch (COMException)
        {
            return null;
        }
    }

    // level: from 0 to 1, exactly as Read gave it, so the user's level comes back as it was.
    // Without an output device there is nothing to set.
    public static void SetLevel(float level)
    {
        try
        {
            DefaultVolume().SetMasterVolumeLevelScalar(level, IntPtr.Zero);
        }
        catch (COMException)
        {
        }
    }

    // The level as Windows' slider shows it, from 0 to 100.
    public static int Percent(float level) => (int)Math.Round(level * 100);

    // The test calls this a few times only, so .NET's garbage collector may release the
    // COM objects whenever it likes.
    private static IAudioEndpointVolume DefaultVolume()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        var device = enumerator.GetDefaultAudioEndpoint(Render, Console);
        var id = typeof(IAudioEndpointVolume).GUID;
        return (IAudioEndpointVolume)device.Activate(ref id, ClsctxAll, IntPtr.Zero);
    }

    // Core Audio's COM interfaces, with their methods in mmdeviceapi.h's and
    // endpointvolume.h's order up to the last one used; the unused ones are placeholders.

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
        // A placeholder: the test never changes mute (the owner's choice, To do 28).
        void SetMute();
        [return: MarshalAs(UnmanagedType.Bool)]
        bool GetMute();
    }
}
