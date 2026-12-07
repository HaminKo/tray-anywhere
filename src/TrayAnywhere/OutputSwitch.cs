using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace TrayAnywhere;

// Makes an output device Windows' default, as picking it in Windows' sound settings does.
// Windows has no documented call for this. This uses Windows' own undocumented COM
// interface IPolicyConfig, as EarTrumpet and SoundSwitch do (docs/research/volume.md), so
// a Windows update may change it without notice: it is kept in this file alone, and a
// failed switch only leaves the device as it was.
internal static class OutputSwitch
{
    // The roles a device can be the default for: eConsole (most sound), eMultimedia (music
    // and video) and eCommunications (calls, in Teams or Discord). All three, so the sound
    // moves as a whole.
    private static readonly int[] Roles = [0, 1, 2];

    // Makes the device with this id (Volume.OutputDevice.Id) the default for every role,
    // skipping the roles it already has. True if it is the default for all three after,
    // read back from Windows: a changed interface may fail without saying so.
    public static bool MakeDefault(string id)
    {
        try
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            foreach (var role in Roles.Where(role => Volume.DefaultId(role) != id))
            {
                policy.SetDefaultEndpoint(id, role);
            }
        }
        catch (Exception)
        {
            // The interface is gone, or the device went away (unplugged): checked below.
        }
        return Roles.All(role => Volume.DefaultId(role) == id);
    }

    // The interface, declared by hand as in Volume: its methods in the order Windows has
    // them (as EarTrumpet and SoundSwitch declare them, checked against both), up to the
    // one used. The unused ones are placeholders, never called.

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfigClient
    {
    }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        void GetMixFormat();
        void GetDeviceFormat();
        void ResetDeviceFormat();
        void SetDeviceFormat();
        void GetProcessingPeriod();
        void SetProcessingPeriod();
        void GetShareMode();
        void SetShareMode();
        void GetPropertyValue();
        void SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
    }
}
