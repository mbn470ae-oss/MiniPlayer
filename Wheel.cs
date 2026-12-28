using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

// The scroll wheel has no "key down" state, so it needs a mouse hook (on its own thread, to never slow the mouse)
static class Wheel
{
    delegate IntPtr Hook(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Hook proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

    static Hook hook; // kept in a field so it is not garbage collected
    public static volatile int Ups, Downs;

    public static void Start()
    {
        if (hook != null) return;
        hook = (code, message, data) =>
        {
            if (code >= 0 && message == (IntPtr)0x020A)
            {
                if ((short)(Marshal.ReadInt32(data, 8) >> 16) > 0) Ups++; else Downs++;
            }
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        };
        new Thread(() => { SetWindowsHookEx(14, hook, GetModuleHandle(null), 0); Dispatcher.Run(); }) { IsBackground = true }.Start();
    }
}
