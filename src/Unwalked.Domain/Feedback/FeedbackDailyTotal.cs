namespace Unwalked.Domain.Feedback;

/// <summary>
/// Feedback events per day, type, action and category, kept so statistics outlive the raw events.
/// </summary>
public sealed class FeedbackDailyTotal
{
    public long Id { get; set; }

    public DateOnly ReceivedOn { get; set; }

    public RecommendationType RecommendationType { get; set; }

    public FeedbackAction Action { get; set; }

    public int? CategoryId { get; set; }

    public NoveltyLevel? NoveltyDistance { get; set; }

    public NoveltyLevel? NoveltyArea { get; set; }

    public NoveltyLevel? NoveltyRecency { get; set; }

    public NoveltyLevel? NoveltyCategory { get; set; }

    public short? Rating { get; set; }

    /// <summary>
    /// Number of events in this group.
    /// </summary>
    public int EventCount { get; set; }
}
