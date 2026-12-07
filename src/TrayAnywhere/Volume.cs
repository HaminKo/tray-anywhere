using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace TrayAnywhere;

// The volume of Windows' default output device, the one Windows' own volume slider
// changes, and the list of output devices, through Windows' Core Audio API. All the
// documented sound code is here, so a change in Windows is fixed in one place; switching
// the device, which Windows doesn't document, is in OutputSwitch. Each call asks Windows
// for the default device again: a switch to headphones needs nothing more. Setting the
// volume this way shows no Windows popup (only the keyboard's volume keys do).
internal static class Volume
{
    // GetDefaultAudioEndpoint's choices: output (not recording) devices, and the default
    // device (eConsole), as in Microsoft's examples. Windows' sound settings set the
    // default device for every role at once.
    private const int Render = 0;
    private const int Console = 0;
    // Activate: the volume object may live in this process or in Windows' audio service.
    private const int ClsctxAll = 0x17;
    // EnumAudioEndpoints: only the enabled, plugged-in devices (DEVICE_STATE_ACTIVE).
    private const int DeviceStateActive = 1;
    // OpenPropertyStore: for reading (STGM_READ).
    private const int StgmRead = 0;
    // A PROPVARIANT that holds a text (VT_LPWSTR).
    private const ushort VtLpwstr = 31;
    // A device's name as Windows shows it, "Speakers (Realtek(R) Audio)":
    // PKEY_Device_FriendlyName.
    private static readonly Guid FriendlyNameFormat = new("a45c254e-df1c-4efd-8020-67d146a850e0");
    private const int FriendlyNameId = 14;

    // An output device: its id, by which OutputSwitch makes it the default, its name, and
    // whether it is the default device now.
    public sealed record OutputDevice(string Id, string Name, bool IsDefault);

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

    // The enabled, plugged-in output devices, as Windows' Quick Settings lists them (not
    // checked), by name; empty without any, or when Windows' audio fails (as in Read).
    // This and the two below run at a click or a hover only, not twice a second, so .NET's
    // garbage collector may release their COM objects whenever it likes.
    public static List<OutputDevice> Outputs()
    {
        try
        {
            var defaultId = DefaultId(Console);
            var devices = ((IMMDeviceEnumerator)new MMDeviceEnumerator()).EnumAudioEndpoints(Render, DeviceStateActive);
            var outputs = new List<OutputDevice>();
            for (var i = 0; i < devices.GetCount(); i++)
            {
                // A device that fails (unplugged while the list is read) is left out, not
                // the whole list (code review).
                try
                {
                    var device = devices.Item(i);
                    var id = device.GetId();
                    outputs.Add(new OutputDevice(id, NameOf(device), id == defaultId));
                }
                catch (Exception)
                {
                }
            }
            // Windows gives them in the order of their ids, which looks random.
            return [.. outputs.OrderBy(output => output.Name, StringComparer.CurrentCultureIgnoreCase)];
        }
        catch (Exception)
        {
            return [];
        }
    }

    // The default output device's name, or null without one.
    public static string? DefaultName()
    {
        try
        {
            return NameOf(((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(Render, Console));
        }
        catch (Exception)
        {
            return null;
        }
    }

    // The id of the default output device for a role (OutputSwitch's), or null without one.
    public static string? DefaultId(int role)
    {
        try
        {
            return ((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(Render, role).GetId();
        }
        catch (Exception)
        {
            return null;
        }
    }

    // A device's name as Windows shows it; empty if it has none.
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
            // Frees the text, which Windows made for this call.
            PropVariantClear(ref value);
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
        // Windows makes the text; .NET frees it after copying it into the string.
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetId();
    }

    // From propsys.h.
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount();
        void GetAt();
        void GetValue(ref PropertyKey key, out PropVariant value);
    }

    // PROPERTYKEY: a group of properties and one property in it.
    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public int Id;
    }

    // PROPVARIANT: its type, three reserved fields, then the value; for a text, a pointer to
    // it. The last field only gives the struct its full size (16 bytes in a 32-bit
    // process, 24 in a 64-bit one).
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
