using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FocusLedger.App.Services;

/// <summary>应用设置，持久化到 本版本独立数据目录\settings.json。</summary>
public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public bool AutoStart { get; set; }

    public bool StartPaused { get; set; } = true;
    public string MusicMode { get; set; } = "none";
    public double MusicVolume { get; set; } = 0.3;

    /// <summary>界面语言：zh / en。</summary>
    public string Language { get; set; } = "zh";

    /// <summary>组合使用场景以 + 连接。</summary>
    public string Profile { get; set; } = "general";

    /// <summary>本地背景音乐文件夹。</summary>
    public string MusicFolder { get; set; } = string.Empty;

    /// <summary>皮肤：Light / Sand / Dark / Midnight。</summary>
    public string Theme { get; set; } = "Light";

    /// <summary>自定义强调色（#RRGGBB），空表示用皮肤自带的。</summary>
    public string Accent { get; set; } = string.Empty;

    public int RetentionDays { get; set; } = 14;

    /// <summary>计划页使用的节假日地区代码，例如 HK / CN；导入 CSV 时也写到这里。</summary>
    public string HolidayRegion { get; set; } = Holidays.DefaultRegion;

    // Only a deliberate opt-in in this version may erase older history.
    // Earlier releases wrote ApplyRetentionOnStartup=true even when pruning was inactive.
    public bool RetentionEnabled { get; set; }

    /// <summary>排除列表：命中进程名的样本不落库（FR-A8）。默认排除自身，否则会记录自己在记录。</summary>
    public List<string> ExcludedApps { get; set; } = new() { "FocusTrace.exe" };

    public static string Directory =>
        Path.Combine(AppContext.BaseDirectory, "本地数据");

    public static string SettingsPath => Path.Combine(Directory, "settings.json");

    public static AppSettings Load()
    {
        AppSettings settings = new();

        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    settings = loaded;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 设置损坏时退回默认值，不阻塞启动
        }

        // 迁移：旧版本没有默认排除自身，会导致"记录自己在记录"
        if (!settings.ExcludedApps.Contains("FocusTrace.exe", StringComparer.OrdinalIgnoreCase))
        {
            settings.ExcludedApps.Add("FocusTrace.exe");
        }

        return settings;
    }

    public void Save()
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 设置写不进去不应该打断使用
        }
    }

    public bool IsExcluded(string app) =>
        ExcludedApps.Exists(e => string.Equals(e, app, StringComparison.OrdinalIgnoreCase));
}
