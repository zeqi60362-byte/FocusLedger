using System;
using System.Linq;
using FocusLedger.Core;
using Xunit;

namespace FocusLedger.Core.Tests;

public class ManualFocusOverlayTests
{
    private static Segment Segment(long start, long end, ActivityState state) =>
        new(start, end, "wps.exe", "notes", AppClass.Typing, state, 0, 0, 0, "R7:away");

    [Fact]
    public void SpanOverridesStateInsideRange()
    {
        var segments = new[] { Segment(0, 60_000, ActivityState.Away) };
        var spans = new[] { new ManualSpan(10_000, 40_000) };

        var result = ManualFocusOverlay.Apply(segments, spans);

        Assert.Equal(3, result.Count);
        Assert.Equal(ActivityState.Away, result[0].State);
        Assert.Equal(ActivityState.ActiveFocus, result[1].State);
        Assert.Equal(1.0, result[1].Weight);
        Assert.Equal(10_000, result[1].StartUtcMs);
        Assert.Equal(40_000, result[1].EndUtcMs);
        Assert.Equal(ActivityState.Away, result[2].State);
        Assert.Equal(60_000, result.Sum(s => s.EndUtcMs - s.StartUtcMs));
    }

    [Fact]
    public void EmptySpansLeaveSegmentsUntouched()
    {
        var segments = new[] { Segment(0, 60_000, ActivityState.OffTask) };
        var result = ManualFocusOverlay.Apply(segments, Array.Empty<ManualSpan>());

        Assert.Single(result);
        Assert.Equal(ActivityState.OffTask, result[0].State);
    }

    [Fact]
    public void SpanOutsideSegmentsIsIgnored()
    {
        var segments = new[] { Segment(0, 60_000, ActivityState.SilentFocus) };
        var spans = new[] { new ManualSpan(120_000, 180_000) };

        var result = ManualFocusOverlay.Apply(segments, spans);

        Assert.Single(result);
        Assert.Equal(ActivityState.SilentFocus, result[0].State);
    }

    private static readonly DateOnly Epoch = new(1970, 1, 1);

    [Fact]
    public void ManualOnlyDayCountsFocusWithoutInventingAppUsage()
    {
        var spans = new[] { new ManualSpan(5_000, 100_000) };
        var result = ManualFocusOverlay.ApplyWithGaps(Array.Empty<Segment>(), spans, Epoch, TimeZoneInfo.Utc);

        var focus = Assert.Single(result);
        Assert.Equal(ManualFocusOverlay.RuleId, focus.RuleId);
        Assert.Equal(ActivityState.ActiveFocus, focus.State);
        Assert.Equal(95, focus.EffectiveSeconds);
        var summary = DailyAggregator.Aggregate(result, Epoch, TimeZoneInfo.Utc);
        Assert.Equal(95, summary.EffectiveSeconds);
        Assert.Equal(95, summary.AccountedSeconds);
        Assert.Empty(summary.AppTotals);
    }

    [Fact]
    public void ManualSpansFillOnlyDeclaredGapsAndKeepExistingAppData()
    {
        var segments = new[]
        {
            Segment(90_000, 150_000, ActivityState.Away),
            Segment(10_000, 60_000, ActivityState.OffTask)
        };
        var spans = new[] { new ManualSpan(45_000, 120_000), new ManualSpan(180_000, 200_000) };
        var result = ManualFocusOverlay.ApplyWithGaps(segments, spans, Epoch, TimeZoneInfo.Utc);
        var summary = DailyAggregator.Aggregate(result, Epoch, TimeZoneInfo.Utc);

        Assert.Equal(95, summary.ActiveSeconds);
        Assert.Equal(35, summary.OffTaskSeconds);
        Assert.Equal(30, summary.AwaySeconds);
        Assert.Equal(160, summary.AccountedSeconds);
        Assert.Equal(110, Assert.Single(summary.AppTotals).Seconds);
        Assert.Contains(result, s => s.StartUtcMs == 60_000 && s.EndUtcMs == 90_000 && s.App == "");
        Assert.DoesNotContain(result, s => s.EndUtcMs > 150_000 && s.StartUtcMs < 180_000);
    }

    [Fact]
    public void OverlappingManualAndAutomaticIntervalsAreNeverCountedTwice()
    {
        var segments = new[]
        {
            Segment(30_000, 65_000, ActivityState.Away),
            Segment(60_000, 80_000, ActivityState.OffTask)
        };
        var spans = new[]
        {
            new ManualSpan(40_000, 95_000), new ManualSpan(0, 65_000),
            new ManualSpan(10_000, 20_000), new ManualSpan(0, 65_000),
            new ManualSpan(110_000, 105_000), new ManualSpan(120_000, 120_000)
        };
        var result = ManualFocusOverlay.ApplyWithGaps(segments, spans, Epoch, TimeZoneInfo.Utc);

        Assert.Equal(95, result.Sum(s => s.EffectiveSeconds));
        Assert.Equal(95, result.Sum(s => s.DurationSeconds));
        Assert.All(result, s => Assert.True(s.EndUtcMs > s.StartUtcMs));
        Assert.All(result.Zip(result.Skip(1)), pair => Assert.Equal(pair.First.EndUtcMs, pair.Second.StartUtcMs));
    }

    [Fact]
    public void ManualAndAutomaticIntervalsAreClippedAtLocalMidnight()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("UTC+8", TimeSpan.FromHours(8), "UTC+8", "UTC+8");
        long midnight = 16 * 3_600_000L;
        var spans = new[] { new ManualSpan(midnight - 20_000, midnight + 30_000) };
        var segments = new[] { Segment(midnight - 40_000, midnight + 15_000, ActivityState.Away) };

        var before = ManualFocusOverlay.ApplyWithGaps(segments, spans, Epoch, zone);
        var after = ManualFocusOverlay.ApplyWithGaps(segments, spans, Epoch.AddDays(1), zone);

        Assert.Equal(midnight, before.Last().EndUtcMs);
        Assert.Equal(midnight, after.First().StartUtcMs);
        Assert.Equal(20, before.Sum(s => s.EffectiveSeconds));
        Assert.Equal(30, after.Sum(s => s.EffectiveSeconds));
        Assert.Equal(70, before.Concat(after).Sum(s => s.DurationSeconds));
        Assert.Empty(ManualFocusOverlay.ApplyWithGaps(segments, spans, Epoch.AddDays(2), zone));
    }
}
