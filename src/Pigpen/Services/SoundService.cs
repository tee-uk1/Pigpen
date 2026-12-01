using System.Media;
using System.Windows;

namespace Pigpen.Services;

/// <summary>
/// The optional "oink" on a successful grab. Off by default.
/// <c>Assets/oink.wav</c> is a 0.23 s clip trimmed from a freesound_community pig recording (via Pixabay)
/// and pitched up about 5 semitones. It plays through the normal Windows audio session, so the
/// system mute and volume mixer apply to it.
/// </summary>
public sealed class SoundService : IDisposable
{
    private static readonly Uri OinkUri = new("pack://application:,,,/Pigpen;component/Assets/oink.wav");
    private readonly Lazy<SoundPlayer?> _player = new(CreatePlayer);

    public void PlayOink()
    {
        try
        {
            _player.Value?.Play(); // asynchronous, never blocks the grab
        }
        catch (Exception)
        {
            // No audio device, or the device is busy: a missing oink is not worth an error.
        }
    }

    private static SoundPlayer? CreatePlayer()
    {
        var stream = Application.GetResourceStream(OinkUri)?.Stream;
        if (stream is null) return null;
        var player = new SoundPlayer(stream);
        player.Load();
        return player;
    }

    public void Dispose()
    {
        if (_player.IsValueCreated)
            _player.Value?.Dispose();
    }
}
