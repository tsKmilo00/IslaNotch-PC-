using System;
using System.Runtime.InteropServices;
using System.Text;

namespace IslaFlotante
{

static class Native
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] struct POWER { public byte AcLine, BatteryFlag, Percent, Status; public int Life, FullLife; }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int max);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);

    /// Sin icono en Alt+Tab y sin quitarle el foco a lo que estés usando.
    public static void MakeOverlay(IntPtr h)
    {
        SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80 /*TOOLWINDOW*/ | 0x08000000 /*NOACTIVATE*/);
    }

    public static void KeepOnTop(IntPtr h)
    {
        SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    }

    public static bool FullscreenOnPrimary(IntPtr own)
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || h == own || h == GetShellWindow()) return false;
        var name = new StringBuilder(64);
        GetClassName(h, name, name.Capacity);
        var cls = name.ToString();
        if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
        if ((GetWindowLong(h, -16) & 0x00C00000) == 0x00C00000) return false; // tiene barra de título
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref info) || (info.Flags & 1) == 0) return false;
        RECT r;
        GetWindowRect(h, out r);
        return r.Left <= info.Monitor.Left && r.Top <= info.Monitor.Top &&
               r.Right >= info.Monitor.Right && r.Bottom >= info.Monitor.Bottom;
    }

    public static string Battery()
    {
        POWER p;
        if (!GetSystemPowerStatus(out p) || (p.BatteryFlag & 128) != 0 || p.Percent > 100) return "";
        return (p.AcLine == 1 ? "Cargando · " : "Batería ") + p.Percent + "%";
    }
}

/// Volumen general de Windows (Core Audio).
static class SystemVolume
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        // El orden debe coincidir con la interfaz nativa.
        void RegisterControlChangeNotify(IntPtr p);
        void UnregisterControlChangeNotify(IntPtr p);
        void GetChannelCount(out int count);
        void SetMasterVolumeLevel(float db, IntPtr context);
        void SetMasterVolumeLevelScalar(float level, IntPtr context);
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float db, IntPtr context);
        void SetChannelVolumeLevelScalar(uint channel, float level, IntPtr context);
        void GetChannelVolumeLevel(uint channel, out float db);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    static void With(Action<IAudioEndpointVolume> action)
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new Enumerator();
            IMMDevice device;
            enumerator.GetDefaultAudioEndpoint(0, 1, out device);
            var iid = typeof(IAudioEndpointVolume).GUID;
            object volume;
            device.Activate(ref iid, 23, IntPtr.Zero, out volume);
            try { action((IAudioEndpointVolume)volume); }
            finally
            {
                Marshal.ReleaseComObject(volume);
                Marshal.ReleaseComObject(device);
                Marshal.ReleaseComObject(enumerator);
            }
        }
        catch (COMException ex) { Log.Write(ex); } // p. ej. no hay salida de audio
    }

    public static void Get(out float level, out bool muted)
    {
        float l = 0;
        bool m = false;
        With(v =>
        {
            v.GetMasterVolumeLevelScalar(out l);
            v.GetMute(out m);
        });
        level = l;
        muted = m;
    }

    public static void Set(float level)
    {
        With(v =>
        {
            v.SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, level)), IntPtr.Zero);
            if (level > 0) v.SetMute(false, IntPtr.Zero);
        });
    }

    public static void ToggleMute()
    {
        With(v =>
        {
            bool muted;
            v.GetMute(out muted);
            v.SetMute(!muted, IntPtr.Zero);
        });
    }
}
}
