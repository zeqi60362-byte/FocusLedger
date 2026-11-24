using FocusLedger.Core;

namespace FocusLedger.Core.Tests;

public sealed class IntentEvaluatorTests
{
    private const long T0 = 1_700_000_000_000;

    private static Segment Seg(long startSec, long endSec, ActivityState state, double weight) =>
        new(T0 + startSec * 1000, T0 + endSec * 1000, "app", "title", AppClass.Typing,
            state, weight, weight, weight, "test");

    private static FocusIntent Intent(long minutes) =>
        new(1, T0, T0 + (long)minutes * 60_000, "写论文", IntentStatus.Running, null);

    [Fact]
    public void FullyFocusedWindow_IsFullAdherence()
    {
        var segments = new[] { Seg(0, 1500, ActivityState.ActiveFocus, 1.0) };

        var outcome = IntentEvaluator.Evaluate(Intent(25), segments);

        Assert.Equal(1500, outcome.WindowSeconds, 0);
        Assert.Equal(1.0, outcome.Adherence, 2);
    }

    [Fact]
    public void AwayWindow_StillCountsAsAdherence()
    {
        var segments = new[]
        {
            Seg(0, 750, ActivityState.ActiveFocus, 1.0),
            Seg(750, 1500, ActivityState.Away, 0)
        };

        var outcome = IntentEvaluator.Evaluate(Intent(25), segments);

        // 人离开键盘但窗口还停在正面页面：按新口径不扣分
        Assert.Equal(1.0, outcome.Adherence, 2);
        Assert.Equal(750, outcome.AwaySeconds, 0);
    }

    [Fact]
    public void SilentFocusCountsAsFullAdherence()
    {
        var segments = new[] { Seg(0, 1500, ActivityState.SilentFocus, 0.85) };

        var outcome = IntentEvaluator.Evaluate(Intent(25), segments);

        Assert.Equal(1.0, outcome.Adherence, 2);
    }

    [Fact]
    public void NoData_ShowsUntracked()
    {
        var outcome = IntentEvaluator.Evaluate(Intent(25), Array.Empty<Segment>());

        Assert.Equal(0, outcome.Adherence, 2);
        Assert.Equal(1.0, outcome.UntrackedRatio, 2);
    }

    [Fact]
    public void PartialWindowOnlyCountsElapsedTime()
    {
        var segments = new[] { Seg(0, 600, ActivityState.ActiveFocus, 1.0) };

        var outcome = IntentEvaluator.Evaluate(Intent(50), segments, T0 + 600_000);

        Assert.Equal(600, outcome.WindowSeconds, 0);
        Assert.Equal(1.0, outcome.Adherence, 2);
    }

    [Fact]
    public void SegmentsOutsideWindow_AreIgnored()
    {
        var segments = new[]
        {
            Seg(-600, 0, ActivityState.ActiveFocus, 1.0),
            Seg(1500, 1800, ActivityState.ActiveFocus, 1.0)
        };

        var outcome = IntentEvaluator.Evaluate(Intent(25), segments);

        Assert.Equal(0, outcome.EffectiveSeconds, 0);
        Assert.Equal(1.0, outcome.UntrackedRatio, 2);
    }

    [Fact]
    public void OffTaskHalfWindow_IsHalfAdherence()
    {
        var intent = Intent(25);
        Segment[] segments =
        {
            Seg(0, 750, ActivityState.ActiveFocus, 1.0),
            Seg(750, 1500, ActivityState.OffTask, 0)
        };

        var outcome = IntentEvaluator.Evaluate(intent, segments);

        // 只有切到分心应用才扣分
        Assert.Equal(0.5, outcome.Adherence, 2);
    }}
