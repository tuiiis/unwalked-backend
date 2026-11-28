namespace Unwalked.Domain.Feedback;

public sealed record NoveltyLevels(NoveltyLevel? Distance, NoveltyLevel? Area, NoveltyLevel? Recency, NoveltyLevel? Category)
{
    public static NoveltyLevels None { get; } = new(null, null, null, null);
}
