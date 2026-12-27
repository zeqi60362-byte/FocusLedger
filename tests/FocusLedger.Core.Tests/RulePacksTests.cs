using FocusLedger.Core;

namespace FocusLedger.Core.Tests;

public sealed class RulePacksTests
{
    [Theory]
    [InlineData(null, "general")]
    [InlineData("+unknown++", "general")]
    [InlineData(" CUSTOM ", "custom")]
    [InlineData("research+custom", "custom")]
    [InlineData("general+admin", "admin")]
    [InlineData(" DESIGN +unknown++research+DESIGN ", "research+design")]
    [InlineData("writing+admin+design+code+research", "research+design+code+writing+admin")]
    public void Normalize_ProducesCanonicalSelections(string? input, string expected)
    {
        Assert.Equal(expected, RulePacks.Normalize(input));
        Assert.Equal(expected, RulePacks.Normalize(expected));
    }

    [Fact]
    public void ResearchAndArchitecture_CanBeUsedTogether()
    {
        var rules = RulePacks.BuildRules("design+research");
        Assert.Contains(rules, r => r.Pattern == "rhino.exe");
        Assert.Contains(rules, r => r.Pattern == "zotero.exe" && r.AppClass == AppClass.Reading);
        Assert.DoesNotContain(rules, r => r.Pattern == "code.exe");
        Assert.Contains("科研", RulePacks.LabelOf("design+research"));
        Assert.Contains("建筑", RulePacks.LabelOf("design+research"));
    }

    [Fact]
    public void Research_DoesNotTreatWinampAsAResearchApp()
    {
        Assert.DoesNotContain(RulePacks.BuildRules("research"), r => r.Pattern == "winamp.exe");
    }

    [Fact]
    public void IndividualPacks_DoNotReuseDisabledRuleIds()
    {
        var rules = RulePacks.All.SelectMany(p => RulePacks.BuildRules(p.Id)).ToList();
        Assert.Equal(rules.Count, rules.Select(r => r.Id).Distinct().Count());
    }

    [Theory]
    [InlineData("research", "Zotero.exe")]
    [InlineData("research", "StataMP-64.exe")]
    [InlineData("design", "Rhino.exe")]
    [InlineData("design", "Photoshop.exe")]
    [InlineData("code", "Code.exe")]
    [InlineData("writing", "Obsidian.exe")]
    [InlineData("admin", "ms-teams.exe")]
    public void SpecialtyApps_AreTasksOnlyWhenSelected(string profile, string app)
    {
        Assert.Equal(ContextLevel.Neutral, new RuleEngine(RulePacks.CreateCatalog("general")).Match(app, "").Context);
        var selected = RulePacks.CreateCatalog(profile);
        Assert.Equal(ContextLevel.Task, new RuleEngine(selected).Match(app, "").Context);
        var rule = Assert.Single(selected, r => app.Equals(r.Pattern, StringComparison.OrdinalIgnoreCase));
        var disabled = new RuleEngine(selected.Select(r => r.Id == rule.Id ? r with { Enabled = false } : r));
        Assert.Equal(ContextLevel.Neutral, disabled.Match(app, "").Context);
    }

    [Theory]
    [InlineData("general")]
    [InlineData("design+research")]
    [InlineData("writing+code+admin")]
    public void CommonRules_PreserveLearningAndDistractionDetection(string profile)
    {
        var engine = new RuleEngine(RulePacks.CreateCatalog(profile));
        Assert.Equal(ContextLevel.Task, engine.Match("winword.exe", "").Context);
        Assert.Equal(ContextLevel.Task, engine.Match("excel.exe", "").Context);
        Assert.Equal(AppClass.Reading, engine.Match("acrobat.exe", "").AppClass);
        Assert.Equal(ContextLevel.Neutral, engine.Match("chrome.exe", "").Context);
        Assert.Equal(ContextLevel.Task, engine.Match("chrome.exe", "YouTube 公开课").Context);
        Assert.Equal(ContextLevel.Distraction, engine.Match("chrome.exe", "王者荣耀直播").Context);
        Assert.Equal(ContextLevel.Distraction, engine.Match("WeChat.exe", "").Context);
    }

    [Fact]
    public void Custom_UsesOnlyUserRules()
    {
        var catalog = RulePacks.CreateCatalog("custom");
        Assert.Empty(catalog);
        var own = new Rule(1, RuleMatchType.Process, "wechat.exe", ContextLevel.Task, AppClass.Other,
            Priority: 90, IsBuiltin: false);
        var engine = new RuleEngine(catalog.Append(own));
        Assert.Equal(ContextLevel.Task, engine.Match("Wechat.exe", "").Context);
        Assert.Equal(ContextLevel.Neutral, engine.Match("chrome.exe", "YouTube").Context);
    }

    [Fact]
    public void EveryCombination_HasUniqueRulesAndStableIds()
    {
        string[] ids = RulePacks.All.Where(p => p.Id != "general").Select(p => p.Id).ToArray();
        var all = RulePacks.CreateCatalog(string.Join('+', ids)).ToDictionary(r => r.Id);
        for (int mask = 0; mask < (1 << ids.Length); mask++)
        {
            string key = string.Join('+', ids.Where((_, i) => (mask & (1 << i)) != 0));
            var rules = RulePacks.CreateCatalog(key);
            Assert.Equal(rules.Count, rules.Select(r => r.Id).Distinct().Count());
            Assert.Equal(rules.Count, rules.DistinctBy(r => (r.MatchType, r.Pattern.ToUpperInvariant())).Count());
            Assert.All(rules, rule => Assert.Equal(all[rule.Id], rule));
        }
    }
}
