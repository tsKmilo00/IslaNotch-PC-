using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace IslaFlotante
{
    public sealed class Settings
    {
        public bool OnlySpotify;
        public bool HideOnFullscreen = true;
        public bool OpenOnHover = true;
        public double OffsetX;
        public bool Pill;
        public bool Asked, AllowVoice, AllowPower, AllowApps;

        public static string Folder
        {
            get { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); }
        }
        static string FilePath { get { return Path.Combine(Folder, "config.txt"); } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var p = line.Split('=');
                    if (p.Length != 2) continue;
                    if (p[0] == "soloSpotify") s.OnlySpotify = p[1] == "True";
                    if (p[0] == "ocultarPantallaCompleta") s.HideOnFullscreen = p[1] == "True";
                    if (p[0] == "abrirAlPasar") s.OpenOnHover = p[1] == "True";
                    if (p[0] == "permisos") s.Asked = p[1] == "True";
                    if (p[0] == "permisoVoz") s.AllowVoice = p[1] == "True";
                    if (p[0] == "permisoEnergia") s.AllowPower = p[1] == "True";
                    if (p[0] == "permisoApps") s.AllowApps = p[1] == "True";
                    if (p[0] == "pildora") s.Pill = p[1] == "True";
                    if (p[0] == "posicion") double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out s.OffsetX);
                }
            }
            catch (IOException) { }
            return s;
        }

        public void Save()
        {
            try
            {
                File.WriteAllLines(FilePath, new[] {
                    "soloSpotify=" + OnlySpotify,
                    "pildora=" + Pill,
                    "permisos=" + Asked,
                    "permisoVoz=" + AllowVoice,
                    "permisoEnergia=" + AllowPower,
                    "permisoApps=" + AllowApps,
                    "ocultarPantallaCompleta=" + HideOnFullscreen,
                    "abrirAlPasar=" + OpenOnHover,
                    "posicion=" + OffsetX.ToString(CultureInfo.InvariantCulture) });
            }
            catch (Exception ex) { Log.Write(ex); }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool StartsWithWindows
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue("IslaFlotante") != null;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue("IslaFlotante", "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                    else key.DeleteValue("IslaFlotante", false);
                }
            }
        }
    }

    public static class Log
    {
        public static void Write(Exception ex)
        {
            try
            {
                var path = Path.Combine(Settings.Folder, "errores.log");
                if (File.Exists(path) && new FileInfo(path).Length > 200000) File.Delete(path);
                File.AppendAllText(path, DateTime.Now.ToString("s") + " " + ex + "\r\n");
            }
            catch (IOException) { }
        }
    }
}
