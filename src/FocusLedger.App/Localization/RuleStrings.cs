namespace FocusLedger.App.Localization;

public static class RuleStrings
{
    private static readonly Dictionary<string, (string Zh, string En)> Text = new(StringComparer.Ordinal)
    {
        ["Rule_Heading"] = ("添加规则", "Add a rule"),
        ["Rule_PriorityHelp"] = ("数字越小越先匹配。自定义规则优先于内置规则。", "Lower numbers match first. Your rules take precedence over built-ins."),
        ["Rule_Keyword"] = ("标题关键词", "Title contains"),
        ["Rule_App"] = ("软件名称", "Application"),
        ["Rule_KeywordExample"] = ("如「直播」或「公开课」", "e.g. livestream or lecture"),
        ["Rule_AppExample"] = ("如 Rhino.exe", "e.g. Rhino.exe"),
        ["Rule_KeywordHint"] = ("匹配所有窗口标题，可区分同一浏览器里的不同网页。", "Matches any window title, including individual web pages."),
        ["Rule_AppHint"] = ("输入软件的进程名，这条规则会匹配它的所有窗口。", "Use the executable name to match all windows of this app."),
        ["Rule_Save"] = ("保存规则", "Save rule"),
        ["Rule_Use"] = ("填入", "Use"),
        ["Rule_Recents"] = ("最近窗口", "Recent windows"),
        ["Rule_NoWindows"] = ("暂无记录，可直接在上方输入", "No recent windows. Enter a rule above."),
        ["Rule_Check"] = ("请核对匹配内容和类别，再保存规则。", "Check the text and category, then save the rule."),
        ["Rule_BuiltinHint"] = ("点击填入上方，自定义分类。", "Use this entry as a starting point for your own rule."),
        ["Rule_CategoryHint"] = ("点击分类即可修改自定义规则，或从内置规则创建副本。", "Click a category to change your own rule or copy a built-in one."),
        ["Rule_New"] = ("刚刚添加", "Just added"),
        ["Rule_Saved"] = ("已添加「{0}」，归为{1}。", "Added “{0}” as {1}."),
        ["Rule_Duplicate"] = ("已有相同的自定义规则。点击下方类别修改，或勾选启用。", "You already have this rule. Click its category to change it or tick the box to enable it."),
        ["Rule_Invalid"] = ("请输入至少两个字符的标题关键词。", "Enter at least two characters from the window title."),
        ["Rule_InvalidApp"] = ("请输入软件进程名，如 Rhino.exe，无需文件路径。", "Enter an executable name like Rhino.exe without its path."),
        ["Rule_Search"] = ("搜索软件或标题关键词", "Find an app or keyword"),
        ["Rule_Mine"] = ("仅自定义", "My rules only"),
        ["Rule_Count"] = ("{0} 条规则", "{0} rules"),
        ["Rule_One"] = ("1 条规则", "1 rule"),
        ["Rule_NoResult"] = ("没有符合条件的规则，试试其他关键词。", "No matches. Try a different search."),
        ["Rule_NoCustom"] = ("还没有自定义规则。试着在上方添加一条。", "Add your first custom rule above."),
        ["Rule_Clear"] = ("清空搜索", "Clear search"),
        ["Rule_Confirm"] = ("删除「{0}」这条规则？", "Delete the rule for “{0}”?"),
        ["Rule_Profile"] = ("身份", "Profile"),
        ["Rule_Study"] = ("学习关键词", "Study keyword"),
        ["Rule_Work"] = ("工作软件", "Work app"),
        ["Rule_Reference"] = ("文献阅读", "Reading"),
        ["Rule_Academic"] = ("学术站点", "Academic site"),
        ["Rule_Social"] = ("通讯与娱乐", "Chat and entertainment"),
        ["Rule_Leisure"] = ("娱乐站点", "Entertainment site"),
        ["Rule_Browser"] = ("浏览器", "Browser"),
        ["Rule_System"] = ("系统界面", "System"),
        ["Rule_Category"] = ("分类", "Category"),
        ["Rule_MatchType"] = ("匹配方式", "Match type")
    };

    public static bool TryGet(string key, out (string Zh, string En) value) =>
        Text.TryGetValue(key, out value);
}
