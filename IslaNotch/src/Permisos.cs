using System.Windows;
using System.Windows.Controls;

namespace IslaFlotante
{
    /// Ventana donde cada persona elige qué puede hacer la app en su equipo.
    static class Permisos
    {
        public static bool Ask(Settings settings, bool firstRun)
        {
            var panel = new StackPanel { Margin = new Thickness(22) };
            panel.Children.Add(new TextBlock
            {
                Text = "Elige qué puede hacer IslaNotch en este equipo",
                FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap
            });
            panel.Children.Add(new TextBlock
            {
                Text = "Puedes cambiarlo después con clic derecho sobre la isla > Permisos.",
                Opacity = 0.7, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 8)
            });

            var voice = Option(panel, "Usar el micrófono",
                "Solo escucha cuando pulsas el micrófono o Ctrl+Alt+H.", settings.AllowVoice);
            var power = Option(panel, "Apagar, reiniciar y bloquear por voz",
                "Apagar y reiniciar esperan 10 segundos para que puedas cancelar.", settings.AllowPower);
            var apps = Option(panel, "Abrir aplicaciones por voz",
                "Consulta la lista de programas instalados.", settings.AllowApps);
            var startup = Option(panel, "Iniciar junto con Windows",
                "La isla aparecerá al encender el equipo.", Settings.StartsWithWindows);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };
            var cancel = new Button { Content = firstRun ? "Salir" : "Cancelar", IsCancel = true, MinWidth = 90, Padding = new Thickness(10, 5, 10, 5) };
            var accept = new Button { Content = "Aceptar", IsDefault = true, MinWidth = 90, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(8, 0, 0, 0) };
            buttons.Children.Add(cancel);
            buttons.Children.Add(accept);
            panel.Children.Add(buttons);

            var window = new Window
            {
                Title = "IslaNotch: permisos",
                Content = panel,
                Width = 420,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Topmost = true
            };
            accept.Click += (s, e) => { window.DialogResult = true; };
            if (window.ShowDialog() != true) return false;

            settings.Asked = true;
            settings.AllowVoice = voice.IsChecked == true;
            settings.AllowPower = power.IsChecked == true;
            settings.AllowApps = apps.IsChecked == true;
            settings.Save();
            Settings.StartsWithWindows = startup.IsChecked == true;
            return true;
        }

        static CheckBox Option(Panel parent, string title, string detail, bool value)
        {
            var text = new StackPanel { Margin = new Thickness(6, -1, 0, 0) };
            text.Children.Add(new TextBlock { Text = title, FontSize = 13 });
            text.Children.Add(new TextBlock { Text = detail, FontSize = 11, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
            var box = new CheckBox { Content = text, IsChecked = value, Margin = new Thickness(0, 10, 0, 0) };
            parent.Children.Add(box);
            return box;
        }
    }
}
