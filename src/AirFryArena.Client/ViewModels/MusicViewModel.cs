using Miniaudio.Net;

namespace AirFryArena.Client.ViewModels;

// Один локальный плеер на окно. При смене экранов музыка продолжается.
public sealed class MusicViewModel : ViewModelBase
{
    private int _playbackId;
    private MiniaudioEngine? _engine;
    private MiniaudioSound? _sound;
    private string[] _tracks = [];
    private int _index;
    private double _volume = 30;
    private bool _playing;
    private bool _busy;
    private bool _open;
    private string? _error;

    private bool _suspended;
    public bool Suspended { get => _suspended; internal set => Set(ref _suspended, value); }
    public bool Open { get => _open; private set => Set(ref _open, value); }
    public bool HasTracks => _tracks.Length != 0;
    public bool CanPlay => HasTracks && !_busy;
    public bool CanSkip => CanPlay && _tracks.Length > 1;
    public bool Playing => _playing;
    public string PlayText => _busy ? "Загрузка…" : Playing ? "Пауза" : "Играть";
    public string Title => _error != null ? "Ошибка аудио" : HasTracks ? Path.GetFileNameWithoutExtension(_tracks[_index]) : "Нет треков";
    public string Info => _error ?? (HasTracks ? $"{Title}  ·  {_index + 1} / {_tracks.Length}" : "Добавьте MP3, WAV или FLAC в папку Music и откройте плеер заново.");
    public double Volume
    {
        get => _volume;
        set
        {
            if (Set(ref _volume, Math.Clamp(Math.Round(value), 0, 100)) && _sound != null)
                _sound.Volume = (float)(_volume / 100);
        }
    }

    public void Close() => Open = false;

    public void Toggle()
    {
        Open = !Open;
        if (Open && !_busy) Scan();
    }

    private void Scan()
    {
        try
        {
            var current = HasTracks ? _tracks[_index] : null;
            var folder = Path.Combine(AppContext.BaseDirectory, "Music");
            var files = Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
            _tracks = files.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".mp3" or ".wav" or ".flac")
                .Order(StringComparer.OrdinalIgnoreCase).ToArray();
            _index = Array.IndexOf(_tracks, current);
            if (_index < 0)
            {
                _index = 0;
                ReleaseTrack();
            }
            _error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = "Нет доступа к папке Music";
        }
        Refresh();
    }

    public Task Previous() => Switch(-1);
    public Task Next() => Switch(1);

    private Task Switch(int step)
    {
        if (!CanPlay) return Task.CompletedTask;
        _index = (_index + step + _tracks.Length) % _tracks.Length;
        ReleaseTrack();
        return PlayPause();
    }

    public async Task PlayPause()
    {
        if (!CanPlay || IsDisposed) return;
        _error = null;
        _busy = true;
        Refresh();
        try
        {
            if (_playing)
            {
                _sound!.Stop();
                _playbackId++;
                _playing = false;
                return;
            }

            if (_sound == null)
            {
                string file = _tracks[_index];
                _engine ??= await Task.Run(MiniaudioEngine.Create);
                if (IsDisposed) return;
                _sound = await Task.Run(() => _engine.CreateSound(file,
                    SoundInitFlags.Stream | SoundInitFlags.NoSpatialization));
                if (IsDisposed) return;
            }
            _sound.Volume = (float)(Volume / 100);
            _sound.Start();
            _playing = true;
            _ = WatchTrackEnd(++_playbackId);
        }
        catch (Exception ex) when (ex is MiniaudioException or IOException or InvalidOperationException
            or DllNotFoundException or BadImageFormatException or TypeInitializationException or ArgumentException)
        {
            ReleaseTrack();
            _error = "Не удалось воспроизвести трек";
        }
        finally
        {
            _busy = false;
            if (IsDisposed) ReleaseEngine();
            else Refresh();
        }
    }

    private async Task WatchTrackEnd(int id)
    {
        while (true)
        {
            await Task.Delay(250);
            if (id != _playbackId || IsDisposed || _sound == null) return;
            if (_sound.State == SoundState.Stopped)
            {
                await Next();
                return;
            }
        }
    }

    private void Refresh()
    {
        Changed(nameof(HasTracks));
        Changed(nameof(CanSkip));
        Changed(nameof(CanPlay));
        Changed(nameof(Playing));
        Changed(nameof(PlayText));
        Changed(nameof(Title));
        Changed(nameof(Info));
    }

    private void ReleaseTrack()
    {
        _playbackId++;
        _sound?.Dispose();
        _sound = null;
        _playing = false;
    }

    private void ReleaseEngine()
    {
        ReleaseTrack();
        _engine?.Dispose();
        _engine = null;
    }

    protected override void OnDisposing()
    {
        _playbackId++;
        if (!_busy) ReleaseEngine();
    }
}
