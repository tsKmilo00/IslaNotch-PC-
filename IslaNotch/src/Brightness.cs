using System;
using System.Management;
using System.Threading;
using System.Threading.Tasks;

namespace IslaFlotante
{
    /// Brillo de la pantalla integrada (WMI). Los monitores externos no lo admiten.
    static class Brightness
    {
        static int pending = -1;
        static int working;

        /// Devuelve -1 si la pantalla no permite cambiarlo.
        public static int Get()
        {
            try
            {
                using (var search = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (ManagementObject monitor in search.Get())
                        return Convert.ToInt32(monitor["CurrentBrightness"]);
            }
            catch (Exception ex) { Log.Write(ex); }
            return -1;
        }

        /// No bloquea: si llegan varios cambios seguidos solo aplica el último.
        public static void Set(int percent)
        {
            Interlocked.Exchange(ref pending, Math.Max(5, Math.Min(100, percent)));
            if (Interlocked.CompareExchange(ref working, 1, 0) != 0) return;
            Task.Run(() =>
            {
                try
                {
                    int value;
                    while ((value = Interlocked.Exchange(ref pending, -1)) >= 0) Apply(value);
                }
                finally { Interlocked.Exchange(ref working, 0); }
            });
        }

        static void Apply(int percent)
        {
            try
            {
                using (var search = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (ManagementObject monitor in search.Get())
                        monitor.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent });
            }
            catch (Exception ex) { Log.Write(ex); }
        }
    }
}
