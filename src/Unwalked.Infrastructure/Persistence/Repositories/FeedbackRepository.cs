using Microsoft.EntityFrameworkCore;
using Unwalked.Application.Abstractions;
using Unwalked.Domain.Feedback;

namespace Unwalked.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of feedback storage. A repeated event id is caught by the unique index.
/// </summary>
public sealed class FeedbackRepository(UnwalkedDbContext db) : IFeedbackRepository
{
    public async Task<bool> AddIfNewAsync(RecommendationFeedback feedback, CancellationToken cancellationToken)
    {
        db.Feedback.Add(feedback);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (PostgresErrors.IsUniqueViolation(exception))
        {
            db.Entry(feedback).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<IReadOnlyList<FeedbackCount>> CountAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        await db.Feedback
            .Where(feedback => feedback.ReceivedOn >= from && feedback.ReceivedOn <= to)
            .GroupBy(feedback => new { feedback.RecommendationType, feedback.Action, feedback.Rating })
            .Select(group => new FeedbackCount(group.Key.RecommendationType, group.Key.Action, group.LongCount(), group.Key.Rating))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<NoveltyCount>> CountByNoveltyAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var inRange = db.Feedback.Where(feedback => feedback.ReceivedOn >= from && feedback.ReceivedOn <= to);
        var distance = await inRange
            .Where(feedback => feedback.NoveltyDistance != null)
            .GroupBy(feedback => new { Level = feedback.NoveltyDistance!.Value, feedback.Action })
            .Select(group => new NoveltyCount(NoveltyMeasure.Distance, group.Key.Level, group.Key.Action, group.LongCount()))
            .ToListAsync(cancellationToken);
        var area = await inRange
            .Where(feedback => feedback.NoveltyArea != null)
            .GroupBy(feedback => new { Level = feedback.NoveltyArea!.Value, feedback.Action })
            .Select(group => new NoveltyCount(NoveltyMeasure.Area, group.Key.Level, group.Key.Action, group.LongCount()))
            .ToListAsync(cancellationToken);
        var recency = await inRange
            .Where(feedback => feedback.NoveltyRecency != null)
            .GroupBy(feedback => new { Level = feedback.NoveltyRecency!.Value, feedback.Action })
            .Select(group => new NoveltyCount(NoveltyMeasure.Recency, group.Key.Level, group.Key.Action, group.LongCount()))
            .ToListAsync(cancellationToken);
        var category = await inRange
            .Where(feedback => feedback.NoveltyCategory != null)
            .GroupBy(feedback => new { Level = feedback.NoveltyCategory!.Value, feedback.Action })
            .Select(group => new NoveltyCount(NoveltyMeasure.Category, group.Key.Level, group.Key.Action, group.LongCount()))
            .ToListAsync(cancellationToken);
        return [.. distance, .. area, .. recency, .. category];
    }
}
