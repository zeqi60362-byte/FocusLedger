using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace FocusLedger.App.Localization;

public enum AppLanguage
{
    Chinese,
    English
}

/// <summary>
/// 极简本地化：一个键 → 中英两份文案。
/// XAML 用 {loc:T Key}，运行时切换语言会刷新所有绑定。
/// </summary>
public sealed class Localization : INotifyPropertyChanged
{
    public static Localization Instance { get; } = new();

    private static readonly Dictionary<string, (string Zh, string En)> Strings = new(StringComparer.Ordinal)
    {
        ["App_Title"] = ("专注实录  ·  FocusTrace", "FocusTrace  ·  Focus tracker"),
        ["Tray_Open"] = ("打开专注实录", "Open FocusTrace"),
        ["Tray_Quit"] = ("退出", "Quit"),
        ["Tray_Exclude"] = ("排除当前应用", "Exclude current app"),
        ["Tray_Excluded"] = ("已排除 {0}，后续不再记录。", "{0} will be excluded from future records."),
        ["Today_Explain"] = ("结合前台应用与操作估算，包含手动记录。", "Estimated from app activity, including time logged manually."),
        ["Today_OffHint"] = ("开启自动记录后，可在这里回看每个时段。", "Turn on tracking to see your activity here."),
        ["Today_Intro"] = ("计时之外，看看真正专注了多久", "How much of your day was focused?"),
        ["Today_Consent"] = ("依据前台应用、窗口标题、键鼠次数、画面变化和媒体信息估算。仅存本机，不保存按键内容或截图。关窗后在托盘运行。", "Estimates focus from apps, titles, input counts, screen changes and media details. Stored locally without typed text or screenshots. Closing sends the app to the tray."),
        ["Today_TotalHint"] = ("今日总时长包含深度专注、静默专注、分心和离席。", "Total time tracked today includes deep focus, quiet focus, distractions and time away."),
        ["Today_FocusApps"] = ("专注应用", "Focus by app"),
        ["Today_OpenReport"] = ("查看复盘", "View insights"),
        ["Today_NoFocusApps"] = ("今天还没有应用专注记录", "No focused app activity yet today"),
        ["Today_Plans"] = ("今日计划", "Today’s plans"),
        ["Today_OpenCalendar"] = ("打开日历", "Open calendar"),
        ["Today_NoPlans"] = ("今天还没有安排，点击卡片添加计划", "No plans today. Open the calendar to add one."),
        ["Today_Share"] = ("专注占比", "Focus share"),
        ["Today_Distribution"] = ("时间分布", "Time breakdown"),
        ["Today_Empty"] = ("暂无活动", "No activity yet"),
        ["Today_ManualShort"] = ("纸笔学习也能计入专注", "Reading or writing on paper"),
        ["Today_Auto"] = ("自动记录", "Automatic tracking"),
        ["Theme_Sand"] = ("暖砂", "Sand"),
        ["Example_general"] = ("Word、Excel、WPS、PDF 阅读器", "Word, Excel, WPS, PDF readers"),
        ["Example_research"] = ("Zotero、Stata、RStudio", "Zotero, Stata, RStudio"),
        ["Example_design"] = ("Rhino、Photoshop、Revit", "Rhino, Photoshop, Revit"),
        ["Example_code"] = ("VS Code、PyCharm、Cursor", "VS Code, PyCharm, Cursor"),
        ["Example_writing"] = ("Obsidian、Typora、Scrivener", "Obsidian, Typora, Scrivener"),
        ["Example_admin"] = ("Outlook、Teams、Zoom", "Outlook, Teams, Zoom"),
        ["Example_custom"] = ("关闭所有内置分类，保留自己添加的规则", "Turn off built-ins and keep your own rules"),
        ["Profile_Detail"] = ("通用规则始终随专业领域启用。选择「通用」可清除领域。", "Specialties include general rules. Select General to clear your specialties."),
        ["Profile_Result"] = ("{0} 条规则生效  ·  含 {1} 条个人规则", "{0} active rules  ·  {1} personal"),
        ["Profile_History"] = ("切换会更新历史分类，保留原始记录。", "Changes reclassify past activity without changing the raw records."),
        ["Profile_Open"] = ("查看专注规则", "Review rules"),
        ["Settings_Track"] = ("使用场景", "Work profiles"),
        ["Settings_Look"] = ("外观与声音", "Theme & sound"),
        ["Settings_Other"] = ("隐私与数据", "Privacy & data"),
        ["Music_Preview"] = ("试听 15 秒", "Preview 15 s"),
        ["Music_Stop"] = ("停止试听", "Stop preview"),
        ["Music_Volume"] = ("音量", "Volume"),
        ["Music_NoFolder"] = ("选择一首曲目或一个文件夹", "Choose a track or folder"),
        ["Music_Formats"] = ("可播放 MP3、WAV、M4A、FLAC，具体取决于系统解码器。", "MP3, WAV, M4A and FLAC playback depends on your Windows codecs."),
        ["Settings_Region"] = ("地区", "Region"),
        ["ManualEntry"] = ("手动记录的专注时段", "Manually logged focus"),
        ["Music_Track"] = ("选单曲", "Track"),
        ["WhyInput"] = ("工作应用中有键鼠操作", "Active input in a work app"),
        ["WhyNeutral"] = ("在中性应用中持续操作，估计为专注", "Activity in an unclassified app suggests focus"),
        ["WhyAway"] = ("未检测到持续操作或明显的画面变化", "Little input or screen activity"),
        ["WhyMedia"] = ("检测到媒体播放和画面变化", "Media playback with screen activity"),
        ["WhyVisual"] = ("键鼠操作较少，画面持续变化", "Screen changes with little input"),
        ["WhyOff"] = ("在分心类窗口有操作或媒体播放", "Activity or playback in a distraction app"),
        ["WhyLock"] = ("电脑处于锁屏状态", "Computer was locked"),
        ["WhyFallback"] = ("根据相邻时段合并估算", "Estimated from adjacent intervals"),
        ["Latest"] = ("回到最新", "Show latest"),
        // 全局
        ["App_Name"] = ("专注实录", "FocusTrace"),
        ["App_Tagline"] = ("看清时间花在了哪里", "See where your time goes"),
        ["App_LocalOnly"] = ("记录仅保存在本机", "Stored on this device"),
        ["Status_Recording"] = ("正在自动记录", "Tracking is on"),
        ["Status_Paused"] = ("自动记录已暂停", "Tracking is off"),

        // 导航
        ["Nav_Today"] = ("今日专注", "Today"),
        ["Nav_TodayHint"] = ("", ""),
        ["Nav_Report"] = ("时间复盘", "Insights"),
        ["Nav_ReportHint"] = ("", ""),
        ["Nav_Rules"] = ("专注规则", "Focus rules"),
        ["Nav_RulesHint"] = ("", ""),
        ["Nav_Plan"] = ("我的计划", "Planner"),
        ["Nav_PlanHint"] = ("", ""),
        ["Nav_Settings"] = ("偏好设置", "Settings"),
        ["Nav_SettingsHint"] = ("", ""),

        // 状态名
        ["State_Active"] = ("深度", "Deep"),
        ["State_Silent"] = ("静默", "Silent"),
        ["State_OffTask"] = ("分心", "Distracted"),
        ["State_Away"] = ("离席", "Away"),
        ["State_ActiveFull"] = ("深度专注", "Deep focus"),
        ["State_SilentFull"] = ("静默专注", "Quiet focus"),
        ["State_OffTaskFull"] = ("分心", "Distracted"),
        ["State_AwayFull"] = ("离席", "Away"),

        // 今日
        ["Today_Title"] = ("今日专注", "Today"),
        ["Today_Pause"] = ("暂停记录", "Pause tracking"),
        ["Today_Resume"] = ("开启自动记录", "Start tracking"),
        ["ManualFocus_Badge"] = ("正在专注", "Focusing"),
        ["Today_ManualHint"] = ("读纸质书或手写时使用，结束后保存满 10 秒的时段。", "For reading on paper or handwriting. Finish to save sessions of 10 seconds or more."),
        ["Today_ManualIdle"] = ("手动记专注", "Log offline focus"),
        ["Today_ManualActive"] = ("结束手动记录  {0}", "Finish log  {0}"),
        ["Today_Effective"] = ("专注时长", "Focused time"),
        ["Today_DistractedAway"] = ("分心与离席", "Distracted & away"),
        ["Today_TotalWork"] = ("已记录", "Tracked"),
        ["Today_Breakdown"] = ("深度 {0}     静默 {1}", "Deep {0}     Silent {1}"),
        ["Today_Secondary"] = ("分心 {0}     离席 {1}", "Distracted {0}     Away {1}"),
        ["Today_Coverage"] = ("样本 {0} 条  ·  覆盖 {1}  ·  深度工作块 {2} 次{3}",
            "Samples {0}  ·  covered {1}  ·  deep blocks {2}{3}"),
        ["Today_Waiting"] = ("等待采样…", "Waiting for samples…"),
        ["Today_Timeline"] = ("活动时间轴", "Activity timeline"),
        ["Today_ZoomHour"] = ("1 小时", "1 hour"),
        ["Today_ZoomSix"] = ("6 小时", "6 hours"),
        ["Today_ZoomDay"] = ("全天", "Full day"),
        ["Today_TimelineHint"] = ("点击色块，查看当时打开的应用和窗口。", "Select a block to see the app and window title."),
        ["Today_DetailPlaceholder"] = ("切换到其他应用后，稍等片刻即可在这里查看。", "Use another app for a moment to see it here."),
        ["Today_DetailHead"] = ("{0} – {1}    {2}    {3}",
            "{0} – {1}    {2}    {3}"),
        ["Today_DetailBody"] = ("应用：{0}     标题：{1}", "App: {0}     Title: {1}"),
        ["Today_NoTitle"] = ("(无标题)", "(no title)"),

        // 意图
        ["Intent_Title"] = ("专注计时", "Focus timer"),
        ["Intent_Start"] = ("设定任务", "Set a timer"),
        ["Intent_WhatNext"] = ("接下来做什么？", "What are you working on?"),
        ["Intent_TimeProgress"] = ("已用时间 {0}%", "{0}% elapsed"),
        ["Intent_Duration"] = ("时长", "Duration"),
        ["Intent_Custom"] = ("自定义", "Custom"),
        ["Intent_Minutes"] = ("{0} 分钟", "{0} min"),
        ["Intent_Begin"] = ("开始", "Start"),
        ["Intent_Cancel"] = ("取消", "Cancel"),
        ["Intent_Running"] = ("进行中", "In progress"),
        ["Intent_Remaining"] = ("还剩 {0}", "{0} left"),
        ["Intent_TimeUp"] = ("时间到", "Time's up"),
        ["Intent_Adherence"] = ("未分心占比 {0}", "Distraction-free {0}"),
        ["Intent_End"] = ("结束", "End"),
        ["Intent_GiveUp"] = ("放弃", "Give up"),
        ["Intent_DefaultLabel"] = ("自由专注", "Focus session"),
        ["Intent_NextHint"] = ("下一次开始时，这个数字会跟着你的实际表现走。",
            "The next session will be scored the same way."),
        ["Intent_Result"] = ("{0} · {1} 分钟，未分心占比 {2} {3}{4}",
            "{0} · {1} min, {2} distraction-free {3}{4}"),
        ["Intent_OnTime"] = ("· 到时", "· on time"),
        ["Intent_Early"] = ("· 提前结束", "· ended early"),
        ["Intent_Untracked"] = ("（其中相当一部分没有采集数据，这个数字不太可信）",
            " (much of this window has no samples, so this number is unreliable)"),
        ["Intent_Abandoned"] = ("{0} · 已放弃", "{0} · abandoned"),

        // 日报
        ["Report_Title"] = ("时间复盘", "Insights"),
        ["Report_Prev"] = ("前一天", "Previous"),
        ["Report_Today"] = ("今天", "Today"),
        ["Report_Next"] = ("后一天", "Next"),
        ["Report_DistractionTitle"] = ("分心点", "Distractions"),
        ["Report_BreakdownTitle"] = ("状态构成", "Composition"),
        ["Report_CompositionTotal"] = ("总记录", "Tracked"),
        ["Report_CompositionNote"] = ("四态相加，就是当天被记录的总时长", "The four states added up = total tracked time"),
        ["Report_AppNote"] = ("同一段总时长，按软件重新切分", "The same tracked time, split by app"),
        ["Report_AppTime"] = ("软件用时", "Time by app"),
        ["Report_AppTotal"] = ("总时长", "Total"),
        ["Report_Other"] = ("其他", "Other"),
        ["Report_FlowTitle"] = ("应用流转", "App flow"),
        ["Report_FlowHint"] = ("你一天里在软件之间跳了多少次，以及最常见的几条路径。",
            "How often you jump between apps — and the most common paths."),
        ["Report_Times"] = ("{0} 次", "{0}×"),
        ["Report_MetricEffective"] = ("有效专注", "Effective"),
        ["Report_MetricTotal"] = ("总时长", "Total"),
        ["Report_Stats"] = ("统计", "Stats"),
        ["Report_Week"] = ("逐周", "Weekly"),
        ["Report_Month"] = ("逐月", "Monthly"),
        ["Report_Year"] = ("逐年", "Yearly"),
        ["Report_PeriodWeek"] = ("近 7 天", "last 7 days"),
        ["Report_PeriodMonth"] = ("近 6 个月", "last 6 months"),
        ["Report_PeriodYear"] = ("近 5 年", "last 5 years"),
        ["Report_StatsTotal"] = ("{0}合计有效 {1}", "{0}: {1} effective"),
        ["Report_Empty"] = ("这一天还没有数据。", "No data for this day."),
        ["Timeline_Empty"] = ("今天还没有数据", "No data yet today"),
        ["Report_StatLine"] = ("深度工作块 {0} 次（最长 {1} 分钟）    应用切换 {2} 次",
            "Deep blocks {0} (longest {1} min)    App switches {2}"),
        ["Report_StatDetail"] = ("深度 {0}   静默 {1}   分心 {2}",
            "Deep {0}   Silent {1}   Distracted {2}"),

        // 规则
        ["Rules_Title"] = ("专注规则", "Focus rules"),
        ["Rules_Desc"] = ("用应用名或窗口标题区分工作与分心。修改会影响以往记录的分类。", "Classify apps and window titles. Changes also apply to your history."),
        ["Rules_LastWindow"] = ("刚才在用的窗口", "Last window"),
        ["Rules_Refresh"] = ("刷新", "Refresh"),
        ["Rules_RefreshHint"] = ("重新读取最近 30 分钟出现过的窗口", "Re-read the windows seen in the last 30 minutes"),
        ["Rules_NewBadge"] = ("这条是刚建的，点一下确认", "Just created — click to confirm"),
        ["Rules_Refreshed"] = ("已刷新，最近 30 分钟有 {0} 个窗口", "Refreshed — {0} windows in the last 30 minutes"),
        ["Rules_New"] = ("新建规则", "New rule"),
        ["Rules_Match"] = ("匹配", "Match"),
        ["Rules_Source"] = ("来源", "Source"),
        ["Rules_Category"] = ("类别", "Category"),
        ["Rules_Priority"] = ("优先级", "Priority"),
        ["Rules_Enabled"] = ("启用", "On"),
        ["Rules_Delete"] = ("删除", "Delete"),
        ["Rules_Builtin"] = ("内置", "Built-in"),
        ["Rules_Custom"] = ("自定义", "Custom"),
        ["Rules_Process"] = ("进程  {0}", "Process  {0}"),
        ["Rules_Contains"] = ("标题含  {0}", "Title contains  {0}"),
        ["Rules_Regex"] = ("正则  {0}", "Regex  {0}"),
        ["Rules_CycleHint"] = ("点击循环切换：任务 → 中性 → 分心", "Click to cycle: work → neutral → distraction"),
        ["Rules_NoSample"] = ("还没采到当前应用，等几秒再试。", "No sample yet — wait a few seconds."),
        ["Rules_Exists"] = ("已经有一条针对 {0} 的自定义规则了，直接改它的类别即可。",
            "A custom rule for {0} already exists — just change its category."),
        ["Rules_Created"] = ("已为 {0} 新建规则：任务（优先级 5，高于所有内置规则）。",
            "Created a rule for {0}: work (priority 5, above all built-in rules)."),
        ["Rules_BuiltinReadonly"] = ("内置规则不能直接改类别。点「用当前窗口新建规则」，新规则的优先级更高，会盖过内置规则。",
            "Built-in rules can't be edited. Create a new rule instead — it gets higher priority and overrides them."),
        ["Rules_CategoryChanged"] = ("{0} → {1}", "{0} → {1}"),
        ["Rules_Deleted"] = ("已删除规则：{0}", "Deleted rule: {0}"),
        ["Rules_Toggled"] = ("{0}：{1}", "{0}: {1}"),
        ["Rules_On"] = ("已启用", "enabled"),
        ["Rules_Off"] = ("已停用", "disabled"),
        ["Cat_Task"] = ("任务", "Work"),
        ["Cat_Neutral"] = ("中性", "Neutral"),
        ["Cat_Distraction"] = ("分心", "Distraction"),

        // 设置
        ["Settings_Title"] = ("偏好设置", "Settings"),
        ["Settings_Desc"] = ("所有设置在本地生效，不会上传任何内容。", "Everything is applied locally. Nothing is uploaded."),
        ["Settings_Startup"] = ("启动", "Startup"),
        ["Settings_AutoStart"] = ("登录 Windows 时启动专注实录", "Start FocusTrace when I sign in"),
        ["Settings_Retention"] = ("数据保留", "Data retention"),
        ["Settings_RetentionDesc"] = ("默认保留全部记录。开启清理后，下次启动将永久删除超期自动记录，历史统计也会改变。手动记录和计划保留。",
            "All history is kept by default. Enabling cleanup permanently removes older tracked activity at the next launch. Reports change. Manual logs and plans are kept."),
        ["Settings_Prune"] = ("启动时自动清理，仅保留最近的自动记录", "Remove older tracked activity at startup"),
        ["Settings_AutoStartError"] = ("无法更新 Windows 启动项，请检查当前用户的权限。", "Could not update the Windows login item."),
        ["Settings_Days"] = ("天", "days"),
        ["Settings_Exclude"] = ("排除列表", "Excluded apps"),
        ["Settings_ExcludeDesc"] = ("命中的进程不会被记录，例如密码管理器、私人聊天工具。",
            "Matching processes are never recorded — e.g. password managers, private chats."),
        ["Settings_Add"] = ("添加", "Add"),
        ["Settings_Remove"] = ("移除", "Remove"),
        ["Settings_Data"] = ("数据", "Data"),
        ["Settings_Import"] = ("导入计时器 CSV", "Import timer CSV"),
        ["Settings_Export"] = ("导出今日 CSV", "Export today's CSV"),
        ["Settings_DeleteAll"] = ("清除自动记录", "Clear tracked activity"),
        ["Settings_DeleteConfirm"] = ("将暂停采集并清除本版本的自动记录和标注。保留手动专注、计划和设置。\n\n确定继续吗？",
            "This pauses tracking and permanently deletes tracked activity and annotations. Manual logs, plans and settings will be kept.\n\nContinue?"),
        ["Settings_Deleted"] = ("已清除自动记录。", "Tracked activity cleared."),
        ["Settings_Exported"] = ("已导出到 {0}", "Exported to {0}"),
        ["Settings_ExportEmpty"] = ("今天还没有数据可以导出。", "Nothing to export yet today."),
        ["Settings_ExportFailed"] = ("导出失败：{0}", "Export failed: {0}"),
        ["Settings_ExcludedUpdated"] = ("排除列表已更新（{0} 项）。", "Excluded apps updated ({0})."),
        ["Settings_AutoStartOn"] = ("已设置为开机自启。", "Will start with Windows."),
        ["Settings_AutoStartOff"] = ("已取消开机自启。", "No longer starts with Windows."),
        ["Settings_Imported"] = ("已导入 {0} 条计时器记录。", "Imported {0} timer records."),
        ["Settings_ImportDuplicate"] = ("这份文件已经导入过了。", "This file was already imported."),
        ["Settings_Storage"] = ("数据库：{0}\n样本总数：{1:N0} 条", "Database: {0}\nSamples: {1:N0}"),
        ["Settings_Language"] = ("语言", "Language"),
        ["Settings_LanguageDesc"] = ("切换界面语言，立即生效。", "Switch the interface language. Applies immediately."),
        ["Settings_Music"] = ("专注背景音", "Focus audio"),
        ["Settings_MusicDesc"] = ("可循环一首歌，或按文件名顺序播放整个文件夹。随计时开始，结束时自动停止。", "Loop a track or play a folder in name order. Audio starts and stops with your timer."),
        ["Settings_MusicPick"] = ("选择文件夹", "Choose folder"),
        ["Settings_MusicClear"] = ("清除", "Clear"),
        ["Settings_MusicSaved"] = ("背景音乐文件夹已更新", "Music folder updated"),
        ["Settings_Profile"] = ("你通常用电脑做什么？", "What do you work on?"),
        ["Settings_ProfileDesc"] = ("可以同时选择多个领域。所选软件会优先识别为工作，其他窗口仍结合操作判断。", "Combine fields to recognize your work apps. Other windows are assessed using your activity."),
        ["Settings_ProfileSaved"] = ("已保存。历史统计也会按新规则显示。", "Saved. Past activity will use the new rules."),
        ["Profile_general"] = ("通用", "General"),
        ["Profile_research"] = ("科研学习", "Research"),
        ["Profile_design"] = ("建筑设计", "Design & architecture"),
        ["Profile_code"] = ("编程开发", "Development"),
        ["Profile_writing"] = ("写作编辑", "Writing"),
        ["Profile_admin"] = ("办公协作", "Office"),
        ["Profile_custom"] = ("仅自定义规则", "My rules only"),
        ["Settings_Holidays"] = ("节假日", "Holidays"),
        ["Settings_HolidaysDesc"] = ("导入自己地区的节假日，格式：日期,名称（2026-01-01,元旦）", "Import your region's holidays as date,name"),
        ["Holiday_Import"] = ("导入 CSV", "Import CSV"),
        ["Holiday_Imported"] = ("已导入 {0} 条，跳过 {1} 行", "Imported {0}, skipped {1}"),
        ["Holiday_Empty"] = ("文件里没有可用的行", "No usable rows in the file"),
        ["Settings_Theme"] = ("界面主题", "Appearance"),
        ["Settings_ThemeDesc"] = ("点击预览即可切换，自动记住你的选择。", "Select a theme to apply it now and save it."),
        ["Theme_Dark"] = ("松林夜色", "Pine"),
        ["Theme_Light"] = ("清晨薄荷", "Mint"),
        ["Theme_Midnight"] = ("午夜蓝", "Midnight"),

        // 计划
        ["Plan_Title"] = ("我的计划", "Planner"),
        ["Plan_Prev"] = ("上月", "Prev"),
        ["Plan_Today"] = ("今天", "Today"),
        ["Plan_Next"] = ("下月", "Next"),
        ["Plan_WriteHere"] = ("拖拽空白处新建计划", "Drag to add a plan"),
        ["Plan_MonthTitle"] = ("{0} 年 {1} 月", "{0}-{1:D2}"),
        ["Plan_Count"] = ("{0} 项计划", "{0} plans"),
        ["Plan_Holiday"] = ("节假日：{0}", "Holiday: {0}"),
        ["Plan_HolidaySource"] = ("节假日：香港 {0} 天", "Holidays: Hong Kong, {0} days"),
        ["Plan_NoHoliday"] = ("未导入节假日", "No holidays imported"),

        // 计划编辑器
        ["Plan_EditorNew"] = ("新建计划", "New plan"),
        ["Plan_EditorEdit"] = ("编辑计划", "Edit plan"),
        ["Plan_TitleLabel"] = ("标题", "Title"),
        ["Plan_LocationLabel"] = ("地点", "Location"),
        ["Plan_UrlLabel"] = ("网址", "Link"),
        ["Plan_RemindLabel"] = ("到时提醒", "Remind me"),
        ["Plan_Presets"] = ("常用", "Quick tags"),
        ["Plan_Save"] = ("保存", "Save"),
        ["Plan_Cancel"] = ("取消", "Cancel"),
        ["Plan_Delete"] = ("删除", "Delete"),
        ["Plan_NeedTitle"] = ("先给这段时间起个标题。", "Give this block a title first."),
        ["Plan_Conflict"] = ("和「{0}」（{1}）时间重叠了，换一段时间吧。",
            "That overlaps \"{0}\" ({1}) — pick another slot."),
        ["Plan_Repeat"] = ("重复", "Repeat"),
        ["Plan_RepeatWeeks"] = ("持续", "For"),
        ["Repeat_Weeks"] = ("{0} 周", "{0} wk"),
        ["Repeat_None"] = ("不重复", "Once"),
        ["Repeat_Daily"] = ("每天", "Daily"),
        ["Repeat_Weekday"] = ("工作日", "Weekdays"),
        ["Repeat_Weekend"] = ("休息日", "Weekends"),
        ["Plan_RepeatDone"] = ("已按规律创建 {0} 项计划", "Created {0} entries"),
        ["Plan_RepeatDoneSkipped"] = ("已创建 {0} 项；{1} 天与已有计划冲突，已跳过",
            "Created {0}; skipped {1} days that clashed with existing plans"),
        ["Preset_Write"] = ("自由专注", "Focus session"),
        ["Preset_Read"] = ("阅读", "Reading"),
        ["Preset_Meeting"] = ("会议", "Meeting"),
        ["Preset_Exercise"] = ("运动", "Exercise"),
        ["Preset_Break"] = ("休息", "Break"),
        ["Preset_Chores"] = ("杂事", "Chores")
    };

    private AppLanguage _language = AppLanguage.Chinese;

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppLanguage Language => _language;

    public bool IsEnglish => _language == AppLanguage.English;

    public CultureInfo Culture => _language == AppLanguage.Chinese
        ? new CultureInfo("zh-CN")
        : new CultureInfo("en-US");

    /// <summary>绑定源：XAML 用 [Key] 语法取值。</summary>
    public string this[string key] => Get(key);

    public string Get(string key)
    {
        if (!Strings.TryGetValue(key, out var pair) && !RuleStrings.TryGet(key, out pair))
        {
            return key;
        }

        return _language == AppLanguage.Chinese ? pair.Zh : pair.En;
    }

    public void SetLanguage(AppLanguage language)
    {
        if (_language == language)
        {
            return;
        }

        _language = language;

        // 索引器绑定统一刷新
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Culture)));
    }
}

/// <summary>C# 里取文案：T("Key") 或 T("Key", arg)。</summary>
public static class Loc
{
    public static string T(string key) => Localization.Instance.Get(key);

    public static string T(string key, params object?[] args)
    {
        string format = Localization.Instance.Get(key);
        try
        {
            return string.Format(Localization.Instance.Culture, format, args);
        }
        catch (FormatException)
        {
            return format;
        }
    }
}

/// <summary>XAML 里取文案：{loc:T Key}。</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = Localization.Instance,
            Mode = BindingMode.OneWay
        };

        return binding.ProvideValue(serviceProvider);
    }
}
