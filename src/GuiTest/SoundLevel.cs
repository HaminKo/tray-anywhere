using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace GuiTest;

// The volume of Windows' default output device, the one Windows' own volume slider
// changes, and the list of output devices, through Windows' Core Audio API. Written again
// here, not shared with the app's Volume.cs, like the test's other Windows calls (see
// Program). It never changes the device.
internal static class SoundLevel
{
    // Output devices, the default one (eRender, eConsole); the volume object wherever it lives.
    private const int Render = 0;
    private const int Console = 0;
    private const int ClsctxAll = 0x17;
    // The enabled, plugged-in devices; reading; a text in a PROPVARIANT; the device's name
    // (PKEY_Device_FriendlyName).
    private const int DeviceStateActive = 1;
    private const int StgmRead = 0;
    private const ushort VtLpwstr = 31;
    private static readonly Guid FriendlyNameFormat = new("a45c254e-df1c-4efd-8020-67d146a850e0");
    private const int FriendlyNameId = 14;
    // The roles a device can be the default for: eConsole, eMultimedia, eCommunications.
    private static readonly int[] Roles = [0, 1, 2];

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

    // The enabled, plugged-in output devices' names, in Windows' order, and the default
    // device's name; null without an output device.
    public static (List<string> Names, string Default)? Outputs()
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            var devices = enumerator.EnumAudioEndpoints(Render, DeviceStateActive);
            var names = new List<string>();
            for (var i = 0; i < devices.GetCount(); i++)
            {
                names.Add(NameOf(devices.Item(i)));
            }
            return (names, NameOf(enumerator.GetDefaultAudioEndpoint(Render, Console)));
        }
        catch (COMException)
        {
            return null;
        }
    }

    // The default output device's id for each role, null for a role without one.
    public static List<string?> DefaultIds() => [.. Roles.Select(DefaultId)];

    private static string? DefaultId(int role)
    {
        try
        {
            return ((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(Render, role).GetId();
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static string NameOf(IMMDevice device)
    {
        var key = new PropertyKey { Format = FriendlyNameFormat, Id = FriendlyNameId };
        device.OpenPropertyStore(StgmRead).GetValue(ref key, out var value);
        try
        {
            return value.Type == VtLpwstr ? Marshal.PtrToStringUni(value.Value) ?? "" : "";
        }
        finally
        {
            PropVariantClear(ref value);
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
        IMMDeviceCollection EnumAudioEndpoints(int dataFlow, int stateMask);
        IMMDevice GetDefaultAudioEndpoint(int dataFlow, int role);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        int GetCount();
        IMMDevice Item(int index);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object Activate(ref Guid id, int context, IntPtr activationParams);
        IPropertyStore OpenPropertyStore(int access);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetId();
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount();
        void GetAt();
        void GetValue(ref PropertyKey key, out PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public int Id;
    }

    // PROPVARIANT: its type, three reserved fields, the value (for a text, a pointer to
    // it), and room to its full size.
    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort Type;
        public ushort Reserved1, Reserved2, Reserved3;
        public IntPtr Value;
        public IntPtr Rest;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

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
