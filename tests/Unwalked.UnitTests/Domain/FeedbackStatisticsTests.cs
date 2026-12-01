using Unwalked.Domain.Feedback;

namespace Unwalked.UnitTests.Domain;

public class FeedbackStatisticsTests
{
    [Test]
    public void Summarize_ReturnsEveryRecommendationTypeEvenWithoutFeedback()
    {
        var stats = FeedbackStatistics.Summarize([]);

        Assert.Multiple(() =>
        {
            Assert.That(stats.Select(row => row.RecommendationType), Is.EqualTo(Enum.GetValues<RecommendationType>()));
            Assert.That(stats.Select(row => row.AcceptanceRate), Is.All.Null);
            Assert.That(stats.Select(row => row.VisitRate), Is.All.Null);
        });
    }

    [Test]
    public void Summarize_ComputesAcceptanceAndVisitRates()
    {
        FeedbackCount[] counts =
        [
            new(RecommendationType.NearbyNewPlace, FeedbackAction.Accepted, 2),
            new(RecommendationType.NearbyNewPlace, FeedbackAction.Accepted, 1),
            new(RecommendationType.NearbyNewPlace, FeedbackAction.Dismissed, 6),
            new(RecommendationType.NearbyNewPlace, FeedbackAction.Visited, 1),
            new(RecommendationType.WalkingRoute, FeedbackAction.Dismissed, 4),
        ];

        var stats = FeedbackStatistics.Summarize(counts).ToDictionary(row => row.RecommendationType);

        Assert.Multiple(() =>
        {
            Assert.That(stats[RecommendationType.NearbyNewPlace], Is.EqualTo(new RecommendationTypeStats(RecommendationType.NearbyNewPlace, 3, 6, 1, 0.3333, 0.3333)));
            Assert.That(stats[RecommendationType.WalkingRoute], Is.EqualTo(new RecommendationTypeStats(RecommendationType.WalkingRoute, 0, 4, 0, 0, null)));
            Assert.That(stats[RecommendationType.UnvisitedCell].AcceptanceRate, Is.Null);
        });
    }

    [Test]
    public void Summarize_ComputesConfirmationRateAndAverageRating()
    {
        FeedbackCount[] counts =
        [
            new(RecommendationType.PopularPlace, FeedbackAction.Opened, 5),
            new(RecommendationType.PopularPlace, FeedbackAction.Confirmed, 2, 5),
            new(RecommendationType.PopularPlace, FeedbackAction.Confirmed, 1, 2),
            new(RecommendationType.PopularPlace, FeedbackAction.Confirmed, 1),
            new(RecommendationType.PopularPlace, FeedbackAction.Rejected, 1),
        ];

        var popular = FeedbackStatistics.Summarize(counts).Single(row => row.RecommendationType == RecommendationType.PopularPlace);

        Assert.Multiple(() =>
        {
            Assert.That(popular.Opened, Is.EqualTo(5));
            Assert.That(popular.Confirmed, Is.EqualTo(4));
            Assert.That(popular.Rejected, Is.EqualTo(1));
            Assert.That(popular.ConfirmationRate, Is.EqualTo(0.8));
            Assert.That(popular.AverageRating, Is.EqualTo(4));
        });
    }
}
