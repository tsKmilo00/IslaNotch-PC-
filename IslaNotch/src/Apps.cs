using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace IslaFlotante
{
    public sealed class AppEntry
    {
        public string Name;
        public string Id;
    }

    /// Las aplicaciones instaladas, tal como aparecen en el menú Inicio.
    static class Apps
    {
        /// Frase que se puede decir -> aplicación.
        public static Dictionary<string, AppEntry> Spoken()
        {
            var all = new List<AppEntry>();
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic folder = shell.NameSpace("shell:AppsFolder");
                foreach (dynamic item in folder.Items())
                {
                    string name = item.Name;
                    string id = item.Path;
                    if (Regex.IsMatch(name, "uninstall|desinstal|readme|ayuda|help|manual|documenta|website|sitio web", RegexOptions.IgnoreCase))
                        continue;
                    all.Add(new AppEntry { Name = name, Id = id });
                }
            }
            catch (Exception ex) { Log.Write(ex); }

            var spoken = new Dictionary<string, AppEntry>();
            // Primero los nombres completos, para que un atajo no le quite el sitio a otra app.
            foreach (var app in all) Add(spoken, Clean(app.Name), app);
            foreach (var app in all)
                Add(spoken, Regex.Replace(Clean(app.Name), "^(microsoft|google|adobe|mozilla) ", ""), app);
            return spoken;
        }

        static void Add(Dictionary<string, AppEntry> spoken, string phrase, AppEntry app)
        {
            if (phrase.Length > 1 && !spoken.ContainsKey(phrase)) spoken.Add(phrase, app);
        }

        static string Clean(string name)
        {
            var s = Regex.Replace(name.ToLowerInvariant(), "\\(.*?\\)", " ");
            s = Regex.Replace(s, "[^\\p{L}\\p{Nd} ]", " ");
            s = Regex.Replace(s, "\\b(\\d+|x64|x86|64 bit|32 bit)\\b", " ");
            return Regex.Replace(s, " +", " ").Trim();
        }

        public static void Open(AppEntry app)
        {
            Process.Start("explorer.exe", "shell:AppsFolder\\" + app.Id);
        }
    }
}
