using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace IslaFlotante
{

/// Lee y controla lo que suena usando los controles multimedia de Windows.
public sealed class Media
{
    Manager manager;

    public async Task<Session> CurrentAsync(bool onlySpotify)
    {
        if (manager == null) manager = await Manager.RequestAsync();
        var all = manager.GetSessions();
        var spotify = all.FirstOrDefault(s =>
            s.SourceAppUserModelId.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0);
        if (onlySpotify) return spotify;
        // Spotify manda si está sonando; si está en pausa, gana lo que sí suene.
        var current = manager.GetCurrentSession();
        if (spotify != null && (IsPlaying(spotify) || current == null || !IsPlaying(current))) return spotify;
        return current;
    }

    public static bool IsPlaying(Session s)
    {
        var info = s.GetPlaybackInfo();
        return info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
    }

    public static async Task<BitmapImage> ArtAsync(IRandomAccessStreamReference thumbnail)
    {
        if (thumbnail == null) return null;
        using (var stream = await thumbnail.OpenReadAsync())
        using (var reader = new DataReader(stream.GetInputStreamAt(0)))
        {
            var bytes = new byte[stream.Size];
            await reader.LoadAsync((uint)bytes.Length);
            reader.ReadBytes(bytes);
            var memory = new MemoryStream(bytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 160;
            image.StreamSource = memory;
            image.EndInit();
            image.Freeze();
            return image;
        }
    }
}
}
