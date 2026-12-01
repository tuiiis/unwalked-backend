using Unwalked.Application.Abstractions;
using Unwalked.Domain.Feedback;

namespace Unwalked.UnitTests.Fakes;

public sealed class InMemoryFeedbackRepository : IFeedbackRepository
{
    public List<RecommendationFeedback> Entries { get; } = [];

    public (DateOnly From, DateOnly To)? LastCountedRange { get; private set; }

    public Task<bool> AddIfNewAsync(RecommendationFeedback feedback, CancellationToken cancellationToken)
    {
        if (Entries.Any(entry => entry.EventId == feedback.EventId))
        {
            return Task.FromResult(false);
        }

        Entries.Add(feedback);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<FeedbackCount>> CountAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        LastCountedRange = (from, to);
        IReadOnlyList<FeedbackCount> counts = Entries
            .Where(entry => entry.ReceivedOn >= from && entry.ReceivedOn <= to)
            .GroupBy(entry => (entry.RecommendationType, entry.Action, entry.Rating))
            .Select(group => new FeedbackCount(group.Key.RecommendationType, group.Key.Action, group.LongCount(), group.Key.Rating))
            .ToList();
        return Task.FromResult(counts);
    }

    public Task<IReadOnlyList<NoveltyCount>> CountByNoveltyAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        IReadOnlyList<NoveltyCount> counts = Entries
            .Where(entry => entry.ReceivedOn >= from && entry.ReceivedOn <= to)
            .SelectMany(entry => Enum.GetValues<NoveltyMeasure>()
                .Select(measure => (measure, level: LevelOf(entry, measure), entry.Action)))
            .Where(row => row.level.HasValue)
            .GroupBy(row => (row.measure, level: row.level!.Value, row.Action))
            .Select(group => new NoveltyCount(group.Key.measure, group.Key.level, group.Key.Action, group.LongCount()))
            .ToList();
        return Task.FromResult(counts);
    }

    private static NoveltyLevel? LevelOf(RecommendationFeedback entry, NoveltyMeasure measure) => measure switch
    {
        NoveltyMeasure.Distance => entry.NoveltyDistance,
        NoveltyMeasure.Area => entry.NoveltyArea,
        NoveltyMeasure.Recency => entry.NoveltyRecency,
        _ => entry.NoveltyCategory,
    };
}
