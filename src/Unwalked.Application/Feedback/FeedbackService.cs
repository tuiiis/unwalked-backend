using Unwalked.Application.Abstractions;
using Unwalked.Domain.Common;
using Unwalked.Domain.Feedback;
using Unwalked.Domain.Places;

namespace Unwalked.Application.Feedback;

public sealed record FeedbackStats(IReadOnlyList<RecommendationTypeStats> Types, IReadOnlyList<NoveltyLevelStats> Novelty);

/// <summary>
/// Accepts anonymous feedback on recommendations and summarises it for the study.
/// </summary>
public sealed class FeedbackService(IFeedbackRepository feedback, ICategoryRepository categories, IClock clock)
{
    /// <summary>
    /// Longest date range, in days, that one statistics request may cover.
    /// </summary>
    public const int MaxStatsRangeDays = 366;

    /// <summary>
    /// Validates and stores one feedback event. Returns false when the event id was already received.
    /// </summary>
    public async Task<bool> SubmitAsync(SubmitFeedbackCommand command, CancellationToken cancellationToken)
    {
        if (command.EventId == Guid.Empty)
        {
            throw new DomainValidationException("eventId", "Event id must be a non-empty UUID.");
        }

        var type = WireName.Parse<RecommendationType>("recommendationType", command.RecommendationType);
        var action = WireName.Parse<FeedbackAction>("action", command.Action);
        var categoryId = await ResolveCategoryAsync(command.Category, cancellationToken);
        var novelty = ParseNovelty(command.Novelty);
        if (command.Rating is { } rating && (action != FeedbackAction.Confirmed || rating is < 1 or > 5))
        {
            throw new DomainValidationException("rating", "Rating must be 1 to 5 and only comes with the confirmed action.");
        }

        var entry = new RecommendationFeedback
        {
            EventId = command.EventId,
            RecommendationType = type,
            Action = action,
            CategoryId = categoryId,
            NoveltyDistance = novelty.Distance,
            NoveltyArea = novelty.Area,
            NoveltyRecency = novelty.Recency,
            NoveltyCategory = novelty.Category,
            Rating = (short?)command.Rating,
            ReceivedOn = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
        };

        return await feedback.AddIfNewAsync(entry, cancellationToken);
    }

    /// <summary>
    /// Summarises feedback for the inclusive date range. Defaults to the 30 days before today.
    /// </summary>
    public async Task<FeedbackStats> GetStatsAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var end = to ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var start = from ?? end.AddDays(-30);
        if (start > end)
        {
            throw new DomainValidationException("from", "'from' must not be after 'to'.");
        }

        if (end.DayNumber - start.DayNumber > MaxStatsRangeDays)
        {
            throw new DomainValidationException("to", $"The range must not exceed {MaxStatsRangeDays} days.");
        }

        var counts = await feedback.CountAsync(start, end, cancellationToken);
        var novelty = await feedback.CountByNoveltyAsync(start, end, cancellationToken);
        return new FeedbackStats(FeedbackStatistics.Summarize(counts), FeedbackStatistics.SummarizeNovelty(novelty));
    }

    private static NoveltyLevels ParseNovelty(SubmitNovelty? novelty) => novelty is null
        ? NoveltyLevels.None
        : new NoveltyLevels(
            ParseLevel("novelty.distance", novelty.Distance),
            ParseLevel("novelty.area", novelty.Area),
            ParseLevel("novelty.recency", novelty.Recency),
            ParseLevel("novelty.category", novelty.Category));

    private static NoveltyLevel? ParseLevel(string field, string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : WireName.Parse<NoveltyLevel>(field, text);

    private async Task<int?> ResolveCategoryAsync(string? category, CancellationToken cancellationToken)
    {
        var code = CategoryCode.NormalizeOptional(category);
        if (code is null)
        {
            return null;
        }

        return await categories.FindIdByCodeAsync(code, cancellationToken)
            ?? throw new DomainValidationException("category", $"Unknown category '{code}'.");
    }
}
