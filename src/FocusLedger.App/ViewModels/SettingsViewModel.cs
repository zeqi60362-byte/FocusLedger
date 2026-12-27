using System.Collections.ObjectModel;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusLedger.App.Localization;
using FocusLedger.App.Services;
using FocusLedger.Core;
using FocusLedger.Storage;

namespace FocusLedger.App.ViewModels;


public sealed partial class ProfileOption(string id, string glyph) : ObservableObject
{
    public string Id { get; } = id;
    public string Label => Loc.T("Profile_" + Id);
    public string Example => Loc.T("Example_" + Id);
    public string Glyph { get; } = glyph;
    [ObservableProperty] private bool isSelected;
    public void Translate()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Example));
    }
}

public sealed partial class ThemeChoice(string id, string canvas, string panel, string accent) : ObservableObject
{
    public string Id { get; } = id;
    public string Label => Loc.T("Theme_" + Id);
    public string CanvasColor { get; } = canvas;
    public string CardColor { get; } = panel;
    public string AccentColor { get; } = accent;
    [ObservableProperty] private bool isSelected;
    public void Translate() => OnPropertyChanged(nameof(Label));
}

public sealed partial class SettingsViewModel : ObservableObject
{
    public IReadOnlyList<ProfileOption> Profiles { get; } = [
        new("general","\uE80F"), new("research","\uE82D"), new("design","\uE8D4"),
        new("code","\uE943"), new("writing","\uE70F"), new("admin","\uE821"),
        new("custom","\uE713")];
    public IReadOnlyList<ThemeChoice> Themes { get; } = [
        new("Light","#E1ECE7","#FFFFFF","#006D5D"), new("Sand","#F0E7D3","#FFFDF7","#954717"),
        new("Dark","#111D1C","#243B38","#73DBBC"), new("Midnight","#11182B","#26375C","#9EBBFF")];

    [ObservableProperty] private int section;
    [ObservableProperty] private string profile = "general";
    public string LanguageSwitch => IsEnglish ? "切换至中文" : "Switch to English";
    public string RuleSummary => Loc.T("Profile_Result",_rules.EffectiveRules.Count(r=>r.Enabled),_rules.UserRules.Count(r=>r.Enabled));
    public event EventHandler? RulesRequested;
    [RelayCommand] private void OpenRules() => RulesRequested?.Invoke(this, EventArgs.Empty);
    [RelayCommand] private void SwitchLanguage() => IsEnglish = !IsEnglish;
    partial void OnSectionChanged(int value) { if (value != 1) FocusAudio.StopPreview(); }

    private void SyncSelection()
    {
        var active = Profile.Split('+');
        foreach (var option in Profiles) option.IsSelected = active.Contains(option.Id);
        foreach (var theme in Themes) theme.IsSelected = theme.Id == CurrentTheme;
        OnPropertyChanged(nameof(RuleSummary));
    }

    [RelayCommand]
    private void SetProfile(string? id)
    {
        if (id is null || !Profiles.Any(option=>option.Id==id)) return;
        if (id is "custom" or "general") Profile = id;
        else
        {
            var active = Profile.Split('+').Where(p=>p is not ("general" or "custom")).ToHashSet();
            if (!active.Add(id)) active.Remove(id);
            Profile = RulePacks.Normalize(string.Join("+",active));
        }
        _settings.Profile = Profile;
        _settings.Save();
        _rules.SetProfile(Profile);
        SyncSelection();
        Status = Loc.T("Settings_ProfileSaved");
    }

    public IReadOnlyList<MusicOption> Sounds => FocusAudio.Options;
    public string MusicMode { get => FocusAudio.Mode; set => FocusAudio.Mode = value; }
    public double MusicVolume { get => FocusAudio.Volume; set => FocusAudio.Volume = value; }
    public string MusicFolder => string.IsNullOrEmpty(FocusAudio.Folder) ? Loc.T("Music_NoFolder") : FocusAudio.Folder;
    public string AudioStatus => FocusAudio.Status;
    public string PreviewText => Loc.T(FocusAudio.IsPreviewing ? "Music_Stop" : "Music_Preview");
    public bool CanPreview => !FocusAudio.IsSession && MusicMode != "none";
    private void SyncSound()
    {
        foreach (var prop in new[]{nameof(MusicMode),nameof(MusicVolume),nameof(MusicFolder),nameof(PreviewText),nameof(CanPreview),nameof(AudioStatus)})
            OnPropertyChanged(prop);
    }
    [RelayCommand]
    private void Preview()
    {
        if (FocusAudio.IsPreviewing) FocusAudio.StopPreview();
        else if (CanPreview) FocusAudio.Preview(MusicMode);
    }
    [RelayCommand]
    private void PickSong() => FocusAudio.ChooseTrack();
    [RelayCommand]
    private void PickMusicFolder()
    {
        var picker = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("Settings_MusicPick") };
        if (picker.ShowDialog() != true) return;
        FocusAudio.Folder = picker.FolderName;
        MusicMode = "folder";
    }
    [RelayCommand]
    private void ClearMusicFolder()
    {
        if (MusicMode == "folder") MusicMode = "none";
        FocusAudio.Folder = "";
    }

    private readonly AppSettings _settings;
    private readonly FocusLedgerStore _store;
    private readonly RecordingService _recording;
    private readonly RuleService _rules;
    private bool _initialized;

    [ObservableProperty]
    private bool startWithWindows;

    [ObservableProperty]
    private int retentionDays;

    [ObservableProperty]
    private bool retentionEnabled;

    partial void OnRetentionEnabledChanged(bool value)
    {
        if (!_initialized) return;
        _settings.RetentionEnabled = value;
        _settings.Save();
    }

    [ObservableProperty]
    private string newExclusion = string.Empty;

    [ObservableProperty]
    private string status = string.Empty;

    [ObservableProperty]
    private string storageInfo = string.Empty;

    [ObservableProperty]
    private bool isEnglish;

    [ObservableProperty]
    private string currentTheme = "Dark";

    /// <summary>节假日地区代码，导入 CSV 时写入这个地区。</summary>
    [ObservableProperty]
    private string holidayRegion = Holidays.DefaultRegion;

    /// <summary>节假日导入的结果提示。</summary>
    [ObservableProperty]
    private string holidayStatus = string.Empty;

    /// <summary>节假日数据被替换后通知计划页重新读一遍。</summary>
    public event EventHandler? HolidaysChanged;


    public event EventHandler? LanguageChanged;

    public ObservableCollection<string> Exclusions { get; } = new();

    public SettingsViewModel(AppSettings settings, FocusLedgerStore store, RecordingService recording, RuleService rules)
    {
        _settings = settings;
        _store = store;
        _recording = recording;
        _rules = rules;

        FocusAudio.TrackChanged += (_, _) => SyncSound();
        _rules.Changed += (_, _) => OnPropertyChanged(nameof(RuleSummary));
        Profile = RulePacks.Normalize(_settings.Profile);
        SyncSelection();

        StartWithWindows = AutoStart.IsEnabled();
        RetentionDays = settings.RetentionDays is > 0 and <= 36500 ? settings.RetentionDays : 14;
        RetentionEnabled = settings.RetentionEnabled;
        IsEnglish = string.Equals(settings.Language, "en", StringComparison.OrdinalIgnoreCase);
        CurrentTheme = ThemeService.Parse(settings.Theme).ToString();
        SyncSelection();
        HolidayRegion = string.IsNullOrWhiteSpace(settings.HolidayRegion)
            ? Holidays.DefaultRegion
            : settings.HolidayRegion;

        foreach (var app in settings.ExcludedApps)
        {
            Exclusions.Add(app);
        }

        RefreshStorageInfo();
        _initialized = true;
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (!_initialized)
        {
            return;
        }

        AutoStart.Set(value);
        bool enabled = AutoStart.IsEnabled();
        if (enabled != value)
        {
            _initialized = false;
            StartWithWindows = enabled;
            _initialized = true;
            Status = Loc.T("Settings_AutoStartError");
            return;
        }
        _settings.AutoStart = enabled;
        _settings.Save();
        Status = Loc.T(enabled ? "Settings_AutoStartOn" : "Settings_AutoStartOff");
    }

    partial void OnRetentionDaysChanged(int value)
    {
        if (!_initialized)
        {
            return;
        }

        if (value is < 1 or > 36500)
        {
            RetentionDays = _settings.RetentionDays;
            return;
        }

        _settings.RetentionDays = value;
        _settings.Save();
    }

    partial void OnIsEnglishChanged(bool value)
    {
        if (!_initialized)
        {
            return;
        }

        Localization.Localization.Instance.SetLanguage(value ? AppLanguage.English : AppLanguage.Chinese);
        _settings.Language = value ? "en" : "zh";
        _settings.Save();

        RefreshStorageInfo();
        foreach(var profile in Profiles) profile.Translate();
        foreach(var t in Themes) t.Translate();
        OnPropertyChanged(nameof(LanguageSwitch));
        OnPropertyChanged(nameof(RuleSummary));
        SyncSound();
        Status = HolidayStatus = "";
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void SetTheme(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        if (CurrentTheme == name) return;
        CurrentTheme = name;
        SyncSelection();
        _settings.Theme = name;
        _settings.Save();
        ThemeService.Apply(ThemeService.Parse(name), null);
    }

    [RelayCommand]
    private void AddExclusion()
    {
        string app = NewExclusion.Trim();
        if (app.Length == 0)
        {
            return;
        }

        if (!Exclusions.Any(e => string.Equals(e, app, StringComparison.OrdinalIgnoreCase)))
        {
            Exclusions.Add(app);
            PersistExclusions();
        }

        NewExclusion = string.Empty;
    }

    [RelayCommand]
    private void RemoveExclusion(string? app)
    {
        if (app is null || app.Equals("FocusTrace.exe", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (Exclusions.Remove(app))
        {
            PersistExclusions();
        }
    }

    partial void OnHolidayRegionChanged(string value)
    {
        if (!_initialized)
        {
            return;
        }

        _settings.HolidayRegion = string.IsNullOrWhiteSpace(value) ? Holidays.DefaultRegion : value.Trim();
        _settings.Save();
        HolidaysChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 导入节假日 CSV（日期,名称）。分隔符支持逗号/制表符/分号，
    /// 表头和坏行跳过；整批替换该地区已有的数据。
    /// </summary>
    [RelayCommand]
    private void ImportHolidays()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "CSV",
            Filter = "CSV / TXT|*.csv;*.txt|All files|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var parsed = HolidayCsvParser.Parse(File.ReadAllText(dialog.FileName));
            if (parsed.Days.Count == 0)
            {
                HolidayStatus = Loc.T("Holiday_Empty");
                return;
            }

            string region = string.IsNullOrWhiteSpace(HolidayRegion)
                ? Holidays.DefaultRegion
                : HolidayRegion.Trim().ToUpperInvariant();

            _store.ReplaceHolidays(region, parsed.Days);
            HolidayStatus = Loc.T("Holiday_Imported", parsed.Days.Count, parsed.Skipped);
            HolidaysChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            HolidayStatus = Loc.T("Settings_ExportFailed", ex.Message);
        }
    }

    [RelayCommand]
    private void ImportTimerCsv()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "CSV",
            Filter = "CSV / TXT|*.csv;*.txt|All files|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            string text = File.ReadAllText(dialog.FileName);
            var parsed = TimerCsvParser.Parse(text);

            if (parsed.Claims.Count == 0)
            {
                Status = parsed.Warnings.Count > 0 ? string.Join(" ", parsed.Warnings) : "—";
                return;
            }

            string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            var (_, inserted, duplicate) = _store.SaveTimerImport(Path.GetFileName(dialog.FileName), hash, parsed.Claims);

            Status = duplicate ? Loc.T("Settings_ImportDuplicate") : Loc.T("Settings_Imported", inserted);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = Loc.T("Settings_ExportFailed", ex.Message);
        }
    }

    [RelayCommand]
    private void ExportCsv()
    {
        var date = DateOnly.FromDateTime(DateTime.Now);
        var (start, end) = DailyAggregator.DayRangeUtc(date, TimeZoneInfo.Local);
        var segments = new SegmentBuilder(_rules.Current).Build(_store.LoadSamples(start, end));

        segments = ManualFocusOverlay.ApplyWithGaps(segments, _recording.ManualSpans(date), date);
        if (segments.Count == 0)
        {
            Status = Loc.T("Settings_ExportEmpty");
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine("start_local,end_local,duration_min,app,state,weight,rule");

        foreach (var segment in segments)
        {
            var from = DateTimeOffset.FromUnixTimeMilliseconds(segment.StartUtcMs).ToLocalTime();
            var to = DateTimeOffset.FromUnixTimeMilliseconds(segment.EndUtcMs).ToLocalTime();
            builder.AppendLine(
                $"{from:yyyy-MM-dd HH:mm:ss},{to:yyyy-MM-dd HH:mm:ss},{segment.DurationSeconds / 60:F1}," +
                $"{Csv(segment.App)},{segment.State},{segment.Weight:F2},{segment.RuleId}");
        }

        try
        {
            string desktop = Path.Combine(AppSettings.Directory, "导出");
            Directory.CreateDirectory(desktop);
            string path = Path.Combine(desktop, $"FocusTrace-{date:yyyyMMdd}-{DateTime.Now:HHmmssfff}.csv");
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            Status = Loc.T("Settings_Exported", path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = Loc.T("Settings_ExportFailed", ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteAllAsync()
    {
        var result = System.Windows.MessageBox.Show(
            Loc.T("Settings_DeleteConfirm"),
            Loc.T("App_Name"),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning,
            System.Windows.MessageBoxResult.No);

        if (result != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        if (_recording.IsRecording) await _recording.ToggleAsync();
        _store.DeleteAll();
        _recording.ReloadToday();
        RefreshStorageInfo();
        Status = Loc.T("Settings_Deleted");
    }

    public void RefreshStorageInfo()
    {
        long count = _store.CountSamples();
        StorageInfo = Loc.T("Settings_Storage", FocusLedgerStore.DefaultDatabasePath, count);
    }

    private void PersistExclusions()
    {
        _settings.ExcludedApps = Exclusions.ToList();
        _settings.Save();
        Status = Loc.T("Settings_ExcludedUpdated", Exclusions.Count);
    }

    private static string Csv(string value) =>
        value.Contains(',', StringComparison.Ordinal) || value.Contains('"', StringComparison.Ordinal)
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;
}