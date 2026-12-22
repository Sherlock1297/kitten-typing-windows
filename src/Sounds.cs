using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace KittenTyping;

static class Sounds
{
    static readonly Dictionary<(string, double), IntPtr> loaded = new();

    public static void Play(string name, double volume)
    {
        if (name == "none") return;
        if (!loaded.TryGetValue((name, volume), out var data)) loaded[(name, volume)] = data = Load(name, volume);
        if (data != IntPtr.Zero) Native.PlaySound(data, IntPtr.Zero, 0x0001 | 0x0002 | 0x0004);   // async, no default beep, from memory
    }

    // The files are 16-bit mono with a 44-byte header. Windows plays them from
    // unmanaged memory, which is kept: there are only a handful.
    static IntPtr Load(string name, double volume)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".wav");
        if (s == null) return IntPtr.Zero;
        var bytes = new byte[s.Length];
        s.ReadExactly(bytes);
        var samples = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(44));
        for (int i = 0; i < samples.Length; i++) samples[i] = (short)(samples[i] * Math.Clamp(volume, 0, 1));
        var p = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, p, bytes.Length);
        return p;
    }
}
