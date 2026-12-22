using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace KittenTyping;

// Tells whether some other program is making sound, from the volume meters
// Windows keeps for its mixer. It reads levels only, never the sound itself.
static class Music
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object? result);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr id, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr id, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator? sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object? session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, IntPtr context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, IntPtr context);
        [PreserveSig] int GetGroupingParam(out Guid group);
        [PreserveSig] int SetGroupingParam(IntPtr group, IntPtr context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr events);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr events);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float peak); }

    static void Free(object? o) { if (o != null) Marshal.ReleaseComObject(o); }

    static bool Sounding()
    {
        object enumerator = new DeviceEnumerator();
        IMMDevice? device = null;
        object? manager = null;
        IAudioSessionEnumerator? sessions = null;
        try
        {
            if (((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(0, 1, out device) != 0 || device == null) return false;
            var iid = typeof(IAudioSessionManager2).GUID;
            if (device.Activate(ref iid, 23, IntPtr.Zero, out manager) != 0 || manager == null) return false;
            if (((IAudioSessionManager2)manager).GetSessionEnumerator(out sessions) != 0 || sessions == null) return false;
            sessions.GetCount(out int n);
            for (int i = 0; i < n; i++)
            {
                if (sessions.GetSession(i, out var session) != 0 || session == null) continue;
                try
                {
                    var control = (IAudioSessionControl2)session;
                    control.GetProcessId(out uint pid);
                    if (pid == Environment.ProcessId || control.IsSystemSoundsSession() == 0) continue;
                    if (((IAudioMeterInformation)session).GetPeakValue(out float peak) == 0 && peak > 0.001f) return true;
                }
                finally { Free(session); }
            }
            return false;
        }
        finally { Free(sessions); Free(manager); Free(device); Free(enumerator); }
    }

    // On after two seconds of sound, so a ping does not count; off after three of silence.
    public static void Watch(Action<bool> changed)
    {
        var thread = new Thread(() =>
        {
            bool playing = false;
            int streak = 0;
            while (true)
            {
                bool sound;
                try { sound = Sounding(); }
                catch (Exception e) when (e is COMException or InvalidCastException) { sound = false; }   // the device went away
                streak = sound == playing ? 0 : streak + 1;
                if (streak >= (playing ? 6 : 4)) { playing = !playing; streak = 0; changed(playing); }
                Thread.Sleep(500);
            }
        }) { IsBackground = true, Name = "music" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }
}
