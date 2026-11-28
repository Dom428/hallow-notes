// Hallow Notes - the few Windows calls it makes (window flags, DPI awareness, bringing its window to the front).
using System;
using System.Runtime.InteropServices;

namespace HallowNotes
{
    public static class Native
    {
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("kernel32.dll")] public static extern bool GetProcessIoCounters(IntPtr p, out IoCounters c);
        [StructLayout(LayoutKind.Sequential)] public struct IoCounters { public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }
    }
}
