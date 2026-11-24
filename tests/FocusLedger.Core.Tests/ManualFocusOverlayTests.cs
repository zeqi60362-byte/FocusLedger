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
}
