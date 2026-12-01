using System.Net;
using System.Net.Http.Json;

namespace Unwalked.IntegrationTests;

public class FeedbackApiTests : ApiTestBase
{
    [Test]
    public async Task Submit_StoresOnceAndCountsInStats()
    {
        var accepted = new { eventId = Guid.NewGuid(), recommendationType = "along_habitual_route", action = "accepted", category = "cafe" };
        var dismissed = new { eventId = Guid.NewGuid(), recommendationType = "along_habitual_route", action = "dismissed", category = (string?)null };

        var before = await RouteStatsAsync();
        var first = await Client.PostAsJsonAsync("/api/v1/feedback", accepted);
        var repeat = await Client.PostAsJsonAsync("/api/v1/feedback", accepted);
        await Client.PostAsJsonAsync("/api/v1/feedback", dismissed);
        var after = await RouteStatsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(repeat.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(after.Accepted - before.Accepted, Is.EqualTo(1));
            Assert.That(after.Dismissed - before.Dismissed, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Submit_CountsNoveltyLevelsInStats()
    {
        var novelty = new { distance = "high", area = "medium", recency = (string?)null, category = "low" };
        var before = await NoveltyAcceptedAsync("area", "medium");

        var response = await Client.PostAsJsonAsync("/api/v1/feedback", new { eventId = Guid.NewGuid(), recommendationType = "nearby_new_place", action = "accepted", category = "cafe", novelty });
        var after = await NoveltyAcceptedAsync("area", "medium");

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(after - before, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Submit_CountsAnsweredVisitsAndRatingsInStats()
    {
        var before = await PopularAsync();

        var confirmed = await Client.PostAsJsonAsync("/api/v1/feedback", new { eventId = Guid.NewGuid(), recommendationType = "popular_place", action = "confirmed", category = (string?)null, rating = 5 });
        await Client.PostAsJsonAsync("/api/v1/feedback", new { eventId = Guid.NewGuid(), recommendationType = "popular_place", action = "rejected", category = (string?)null });
        await Client.PostAsJsonAsync("/api/v1/feedback", new { eventId = Guid.NewGuid(), recommendationType = "popular_place", action = "opened", category = (string?)null });
        var after = await PopularAsync();

        Assert.Multiple(() =>
        {
            Assert.That(confirmed.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(after.Confirmed - before.Confirmed, Is.EqualTo(1));
            Assert.That(after.Rejected - before.Rejected, Is.EqualTo(1));
            Assert.That(after.Opened - before.Opened, Is.EqualTo(1));
            Assert.That(after.AverageRating, Is.Not.Null);
        });
    }

    [Test]
    public async Task Submit_RejectsRatingAboveFive()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/feedback", new { eventId = Guid.NewGuid(), recommendationType = "closest_place", action = "confirmed", category = (string?)null, rating = 9 });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Submit_RejectsUnknownNoveltyLevel()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/feedback", new { eventId = Guid.NewGuid(), recommendationType = "nearby_new_place", action = "accepted", novelty = new { distance = "far" } });

        var problem = await ReadJsonAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(problem["errors"]!["novelty.distance"], Is.Not.Null);
        });
    }

    [TestCase("teleport", "accepted", null, "recommendationType")]
    [TestCase("walking_route", "accepted", "not_a_category", "category")]
    public async Task Submit_RejectsUnknownValues(string type, string action, string? category, string field)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/feedback", new { eventId = Guid.NewGuid(), recommendationType = type, action, category });

        var problem = await ReadJsonAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(problem["errors"]![field], Is.Not.Null);
        });
    }

    [Test]
    public async Task Stats_RejectsInvertedRange()
    {
        var response = await Client.GetAsync("/api/v1/feedback/stats?from=2026-10-10&to=2026-10-01");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    private async Task<(long Accepted, long Dismissed)> RouteStatsAsync()
    {
        var stats = await ReadJsonAsync(await Client.GetAsync("/api/v1/feedback/stats"));
        var route = stats["types"]!.AsArray().SingleOrDefault(row => row!["recommendationType"]!.GetValue<string>() == "along_habitual_route");
        return route is null ? (0, 0) : (route["accepted"]!.GetValue<long>(), route["dismissed"]!.GetValue<long>());
    }

    private async Task<long> NoveltyAcceptedAsync(string measure, string level)
    {
        var stats = await ReadJsonAsync(await Client.GetAsync("/api/v1/feedback/stats"));
        var row = stats["novelty"]!.AsArray().Single(entry => entry!["measure"]!.GetValue<string>() == measure && entry["level"]!.GetValue<string>() == level);
        return row!["accepted"]!.GetValue<long>();
    }

    private async Task<(long Opened, long Confirmed, long Rejected, double? AverageRating)> PopularAsync()
    {
        var stats = await ReadJsonAsync(await Client.GetAsync("/api/v1/feedback/stats"));
        var row = stats["types"]!.AsArray().Single(entry => entry!["recommendationType"]!.GetValue<string>() == "popular_place")!;
        return (row["opened"]!.GetValue<long>(), row["confirmed"]!.GetValue<long>(), row["rejected"]!.GetValue<long>(), row["averageRating"]?.GetValue<double>());
    }
}
