namespace FocusLedger.Core;

/// <summary>
/// 通用规则始终随职业组合启用，custom 则交给用户自己定义规则。
/// 这里仅组装内置规则，用户规则与停用状态由 RuleService 合并。
/// </summary>
public static class RulePacks
{
    public static readonly (string Id, string LabelZh, string LabelEn)[] All =
    {
        ("general", "通用", "General"),
        ("research", "科研 / 研究生", "Research"),
        ("design", "设计 / 建筑", "Design & Architecture"),
        ("code", "编程 / 开发", "Software"),
        ("writing", "写作 / 编辑", "Writing"),
        ("admin", "行政 / 办公", "Office & Admin")
    };

    private static readonly (string Profile, Rule Rule)[] Specialty = BuildSpecialties();
    private static readonly IReadOnlyList<Rule> General = BuildGeneral();

    /// <summary>忽略无效项，固定组合顺序。custom 独立使用，general 表示没有附加职业。</summary>
    public static string Normalize(string? profile)
    {
        var ids = (profile ?? string.Empty)
            .Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (ids.Contains("custom"))
        {
            return "custom";
        }

        string selection = string.Join('+', All
            .Where(p => p.Id != "general" && ids.Contains(p.Id))
            .Select(p => p.Id));
        return selection.Length == 0 ? "general" : selection;
    }

    public static string LabelOf(string? profile)
    {
        string key = Normalize(profile);
        if (key == "custom")
        {
            return "自定义";
        }

        string[] ids = key.Split('+');
        return string.Join(" + ", All.Where(p => ids.Contains(p.Id)).Select(p => p.LabelZh));
    }

    /// <summary>仅返回选中的职业附加规则，便于预览每个选项带来的变化。</summary>
    public static IReadOnlyList<Rule> BuildRules(string? profile) => SelectSpecialties(Normalize(profile));

    /// <summary>返回选中的完整内置规则。匹配顺序由 RuleEngine 按优先级决定。</summary>
    public static IReadOnlyList<Rule> CreateCatalog(string? profile)
    {
        string key = Normalize(profile);
        return key switch
        {
            "general" => General,
            "custom" => Array.Empty<Rule>(),
            _ => General.Concat(SelectSpecialties(key)).ToArray()
        };
    }

    private static Rule[] SelectSpecialties(string key)
    {
        string[] ids = key.Split('+');
        return Specialty.Where(s => ids.Contains(s.Profile)).Select(s => s.Rule).ToArray();
    }

    private static IReadOnlyList<Rule> BuildGeneral()
    {
        // 旧的全集也包含职业应用。移除这些重合项，才能在取消选择或停用后回到中性。
        // 保留 Word、Excel、WPS、PDF 阅读器、学习与娱乐网站等共通规则及其原始 ID。
        var specialApps = Specialty.Select(s => s.Rule.Pattern).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return BuiltinRules.All
            .Where(r => r.MatchType != RuleMatchType.Process || !specialApps.Contains(r.Pattern))
            .DistinctBy(r => (r.MatchType, r.Pattern.ToUpperInvariant()))
            .ToList().AsReadOnly();
    }

    private static (string Profile, Rule Rule)[] BuildSpecialties()
    {
        var result = new List<(string Profile, Rule Rule)>();
        // 停用状态按 ID 保存。各组分配独立号段，仅在末尾追加新条目，勿重新排序。
        void Add(string profile, int firstId, AppClass appClass, params string[] apps)
        {
            string label = "身份包·" + LabelOf(profile);
            foreach (string app in apps)
            {
                result.Add((profile, new Rule(firstId++, RuleMatchType.Process, app,
                    ContextLevel.Task, appClass, Priority: 11, Label: label)));
            }
        }

        Add("research", 901_000, AppClass.Reading,
            "zotero.exe", "endnote.exe", "mendeley.exe", "jabref.exe",
            "mendeleydesktop.exe", "mendeley reference manager.exe", "notexpress.exe");
        Add("research", 901_100, AppClass.Typing,
            "spss.exe", "statistics.exe", "stata.exe", "stata-mp.exe", "jasp.exe", "rstudio.exe",
            "matlab.exe", "origin.exe", "prism.exe", "graphpad prism.exe", "texstudio.exe",
            "texmaker.exe", "jupyter.exe", "anaconda-navigator.exe", "statamp-64.exe",
            "statase-64.exe", "statabe-64.exe", "origin64.exe", "jamovi.exe", "jupyterlab.exe");

        Add("design", 902_000, AppClass.Typing,
            "photoshop.exe", "illustrator.exe", "indesign.exe", "lightroom.exe",
            "rhino.exe", "autocad.exe", "acad.exe", "sketchup.exe", "revit.exe",
            "3dsmax.exe", "blender.exe", "cinema 4d.exe", "c4d.exe",
            "archicad.exe", "vectorworks.exe", "lumion.exe", "enscape.exe", "vray.exe",
            "arcgispro.exe", "arcmap.exe", "qgis.exe", "qgis-ltr-bin.exe", "qgis-bin.exe",
            "figma.exe", "d5render.exe", "sldworks.exe", "inkscape.exe");

        Add("code", 903_000, AppClass.Typing,
            "code.exe", "cursor.exe", "devenv.exe", "pycharm64.exe", "idea64.exe",
            "webstorm64.exe", "goland64.exe", "rider64.exe", "studio64.exe",
            "sublime_text.exe", "notepad++.exe", "windowsterminal.exe", "wt.exe",
            "docker desktop.exe", "postman.exe", "git-bash.exe", "mintty.exe",
            "powershell.exe", "pwsh.exe", "cmd.exe", "code - insiders.exe",
            "clion64.exe", "datagrip64.exe", "windsurf.exe", "zed.exe");

        Add("writing", 904_000, AppClass.Typing,
            "scrivener.exe", "typora.exe", "obsidian.exe", "notion.exe", "evernote.exe",
            "youdaonote.exe", "marktext.exe", "logseq.exe", "ia writer.exe", "joplin.exe");

        Add("admin", 905_000, AppClass.Typing,
            "outlook.exe", "olk.exe", "onenote.exe", "visio.exe", "msaccess.exe", "winproj.exe");
        Add("admin", 905_100, AppClass.Media,
            "zoom.exe", "teams.exe", "ms-teams.exe", "wemeetapp.exe", "webex.exe");

        return result.ToArray();
    }
}
