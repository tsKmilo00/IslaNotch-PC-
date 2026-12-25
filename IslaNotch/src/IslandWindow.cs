using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.Media;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace IslaFlotante
{

    public sealed class IslandWindow : Window
    {
        const double SmallW = 170, MediaW = 230, SmallH = 30, BigW = 340;
        static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-CL");

        readonly Settings settings = Settings.Load();
        readonly Media media = new Media();
        readonly FrameworkElement view;
        readonly Border island, bigArt, compactArtBox;
        readonly Grid compact;
        readonly StackPanel expanded, bars, mediaPanel;
        readonly Path earLeft, earRight;
        readonly DockPanel confirm, brightPanel;
        readonly Slider bright;
        readonly Button mic;
        readonly Voice voice = new Voice();
        readonly DispatcherTimer countdown = new DispatcherTimer() { Interval = TimeSpan.FromSeconds(1) };
        readonly DispatcherTimer statusTimer = new DispatcherTimer() { Interval = TimeSpan.FromSeconds(3.5) };
        string power;
        int secondsLeft;
        bool hasMedia, syncingBright;
        double targetW, targetH;
        readonly Ellipse compactArt;
        readonly Slider progress, volume;
        readonly Button shuffle, prev, play, next, repeat, mute;

        readonly DispatcherTimer tick = new DispatcherTimer() { Interval = TimeSpan.FromMilliseconds(500) };
        readonly DispatcherTimer openTimer = new DispatcherTimer() { Interval = TimeSpan.FromMilliseconds(140) };
        readonly DispatcherTimer closeTimer = new DispatcherTimer() { Interval = TimeSpan.FromMilliseconds(500) };

        Session session;
        IntPtr handle;
        bool isOpen, refreshing, seeking, syncing, animatingBars, menuOpen;
        bool pressed, dragged;
        Point pressPoint;
        double pressLeft, duration;
        string trackKey = "";
        int artRetries;

        T Get<T>(string name) where T : class { return (T)view.FindName(name); }
        TextBlock Text(string name) { return Get<TextBlock>(name); }

        public IslandWindow()
        {
            Title = "Isla Flotante";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent; // lo transparente deja pasar los clics
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 450;
            Height = 390;

            using (var stream = typeof(IslandWindow).Assembly.GetManifestResourceStream("Island.xaml"))
                view = (FrameworkElement)XamlReader.Load(stream);
            Content = view;

            island = Get<Border>("Island");
            compact = Get<Grid>("Compact");
            expanded = Get<StackPanel>("Expanded");
            bars = Get<StackPanel>("Bars");
            compactArt = Get<Ellipse>("CompactArt");
            bigArt = Get<Border>("BigArt");
            progress = Get<Slider>("Progress");
            volume = Get<Slider>("Volume");
            shuffle = Get<Button>("Shuffle");
            prev = Get<Button>("Prev");
            play = Get<Button>("PlayPause");
            next = Get<Button>("Next");
            repeat = Get<Button>("Repeat");
            mute = Get<Button>("Mute");
            compactArtBox = Get<Border>("CompactArtBox");
            mediaPanel = Get<StackPanel>("MediaPanel");
            earLeft = Get<Path>("EarLeft");
            earRight = Get<Path>("EarRight");
            confirm = Get<DockPanel>("Confirm");
            brightPanel = Get<DockPanel>("BrightPanel");
            bright = Get<Slider>("Bright");
            mic = Get<Button>("Mic");

            WireButtons();
            WireSliders();
            WireMouse();
            WireExtras();
            ApplyShape();
            ApplyPermissions();
            island.ContextMenu = BuildMenu();

            SourceInitialized += (_, __) =>
            {
                handle = new WindowInteropHelper(this).Handle;
                Native.MakeOverlay(handle);
                // Ctrl+Alt+H: hablar sin tocar el mouse.
                if (!Native.RegisterHotKey(handle, 1, 0x0001 | 0x0002 | 0x4000, 0x48))
                    Log.Write(new InvalidOperationException("Ctrl+Alt+H ya lo usa otro programa."));
                HwndSource.FromHwnd(handle).AddHook(OnMessage);
            };
            Loaded += async (_, __) =>
            {
                Place();
                UpdateClock();
                tick.Start();
                await RefreshAsync();
                // La voz se prepara cuando la app ya está en pantalla.
                await Dispatcher.InvokeAsync(() =>
                {
                    try { if (settings.AllowVoice) voice.Prepare(); }
                    catch (Exception ex) { Log.Write(ex); }
                }, DispatcherPriority.ApplicationIdle);
            };
            tick.Tick += async (_, __) =>
            {
                UpdateClock();
                UpdateWindow();
                await RefreshAsync();
            };
            openTimer.Tick += (_, __) => { openTimer.Stop(); SetOpen(true); };
            closeTimer.Tick += (_, __) =>
            {
                if (Busy() || Mouse.LeftButton == MouseButtonState.Pressed) return;
                closeTimer.Stop();
                if (!island.IsMouseOver) SetOpen(false);
            };
        }

        void Place()
        {
            double screen = SystemParameters.PrimaryScreenWidth;
            double center = (screen - Width) / 2;
            double limit = Math.Max(0, (screen - SmallW) / 2);
            settings.OffsetX = Math.Max(-limit, Math.Min(limit, settings.OffsetX));
            Left = center + settings.OffsetX;
            Top = 0;
        }

        void UpdateWindow()
        {
            bool hide = !Busy() && settings.HideOnFullscreen && Native.FullscreenOnPrimary(handle);
            Visibility = hide ? Visibility.Hidden : Visibility.Visible;
            if (!hide && !menuOpen) Native.KeepOnTop(handle);
            if (!pressed) Place();
        }

        void UpdateClock()
        {
            var now = DateTime.Now;
            var time = now.ToString("HH:mm");
            Text("CompactTime").Text = time;
            Text("BigTime").Text = time;
            Text("CompactDate").Text = Capital(now.ToString("ddd d MMM", Es).Replace(".", ""));
            Text("BigDate").Text = Capital(now.ToString("dddd, d 'de' MMMM", Es));
            if (isOpen)
            {
                Text("BatteryText").Text = Native.Battery();
                UpdateVolume();
            }
        }

        static string Capital(string s) { return s.Length == 0 ? s : char.ToUpper(s[0], Es) + s.Substring(1); }

        void UpdateVolume()
        {
            float level;
            bool muted;
            SystemVolume.Get(out level, out muted);
            if (Mouse.LeftButton != MouseButtonState.Pressed)
            {
                syncing = true;
                volume.Value = level;
                syncing = false;
            }
            Text("VolText").Text = muted ? "Mute" : Math.Round(level * 100) + "%";
            mute.Content = muted || level == 0 ? "\uE74F" : "\uE767";
        }

        async Task RefreshAsync()
        {
            if (refreshing) return;
            refreshing = true;
            try
            {
                session = await media.CurrentAsync(settings.OnlySpotify);
                if (session == null) { ShowNothing(); return; }

                var info = session.GetPlaybackInfo();
                var props = await session.TryGetMediaPropertiesAsync();
                bool playing = Media.IsPlaying(session);

                var key = session.SourceAppUserModelId + "|" + props.Title + "|" + props.Artist;
                if (key != trackKey)
                {
                    trackKey = key;
                    artRetries = 4; // la carátula a veces llega un poco después que el título
                    SetArt(null);
                }
                if (artRetries > 0)
                {
                    artRetries--;
                    try { var art = await Media.ArtAsync(props.Thumbnail); if (art != null) SetArt(art); }
                    catch (Exception ex) { Log.Write(ex); }
                }

                Text("TitleText").Text = string.IsNullOrWhiteSpace(props.Title) ? "Sin título" : props.Title;
                Text("ArtistText").Text = props.Artist;
                play.Content = playing ? "\uE769" : "\uE768";

                var controls = info.Controls;
                prev.IsEnabled = controls.IsPreviousEnabled;
                next.IsEnabled = controls.IsNextEnabled;
                play.IsEnabled = true;
                shuffle.IsEnabled = controls.IsShuffleEnabled;
                repeat.IsEnabled = controls.IsRepeatEnabled;
                var green = new SolidColorBrush(Color.FromRgb(0x1E, 0xD7, 0x60));
                shuffle.Foreground = info.IsShuffleActive == true ? green : Brushes.White;
                var mode = info.AutoRepeatMode ?? MediaPlaybackAutoRepeatMode.None;
                repeat.Foreground = mode == MediaPlaybackAutoRepeatMode.None ? Brushes.White : green;
                repeat.Content = mode == MediaPlaybackAutoRepeatMode.Track ? "\uE8ED" : "\uE8EE";

                var line = session.GetTimelineProperties();
                duration = (line.EndTime - line.StartTime).TotalSeconds;
                var position = line.Position - line.StartTime;
                if (playing && line.LastUpdatedTime.Year > 2000)
                    position += DateTimeOffset.Now - line.LastUpdatedTime;
                double seconds = Math.Max(0, Math.Min(position.TotalSeconds, Math.Max(0, duration)));
                progress.IsEnabled = duration > 0 && controls.IsPlaybackPositionEnabled;
                if (!seeking)
                {
                    progress.Value = duration > 0 ? seconds / duration : 0;
                    Text("PosText").Text = Clock(seconds);
                }
                Text("DurText").Text = Clock(duration);
                SetHasMedia(true);
                AnimateBars(playing);
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                ShowNothing();
            }
            finally { refreshing = false; }
        }

        void ShowNothing()
        {
            session = null;
            trackKey = "";
            SetArt(null);
            progress.Value = 0;
            AnimateBars(false);
            SetHasMedia(false);
        }

        /// Sin reproductor abierto no se muestra nada relacionado con audio.
        void SetHasMedia(bool value)
        {
            if (value == hasMedia) return;
            hasMedia = value;
            var visibility = value ? Visibility.Visible : Visibility.Collapsed;
            mediaPanel.Visibility = visibility;
            compactArtBox.Visibility = visibility;
            bars.Visibility = visibility;
            Resize();
        }

        void SetArt(ImageSource art)
        {
            Brush brush = art == null ? (Brush)Brushes.Transparent : new ImageBrush(art) { Stretch = Stretch.UniformToFill };
            compactArt.Fill = brush;
            bigArt.Background = brush;
        }

        static string Clock(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
        }

        void AnimateBars(bool on)
        {
            if (on == animatingBars) return;
            animatingBars = on;
            int i = 0;
            foreach (Rectangle bar in bars.Children)
            {
                DoubleAnimation animation = null;
                if (on)
                {
                    animation = new DoubleAnimation(4, 15 - i * 2, TimeSpan.FromMilliseconds(330 + i * 110))
                    { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                    Timeline.SetDesiredFrameRate(animation, 24);
                }
                bar.BeginAnimation(HeightProperty, animation);
                i++;
            }
        }

        void SetOpen(bool open)
        {
            if (open == isOpen) return;
            isOpen = open;
            if (open) { expanded.Visibility = Visibility.Visible; UpdateClock(); ReadBrightness(); }
            else compact.Visibility = Visibility.Visible;

            ApplyShape();
            var time = TimeSpan.FromMilliseconds(240);
            var show = open ? (FrameworkElement)expanded : compact;
            var gone = open ? (FrameworkElement)compact : expanded;
            show.BeginAnimation(OpacityProperty, new DoubleAnimation(1, time));
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(110));
            fade.Completed += (s, e) => { if (isOpen == open) gone.Visibility = Visibility.Collapsed; };
            gone.BeginAnimation(OpacityProperty, fade);
            Resize();
        }

        /// Ajusta la isla a lo que haya que mostrar en este momento.
        void Resize()
        {
            double w, h;
            if (isOpen)
            {
                expanded.InvalidateMeasure();
                expanded.Measure(new Size(BigW, double.PositiveInfinity));
                w = BigW;
                h = expanded.DesiredSize.Height;
            }
            else
            {
                w = hasMedia ? MediaW : SmallW;
                h = SmallH;
            }
            if (w == targetW && h == targetH) return;
            targetW = w;
            targetH = h;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var time = TimeSpan.FromMilliseconds(240);
            island.BeginAnimation(WidthProperty, new DoubleAnimation(w, time) { EasingFunction = ease });
            island.BeginAnimation(HeightProperty, new DoubleAnimation(h, time) { EasingFunction = ease });
        }

        /// Pegada al borde (como un notch) o píldora flotante.
        void ApplyShape()
        {
            double r = isOpen ? 22 : 15;
            bool pill = settings.Pill;
            island.CornerRadius = pill ? new CornerRadius(r) : new CornerRadius(0, 0, r, r);
            island.Margin = new Thickness(0, pill ? 6 : 0, 0, 0);
            island.BorderThickness = new Thickness(pill ? 1 : 0);
            earLeft.Visibility = earRight.Visibility = pill ? Visibility.Collapsed : Visibility.Visible;
        }

        void WireButtons()
        {
            Func<Func<Session, Task>, Task> Do = async action =>
            {
                if (session == null) return;
                try { await action(session); await Task.Delay(120); await RefreshAsync(); }
                catch (Exception ex) { Log.Write(ex); }
            };
            prev.Click += async (_, __) => await Do(async s => await s.TrySkipPreviousAsync());
            next.Click += async (_, __) => await Do(async s => await s.TrySkipNextAsync());
            play.Click += async (_, __) => await Do(async s => await s.TryTogglePlayPauseAsync());
            shuffle.Click += async (_, __) => await Do(async s =>
                await s.TryChangeShuffleActiveAsync(s.GetPlaybackInfo().IsShuffleActive != true));
            repeat.Click += async (_, __) => await Do(async s =>
            {
                var mode = s.GetPlaybackInfo().AutoRepeatMode ?? MediaPlaybackAutoRepeatMode.None;
                var nextMode = mode == MediaPlaybackAutoRepeatMode.None ? MediaPlaybackAutoRepeatMode.List
                    : mode == MediaPlaybackAutoRepeatMode.List ? MediaPlaybackAutoRepeatMode.Track
                    : MediaPlaybackAutoRepeatMode.None;
                await s.TryChangeAutoRepeatModeAsync(nextMode);
            });
            mute.Click += (_, __) => { SystemVolume.ToggleMute(); UpdateVolume(); };
                    }

        void LaunchSpotify()
        {
            try { Process.Start(new ProcessStartInfo("spotify:") { UseShellExecute = true }); }
            catch (Exception ex)
            {
                Log.Write(ex);
                Flash("No encontré Spotify instalado");
            }
        }

        void WireSliders()
        {
            volume.ValueChanged += (_, e) =>
            {
                if (syncing) return;
                SystemVolume.Set((float)e.NewValue);
                UpdateVolume();
            };
            progress.AddHandler(PreviewMouseLeftButtonDownEvent,
                new MouseButtonEventHandler((_, __) => seeking = true), true);
            progress.ValueChanged += (_, e) => { if (seeking) Text("PosText").Text = Clock(e.NewValue * duration); };
            progress.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(async (_, __) =>
            {
                // Se espera a que el slider termine de aplicar el valor.
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
                if (session != null && duration > 0)
                {
                    try
                    {
                        var line = session.GetTimelineProperties();
                        var target = line.StartTime + TimeSpan.FromSeconds(progress.Value * duration);
                        await session.TryChangePlaybackPositionAsync(target.Ticks);
                        await Task.Delay(400);
                    }
                    catch (Exception ex) { Log.Write(ex); }
                }
                seeking = false;
            }), true);
            progress.LostMouseCapture += async (_, __) => { await Task.Delay(800); seeking = false; };
        }

        void WireMouse()
        {
            island.MouseEnter += (_, __) => { closeTimer.Stop(); if (settings.OpenOnHover && !isOpen) openTimer.Start(); };
            island.MouseLeave += (_, __) => { openTimer.Stop(); if (isOpen) closeTimer.Start(); };
            island.MouseWheel += (_, e) =>
            {
                float level;
                bool muted;
                SystemVolume.Get(out level, out muted);
                SystemVolume.Set(level + (e.Delta > 0 ? 0.02f : -0.02f));
                UpdateVolume();
            };

            // Arrastrar de lado a lado; los botones y sliders consumen sus propios clics.
            island.MouseLeftButtonDown += (_, e) =>
            {
                openTimer.Stop();
                pressed = true;
                dragged = false;
                pressPoint = PointToScreen(e.GetPosition(this));
                pressLeft = Left;
                island.CaptureMouse();
            };
            island.MouseMove += (_, e) =>
            {
                if (!pressed) return;
                var now = PointToScreen(e.GetPosition(this));
                double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                double dx = (now.X - pressPoint.X) / scale;
                if (Math.Abs(dx) > 4) dragged = true;
                if (dragged) Left = pressLeft + dx;
            };
            island.MouseLeftButtonUp += (_, __) =>
            {
                if (!pressed) return;
                pressed = false;
                island.ReleaseMouseCapture();
                if (dragged)
                {
                    settings.OffsetX = Left - (SystemParameters.PrimaryScreenWidth - Width) / 2;
                    Place();
                    settings.Save();
                }
                else SetOpen(settings.OpenOnHover || !isOpen);
            };
            island.LostMouseCapture += (_, __) => pressed = false;
        }

        void WireExtras()
        {
            bright.ValueChanged += (s, e) =>
            {
                Text("BrightText").Text = Math.Round(e.NewValue) + "%";
                if (!syncingBright) Brightness.Set((int)Math.Round(e.NewValue));
            };
            mic.Click += (s, e) => ToggleListening();
            Get<Button>("CancelPower").Click += (s, e) => CancelPower("Cancelado");
            countdown.Tick += (s, e) =>
            {
                secondsLeft--;
                if (secondsLeft > 0) { ShowCountdown(); return; }
                var action = power;
                CancelPower(null);
                // Sin /f: los programas con cambios sin guardar pueden detener el apagado.
                Process.Start(new ProcessStartInfo("shutdown.exe", action == "apagar" ? "/s /t 0" : "/r /t 0")
                { UseShellExecute = false, CreateNoWindow = true });
            };
            statusTimer.Tick += (s, e) =>
            {
                statusTimer.Stop();
                SetStatus(null);
                if (!island.IsMouseOver && !Busy()) SetOpen(false);
            };
            voice.Finished = (command, heard, confidence) =>
                Dispatcher.BeginInvoke(new Action(() => OnHeard(command, heard, confidence)));
        }

        bool Busy()
        {
            return menuOpen || voice.Listening || power != null || statusTimer.IsEnabled;
        }

        IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == 0x0312) { ToggleListening(); handled = true; }
            return IntPtr.Zero;
        }

        async void ReadBrightness()
        {
            int value = await Task.Run(() => Brightness.Get());
            brightPanel.Visibility = value < 0 ? Visibility.Collapsed : Visibility.Visible;
            if (value >= 0 && Mouse.LeftButton != MouseButtonState.Pressed)
            {
                syncingBright = true;
                bright.Value = value;
                syncingBright = false;
                Text("BrightText").Text = value + "%";
            }
            Resize();
        }

        void SetStatus(string message)
        {
            var label = Text("VoiceText");
            label.Text = message ?? "";
            label.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
            mic.Foreground = voice.Listening ? new SolidColorBrush(Color.FromRgb(0x8A, 0xB4, 0xFF)) : Brushes.White;
            Resize();
        }

        /// Muestra un aviso unos segundos y luego la isla se cierra sola.
        void Flash(string message)
        {
            SetOpen(true);
            statusTimer.Stop();
            statusTimer.Start();
            SetStatus(message);
        }

        void ApplyPermissions()
        {
            mic.Visibility = settings.AllowVoice ? Visibility.Visible : Visibility.Collapsed;
            if (!settings.AllowVoice) voice.Cancel();
            if (!settings.AllowPower && power != null) CancelPower(null);
            Resize();
        }

        void ToggleListening()
        {
            if (power != null) { CancelPower("Cancelado"); return; }
            if (voice.Listening)
            {
                voice.Cancel();
                Flash("Micrófono apagado");
                return;
            }
            Visibility = Visibility.Visible;
            if (!settings.AllowVoice)
            {
                Flash("La voz está desactivada: clic derecho > Permisos");
                return;
            }
            SetOpen(true);
            statusTimer.Stop();
            try
            {
                voice.Listen();
                SetStatus("Escuchando… di «abrir Spotify», «bloquear», «apagar» o «reiniciar»");
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                Flash("No pude usar el micrófono: " + ex.Message);
            }
        }

        async void OnHeard(VoiceCommand command, string heard, float confidence)
        {
            bool isPower = command != null && (command.Action == "apagar" || command.Action == "reiniciar");

            // Durante la cuenta regresiva solo vale cancelar.
            if (power != null)
            {
                if (command != null && command.Action == "cancelar" && confidence >= 0.3f) CancelPower("Cancelado");
                else ListenForCancel();
                return;
            }
            if (command == null || confidence < (isPower ? 0.7f : 0.5f))
            {
                Flash(heard.Length == 0 ? "No escuché nada" : "No te entendí bien, inténtalo otra vez");
                return;
            }

            bool needsPower = isPower || command.Action == "bloquear";
            if ((needsPower && !settings.AllowPower) || (command.Action == "abrir" && !settings.AllowApps))
            {
                Flash("No tengo permiso para eso: clic derecho > Permisos");
                return;
            }

            try
            {
                float level;
                bool muted;
                switch (command.Action)
                {
                    case "apagar":
                    case "reiniciar":
                        StartCountdown(command.Action);
                        break;
                    case "bloquear":
                        Flash("Bloqueando");
                        Native.LockWorkStation();
                        break;
                    case "abrir":
                        Flash("Abriendo " + command.App.Name);
                        Apps.Open(command.App);
                        break;
                    case "masVolumen":
                    case "menosVolumen":
                        SystemVolume.Get(out level, out muted);
                        SystemVolume.Set(level + (command.Action == "masVolumen" ? 0.1f : -0.1f));
                        UpdateVolume();
                        Flash("Volumen ajustado");
                        break;
                    case "silencio":
                        SystemVolume.ToggleMute();
                        UpdateVolume();
                        Flash("Listo");
                        break;
                    case "masBrillo":
                    case "menosBrillo":
                        int current = await Task.Run(() => Brightness.Get());
                        if (current < 0) { Flash("Esta pantalla no permite cambiar el brillo"); break; }
                        Brightness.Set(current + (command.Action == "masBrillo" ? 15 : -15));
                        Flash("Brillo ajustado");
                        await Task.Delay(500);
                        ReadBrightness();
                        break;
                    case "cancelar":
                        Flash("Cancelado");
                        break;
                    default:
                        if (session == null) { Flash("No hay nada sonando"); break; }
                        if (command.Action == "pausa") await session.TryTogglePlayPauseAsync();
                        else if (command.Action == "siguiente") await session.TrySkipNextAsync();
                        else await session.TrySkipPreviousAsync();
                        Flash("Listo");
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                Flash("No se pudo: " + ex.Message);
            }
        }

        void StartCountdown(string action)
        {
            power = action;
            secondsLeft = 10;
            confirm.Visibility = Visibility.Visible;
            statusTimer.Stop();
            SetOpen(true);
            ShowCountdown();
            countdown.Start();
            ListenForCancel();
            SetStatus("Di «cancelar» o pulsa el botón");
        }

        void ShowCountdown()
        {
            Text("ConfirmText").Text = (power == "apagar" ? "Apagando en " : "Reiniciando en ") + secondsLeft + " s";
        }

        void ListenForCancel()
        {
            try { voice.Listen(); }
            catch (Exception ex) { Log.Write(ex); }
        }

        void CancelPower(string message)
        {
            countdown.Stop();
            power = null;
            voice.Cancel();
            confirm.Visibility = Visibility.Collapsed;
            if (message != null) Flash(message);
        }

        ContextMenu BuildMenu()
        {
            var menu = new ContextMenu();
            Action<string, Func<bool>, Action<bool>> Check = (header, get, set) =>
            {
                var item = new MenuItem { Header = header, IsCheckable = true };
                menu.Opened += (_, __) => item.IsChecked = get();
                item.Click += (_, __) => { set(item.IsChecked); settings.Save(); };
                menu.Items.Add(item);
            };
            Action<string, Action> Plain = (header, action) =>
            {
                var item = new MenuItem { Header = header };
                item.Click += (_, __) => action();
                menu.Items.Add(item);
            };

            Plain("Permisos…", () =>
            {
                if (Permisos.Ask(settings, false)) ApplyPermissions();
            });
            Plain("Comando de voz (Ctrl+Alt+H)", ToggleListening);
            Plain("Abrir Spotify", LaunchSpotify);
            menu.Items.Add(new Separator());
            Check("Forma de píldora flotante", () => settings.Pill, v => { settings.Pill = v; ApplyShape(); });
            Check("Mostrar solo Spotify", () => settings.OnlySpotify, v => settings.OnlySpotify = v);
            Check("Abrir al pasar el mouse", () => settings.OpenOnHover, v => settings.OpenOnHover = v);
            Check("Ocultar en pantalla completa", () => settings.HideOnFullscreen, v => settings.HideOnFullscreen = v);
            Check("Iniciar con Windows", () => Settings.StartsWithWindows, v => Settings.StartsWithWindows = v);
            menu.Items.Add(new Separator());
            Plain("Volver al centro", () => { settings.OffsetX = 0; Place(); settings.Save(); });
            Plain("Salir", () => Application.Current.Shutdown());

            menu.Opened += (_, __) => { menuOpen = true; Native.SetForegroundWindow(handle); };
            menu.Closed += (_, __) => { menuOpen = false; if (isOpen && !island.IsMouseOver) closeTimer.Start(); };
            return menu;
        }
    }
}
