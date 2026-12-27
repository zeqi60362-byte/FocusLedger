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

                result.Add(Declared(segment, from, to));

                cursor = to;
            }

            if (cursor < segment.EndUtcMs)
            {
                result.Add(segment with { StartUtcMs = cursor });
            }
        }

        return result;
    }

    /// <summary>
    /// 生成本地自然日内的时间线。手记可以跨越采集空档，空档部分没有对应的应用或窗口。
    /// 在自动片段和空档之间共用一个只前进的游标，避免重叠、跨日或重复声明被重复计时。
    /// </summary>
    public static IReadOnlyList<Segment> ApplyWithGaps(
        IReadOnlyList<Segment> segments, IReadOnlyList<ManualSpan> spans,
        DateOnly date, TimeZoneInfo? timeZone = null)
    {
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(spans);

        var (start, end) = DailyAggregator.DayRangeUtc(date, timeZone ?? TimeZoneInfo.Local);
        var manual = spans.Where(s => s.StartUtcMs < end && s.EndUtcMs > start && s.StartUtcMs < s.EndUtcMs)
            .OrderBy(s => s.StartUtcMs).ToArray();
        var result = new List<Segment>(segments.Count + manual.Length);
        long cursor = start;
        int index = 0;

        // 每次处理一个自动片段或它前面的空档。手记若跨过分界点，留到下一段继续处理。
        void AppendUntil(long limit, Segment? source)
        {
            while (index < manual.Length && manual[index].StartUtcMs < limit)
            {
                var span = manual[index];
                if (span.EndUtcMs <= cursor)
                {
                    index++;
                    continue;
                }

                long from = Math.Max(cursor, span.StartUtcMs);
                if (source is not null && cursor < from)
                {
                    result.Add(source with { StartUtcMs = cursor, EndUtcMs = from });
                }

                cursor = Math.Min(limit, span.EndUtcMs);
                result.Add(Declared(source, from, cursor));
                if (cursor == limit)
                {
                    return;
                }

                index++;
            }

            if (source is not null && cursor < limit)
            {
                result.Add(source with { StartUtcMs = cursor, EndUtcMs = limit });
            }

            cursor = limit;
        }

        foreach (var segment in segments.OrderBy(s => s.StartUtcMs))
        {
            if (segment.StartUtcMs >= end)
            {
                break;
            }

            if (segment.EndUtcMs <= cursor || segment.EndUtcMs <= segment.StartUtcMs)
            {
                continue;
            }

            if (cursor < segment.StartUtcMs)
            {
                AppendUntil(segment.StartUtcMs, null);
            }

            AppendUntil(Math.Min(end, segment.EndUtcMs), segment);
        }

        if (cursor < end)
        {
            AppendUntil(end, null);
        }

        return result;
    }

    private static Segment Declared(Segment? source, long from, long to) =>
        new(from, to, source?.App ?? string.Empty, source?.Title ?? string.Empty,
            source?.AppClass ?? AppClass.Other, ActivityState.ActiveFocus, 1.0, 0.95, 1.0, RuleId);

}
