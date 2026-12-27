using System.IO;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Language = FocusLedger.App.Localization.Localization;

namespace FocusLedger.App.Services;

public sealed class MusicOption(string id) : ObservableObject
{
    public string Id { get; } = id;
    public string Label => FocusAudio.LabelFor(Id);
    internal void Refresh() => OnPropertyChanged(nameof(Label));
    public override string ToString() => Label;
}

/// <summary>
/// One playback channel shared by the focus timer and Settings. All player actions run
/// on the UI dispatcher. A cancelled folder scan can never restart a finished timer.
/// </summary>
public static class FocusAudio
{
    private enum AudioState { Off, Opening, Playing, MissingFolder, EmptyFolder, Unavailable, Failed }

    private static readonly DispatcherTimer SaveTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private static readonly DispatcherTimer PreviewTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    private static readonly DispatcherTimer OpenTimer = new() { Interval = TimeSpan.FromSeconds(10) };
    private static readonly Dictionary<string, string> BuiltIns = new();
    private static AppSettings? _settings;
    private static string _mode = "none";
    private static string _folder = string.Empty;
    private static string _source = "none";
    private static double _volume = 0.3;
    private static string[] _tracks = [];
    private static int _index;
    private static int _consecutiveFailures;
    private static AudioState _state;
    private static MediaPlayer? _media;
    private static CancellationTokenSource? _scan;

    public static MusicOption[] Options { get; private set; } = [new("none"), new("folder")];
    public static event EventHandler? TrackChanged;
    public static bool IsPreviewing { get; private set; }
    public static bool IsSession { get; private set; }
    public static bool IsPaused { get; private set; }
    public static bool CanSkip => _source == "folder" && _tracks.Length > 1;
    public static bool HasError => _state is AudioState.MissingFolder or AudioState.EmptyFolder
        or AudioState.Unavailable or AudioState.Failed;
    public static bool IsOpening => _state == AudioState.Opening;

    public static string TrackPosition => _source == "folder" && _tracks.Length > 1 ? $"{_index+1}/{_tracks.Length}   " : "";
    public static bool IsSupported(string path) => Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".wav" or ".m4a" or ".flac";
    public static void ChooseTrack()
    {
        var pick = new Microsoft.Win32.OpenFileDialog
        {
            Title = Text("选择单曲循环播放", "Choose a track to loop"),
            Filter = "Audio|*.mp3;*.m4a;*.wav;*.flac",
            Multiselect = false
        };
        if (pick.ShowDialog()!=true) return;
        Folder = pick.FileName;
        Mode = "folder";
    }

    public static string CurrentTrack => _state != AudioState.Playing ? string.Empty
        : _source == "folder" ? Path.GetFileNameWithoutExtension(_tracks[_index]) : LabelFor(_source);

    public static string Status => _state switch
    {
        AudioState.Opening => Text("加载中…", "Loading…"),
        AudioState.MissingFolder => Text("请先选择一首曲目或一个文件夹", "Choose a track or folder first"),
        AudioState.EmptyFolder => Text("此文件夹没有 MP3、WAV、M4A 或 FLAC 文件", "No MP3, WAV, M4A or FLAC files found"),
        AudioState.Unavailable => Text("音源不可用，请重新选择本机文件或文件夹", "Source unavailable. Choose a local track or folder."),
        AudioState.Failed => Text("音频无法播放，请切换声音或检查输出设备", "Cannot play audio. Try another sound or check your device."),
        _ => TrackPosition + CurrentTrack
    };

    static FocusAudio()
    {
        SaveTimer.Tick += (_, _) => SavePreferences();
        PreviewTimer.Tick += (_, _) => StopPreview();
        OpenTimer.Tick += (_, _) => SkipFailedTrack();
        Language.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            foreach (var option in Options) option.Refresh();
            Notify();
        };
    }

    public static void Initialize(AppSettings settings)
    {
        Stop();
        _settings = settings;
        _folder = settings.MusicFolder ?? string.Empty;
        _volume = ClampVolume(settings.MusicVolume);
        BuiltIns.Clear();
        foreach (string id in new[] { "tides", "light" })
        {
            foreach (string ext in new[] { ".wav", ".mp3" })
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Audio", id + ext);
                if (!File.Exists(path)) continue;
                BuiltIns.Add(id, path);
                break;
            }
        }

        Options = BuiltIns.Keys.Prepend("none").Append("folder").Select(id => new MusicOption(id)).ToArray();
        _mode = Normalize(settings.MusicMode);
        Notify();
    }

    public static string Mode
    {
        get => _mode;
        set
        {
            if (value is null) return;
            string next = Normalize(value);
            if (next == _mode) return;
            _mode = next;
            ScheduleSave();
            if (IsSession) Load(_mode, preview: false);
            else { ResetPlayer(); Notify(); }
        }
    }

    public static string Folder
    {
        get => _folder;
        set
        {
            _folder = value ?? string.Empty;
            ScheduleSave();
            if (IsSession && _mode == "folder") Load("folder", preview: false);
            else
            {
                if (_source == "folder" || HasError) ResetPlayer();
                Notify();
            }
        }
    }

    public static double Volume
    {
        get => _volume;
        set
        {
            double volume = ClampVolume(value);
            if (volume == _volume) return;
            _volume = volume;
            if (_media != null) _media.Volume = volume;
            ScheduleSave();
            Notify();
        }
    }

    private static double ClampVolume(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0.3;
    private static string Normalize(string? mode) => Options.Any(option => option.Id == mode) ? mode! : "none";
    private static string Text(string zh, string en) => Language.Instance.IsEnglish ? en : zh;
    public static string LabelFor(string mode) => mode switch
    {
        "tides" => Text("潮汐", "Tides"),
        "light" => Text("微光", "First Light"),
        "folder" => Text("本地音乐", "My music"),
        _ => Text("静音", "Off")
    };

    public static void StartSession(bool restored = false)
    {
        IsSession = true;
        if (restored)
        {
            // Restarting Windows must not start audio in the background.
            ResetPlayer();
            IsPaused = _mode != "none";
            Notify();
            return;
        }
        Load(_mode, preview: false);
    }

    public static void Preview(string mode)
    {
        if (!IsSession) Load(Normalize(mode), preview: true);
    }

    public static void StopPreview()
    {
        if (IsSession) return;
        ResetPlayer();
        Notify();
    }

    public static void Stop()
    {
        IsSession = false;
        ResetPlayer();
        if (SaveTimer.IsEnabled) SavePreferences();
        Notify();
    }

    public static void TogglePause()
    {
        if (!IsSession || _mode == "none") return;
        if (_media is null) { Load(_mode, preview: false); return; }
        if (_state != AudioState.Playing) return;
        try
        {
            if (IsPaused) _media.Play();
            else _media.Pause();
            IsPaused = !IsPaused;
            Notify();
        }
        catch (Exception) { Fail(AudioState.Failed); }
    }

    public static void Next() => MoveTrack(1);
    public static void Previous() => MoveTrack(-1);

    private static void MoveTrack(int delta)
    {
        if (_tracks.Length == 0) return;
        _index = (_index + delta + _tracks.Length) % _tracks.Length;
        IsPaused = false;
        OpenCurrent();
    }

    private static void Load(string mode, bool preview)
    {
        ResetPlayer();
        if (mode == "none") { Notify(); return; }
        _source = mode;
        IsPreviewing = preview;
        _state = AudioState.Opening;
        if (preview) PreviewTimer.Start();
        if (mode == "folder")
        {
            if (string.IsNullOrWhiteSpace(_folder)) { Fail(AudioState.MissingFolder); return; }
            if (!Path.IsPathFullyQualified(_folder) || _folder.StartsWith(@"\\", StringComparison.Ordinal))
            {
                Fail(AudioState.Unavailable);
                return;
            }
            Notify();
            _scan = new CancellationTokenSource();
            _ = LoadFolderAsync(_folder, _scan.Token);
            return;
        }

        if (!BuiltIns.TryGetValue(mode, out string? path)) { Fail(AudioState.Failed); return; }
        _tracks = [path];
        OpenCurrent();
    }

    private static async Task LoadFolderAsync(string path, CancellationToken token)
    {
        try
        {
            var files = await Task.Run(() =>
            {
                if (File.Exists(path) && IsSupported(path)) return new[]{path};
                var list = new List<string>();
                foreach (string file in Directory.EnumerateFiles(path))
                {
                    token.ThrowIfCancellationRequested();
                    if (IsSupported(file))
                        list.Add(file);
                }
                list.Sort(StringComparer.OrdinalIgnoreCase);
                return list.ToArray();
            }, token);
            if (token.IsCancellationRequested) return;
            if (files.Length == 0) { Fail(AudioState.EmptyFolder); return; }
            _tracks = files;
            OpenCurrent();
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (!token.IsCancellationRequested) Fail(AudioState.Unavailable);
        }
    }

    private static void OpenCurrent()
    {
        CloseMedia();
        _state = AudioState.Opening;
        try
        {
            var media = new MediaPlayer { Volume = _volume };
            _media = media;
            media.MediaOpened += (_, _) =>
            {
                if (media != _media) return;
                OpenTimer.Stop();
                if (!media.HasAudio || (media.NaturalDuration.HasTimeSpan && media.NaturalDuration.TimeSpan == TimeSpan.Zero))
                {
                    SkipFailedTrack();
                    return;
                }
                _state = AudioState.Playing;
                Notify();
            };
            media.MediaEnded += (_, _) =>
            {
                if (media != _media) return;
                _consecutiveFailures = 0;
                if (_tracks.Length > 1) { MoveTrack(1); return; }
                try
                {
                    media.Position = TimeSpan.Zero;
                    if (!IsPaused) media.Play();
                }
                catch (Exception) { Fail(AudioState.Failed); }
            };
            media.MediaFailed += (_, _) => { if (media == _media) SkipFailedTrack(); };
            OpenTimer.Start();
            media.Open(new Uri(_tracks[_index], UriKind.Absolute));
            media.Play();
            Notify();
        }
        catch (Exception) { SkipFailedTrack(); }
    }

    // Skip corrupt or unsupported files once per playlist, without recursive retries.
    private static void SkipFailedTrack()
    {
        CloseMedia();
        if (++_consecutiveFailures >= _tracks.Length) { Fail(AudioState.Failed); return; }
        string[] pending = _tracks;
        OpenTimer.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (ReferenceEquals(pending, _tracks) && _media == null) MoveTrack(1);
        }));
    }

    private static void Fail(AudioState error)
    {
        ResetPlayer();
        _state = error;
        Notify();
    }

    private static void ResetPlayer()
    {
        PreviewTimer.Stop();
        _scan?.Cancel();
        _scan?.Dispose();
        _scan = null;
        CloseMedia();
        IsPreviewing = false;
        IsPaused = false;
        _source = "none";
        _state = AudioState.Off;
        _tracks = [];
        _index = 0;
        _consecutiveFailures = 0;
    }

    private static void CloseMedia()
    {
        OpenTimer.Stop();
        var old = _media;
        _media = null;
        try { old?.Close(); }
        catch (Exception) { /* The output device may already be gone. */ }
    }

    private static void Notify() => TrackChanged?.Invoke(null, EventArgs.Empty);

    private static void ScheduleSave()
    {
        if (_settings == null) return;
        _settings.MusicVolume = _volume;
        _settings.MusicMode = _mode;
        _settings.MusicFolder = _folder;
        SaveTimer.Stop();
        SaveTimer.Start();
    }

    private static void SavePreferences()
    {
        SaveTimer.Stop();
        _settings?.Save();
    }
}
