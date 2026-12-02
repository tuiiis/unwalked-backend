using Microsoft.EntityFrameworkCore;
using Unwalked.Application.Abstractions;
using Unwalked.Domain.Feedback;

namespace Unwalked.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of feedback storage. A repeated event id is caught by the unique index.
/// </summary>
public sealed class FeedbackRepository(UnwalkedDbContext db) : IFeedbackRepository
{
    public Task<bool> AddIfNewAsync(RecommendationFeedback feedback, CancellationToken cancellationToken) =>
        db.TryAddAsync(feedback, PostgresErrors.IsUniqueViolation, cancellationToken);

    public async Task<IReadOnlyList<FeedbackCount>> CountAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        await InRange(from, to)
            .GroupBy(feedback => new { feedback.RecommendationType, feedback.Action, feedback.Rating })
            .Select(group => new FeedbackCount(group.Key.RecommendationType, group.Key.Action, group.LongCount(), group.Key.Rating))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<NoveltyCount>> CountByNoveltyAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var groups = await InRange(from, to)
            .GroupBy(feedback => new { feedback.NoveltyDistance, feedback.NoveltyArea, feedback.NoveltyRecency, feedback.NoveltyCategory, feedback.Action })
            .Select(group => new { group.Key, Count = group.LongCount() })
            .ToListAsync(cancellationToken);

        return groups
            .SelectMany(group => new (NoveltyMeasure Measure, NoveltyLevel? Level)[]
            {
                (NoveltyMeasure.Distance, group.Key.NoveltyDistance),
                (NoveltyMeasure.Area, group.Key.NoveltyArea),
                (NoveltyMeasure.Recency, group.Key.NoveltyRecency),
                (NoveltyMeasure.Category, group.Key.NoveltyCategory),
            }, (group, novelty) => (novelty.Measure, novelty.Level, group.Key.Action, group.Count))
            .Where(count => count.Level.HasValue)
            .Select(count => new NoveltyCount(count.Measure, count.Level!.Value, count.Action, count.Count))
            .ToList();
    }

    private IQueryable<RecommendationFeedback> InRange(DateOnly from, DateOnly to) =>
        db.Feedback.Where(feedback => feedback.ReceivedOn >= from && feedback.ReceivedOn <= to);
}
