using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KittenTyping;

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] struct RAWKEY
    {
        public uint Type, Size; public IntPtr Device, WParam;
        public ushort MakeCode, Flags, Reserved, VKey; public uint Message, Extra;
    }

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, out RAWKEY data, ref uint size, uint header);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, char[] name, int max);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr h, int index, IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    [DllImport("winmm.dll")] public static extern bool PlaySound(IntPtr data, IntPtr module, uint flags);

    // Raw input only listens: unlike a keyboard hook it cannot delay or swallow anyone's typing.
    public static void ListenToKeyboard(IntPtr window)
    {
        var d = new[] { new RAWINPUTDEVICE { Page = 1, Usage = 6, Flags = 0x100 /* RIDEV_INPUTSINK */, Target = window } };
        if (!RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>())) throw new System.ComponentModel.Win32Exception();
    }

    static readonly HashSet<int> down = new();

    // The Linux-style code of a key that just went down, or null for releases and auto-repeat.
    public static int? KeyDown(IntPtr lParam)
    {
        uint size = (uint)Marshal.SizeOf<RAWKEY>();
        uint header = (uint)(8 + 2 * IntPtr.Size);
        if (GetRawInputData(lParam, 0x10000003, out var k, ref size, header) is uint.MaxValue or 0 || k.Type != 1) return null;
        int scan = k.MakeCode != 0 ? k.MakeCode : (int)MapVirtualKey(k.VKey, 0);
        bool extended = (k.Flags & 2) != 0;
        if (k.VKey == 0xFF || scan == 0xFF || (extended && scan == 0x2A)) return null;   // filler around some keys
        int id = scan | (extended ? 0x100 : 0);
        if ((k.Flags & 1) != 0) { down.Remove(id); return null; }
        if (!down.Add(id)) return null;
        if (!extended) return scan + 8;
        return scan switch
        {
            0x1C => 104, 0x1D => 105, 0x38 => 108, 0x5B => 133, 0x5C => 134, 0x5D => 135,
            0x48 => 111, 0x4B => 113, 0x4D => 114, 0x50 => 116, 0x53 => 119, _ => 255
        };
    }

    static readonly string[] secret = ["1password", "bitwarden", "keepass", "lastpass", "credentialuibroker"];
    static IntPtr checkedWindow;
    static bool checkedSecret;

    public static bool PasswordWindow()
    {
        var h = GetForegroundWindow();
        if (h == checkedWindow) return checkedSecret;
        checkedWindow = h;
        checkedSecret = false;
        GetWindowThreadProcessId(h, out uint pid);
        try
        {
            using var p = Process.GetProcessById((int)pid);
            checkedSecret = Array.Exists(secret, s => p.ProcessName.Contains(s, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
        return checkedSecret;
    }

    // Whether a game or a video covers the whole of this screen.
    public static bool Fullscreen(System.Drawing.Rectangle screen)
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || !GetWindowRect(h, out var r)) return false;
        if (r.Left > screen.Left || r.Top > screen.Top || r.Right < screen.Right || r.Bottom < screen.Bottom) return false;
        if ((GetWindowLongPtr(h, -16).ToInt64() & 0xC00000) == 0xC00000) return false;   // has a title bar: only maximised
        var name = new char[64];
        var cls = new string(name, 0, GetClassName(h, name, name.Length));
        return cls is not ("Progman" or "WorkerW" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow");
    }

    // No taskbar button, no Alt+Tab, and clicking the cat does not take the focus from your work.
    public static void MakePet(IntPtr h) => SetWindowLongPtr(h, -20, new IntPtr(GetWindowLongPtr(h, -20).ToInt64() | 0x08000000 | 0x80));

    public static void MoveTo(IntPtr h, double x, double y) =>
        SetWindowPos(h, new IntPtr(-1), (int)Math.Round(x), (int)Math.Round(y), 0, 0, 0x0001 | 0x0010);   // topmost; keep size, no focus

    public static double ScaleAt(int x, int y) =>
        GetDpiForMonitor(MonitorFromPoint(new POINT { X = x, Y = y }, 2), 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1;
}
