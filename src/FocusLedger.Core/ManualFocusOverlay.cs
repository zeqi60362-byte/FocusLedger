namespace FocusLedger.Core;

/// <summary>用户手动声明的专注时段（手写笔记、看纸质书这类没有键鼠输入的学习）。</summary>
public sealed record ManualSpan(long StartUtcMs, long EndUtcMs);

/// <summary>
/// 把手动声明的时段盖到自动判定的分段上：落在区间内的部分一律记为深度专注，
/// 并且权重按 1.0 计——这是用户本人的声明，优先级高于任何信号推断。
/// </summary>
public static class ManualFocusOverlay
{
    public const string RuleId = "manual:user-declared";

    public static IReadOnlyList<Segment> Apply(IReadOnlyList<Segment> segments, IReadOnlyList<ManualSpan> spans)
    {
        ArgumentNullException.ThrowIfNull(segments);

        if (spans is null || spans.Count == 0 || segments.Count == 0)
        {
            return segments;
        }

        var ordered = spans
            .Where(s => s.EndUtcMs > s.StartUtcMs)
            .OrderBy(s => s.StartUtcMs)
            .ToList();

        if (ordered.Count == 0)
        {
            return segments;
        }

        var result = new List<Segment>(segments.Count + ordered.Count);

        foreach (var segment in segments)
        {
            long cursor = segment.StartUtcMs;

            foreach (var span in ordered)
            {
                if (span.EndUtcMs <= cursor || span.StartUtcMs >= segment.EndUtcMs)
                {
                    continue;
                }

                long from = Math.Max(cursor, span.StartUtcMs);
                long to = Math.Min(segment.EndUtcMs, span.EndUtcMs);
                if (to <= from)
                {
                    continue;
                }

                if (from > cursor)
                {
                    result.Add(segment with { EndUtcMs = from });
                }

                result.Add(segment with
                {
                    StartUtcMs = from,
                    EndUtcMs = to,
                    State = ActivityState.ActiveFocus,
                    Weight = 1.0,
                    WeightLow = 0.95,
                    WeightHigh = 1.0,
                    RuleId = RuleId
                });

                cursor = to;
            }

            if (cursor < segment.EndUtcMs)
            {
                result.Add(segment with { StartUtcMs = cursor });
            }
        }

        return result;
    }
}
