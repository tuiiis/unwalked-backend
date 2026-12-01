using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Unwalked.Domain.Geo;
using Unwalked.Infrastructure.Popular;

namespace Unwalked.UnitTests.Infrastructure;

public class TripAdvisorPlaceSourceTests
{
    private static readonly GeoCoordinate OldTown = GeoCoordinate.Create(54.6812, 25.2875);

    [Test]
    public async Task AsksForNearbyAttractionsThenTheirDetailsWithTheKeyInAHeader()
    {
        var asked = new List<HttpRequestMessage>();
        var source = Source(asked, request => request.RequestUri!.AbsolutePath.EndsWith("/nearby", StringComparison.Ordinal)
            ? """{"data":[{"location_id":"275600","name":"Gediminas Tower"}]}"""
            : """
              {"location_id":"275600","name":"Gediminas Tower","latitude":"54.6867","longitude":"25.2905","rating":"4.5","num_reviews":"4812",
               "rating_image_url":"https://static.tacdn.com/img2/ratings/traveler/4.5.svg","web_url":"https://www.tripadvisor.com/Attraction_Review-g274951-d275600",
               "address_obj":{"city":"Vilnius"},"category":{"name":"attraction"}}
              """);

        var places = await source.NearAsync(OldTown, CancellationToken.None);

        var tower = places.Single();
        Assert.Multiple(() =>
        {
            Assert.That(asked.Select(request => request.RequestUri!.PathAndQuery), Is.EqualTo(new[]
            {
                "/v1/locations/nearby?latLong=54.6812,25.2875&category=attractions&language=en",
                "/v1/locations/275600?language=en",
            }));
            Assert.That(asked.All(request => request.Headers.GetValues("X-API-Key").Single() == "secret"), Is.True);
            Assert.That(asked.Any(request => request.RequestUri!.Query.Contains("secret", StringComparison.Ordinal)), Is.False);
            Assert.That(tower, Is.EqualTo(new Unwalked.Application.Popular.PopularPlace(
                "275600", "Gediminas Tower", "attraction", 54.6867, 25.2905, 4.5, 4812,
                "https://static.tacdn.com/img2/ratings/traveler/4.5.svg", "https://www.tripadvisor.com/Attraction_Review-g274951-d275600", "Vilnius")));
        });
    }

    [Test]
    public void ReadsTheNewerFieldNamesToo()
    {
        using var answer = JsonDocument.Parse("""
            {"id":7,"name":"Užupis","coordinates":{"latitude":54.6801,"longitude":25.2971},"rating":4.0,"reviewCount":3104,
             "ratingImageUrl":"https://static.tacdn.com/4.0.svg","url":"https://www.tripadvisor.com/d7","address":{"city":"Vilnius"},"categories":[{"name":"neighbourhood"}]}
            """);

        var place = TripAdvisorPlaceSource.Parse(answer.RootElement, "7");

        Assert.Multiple(() =>
        {
            Assert.That(place!.Latitude, Is.EqualTo(54.6801));
            Assert.That(place.Reviews, Is.EqualTo(3104));
            Assert.That(place.Category, Is.EqualTo("neighbourhood"));
            Assert.That(place.WebUrl, Is.EqualTo("https://www.tripadvisor.com/d7"));
        });
    }

    [Test]
    public void SkipsPlacesWithoutCoordinates()
    {
        using var answer = JsonDocument.Parse("""{"name":"Somewhere"}""");

        Assert.That(TripAdvisorPlaceSource.Parse(answer.RootElement, "1"), Is.Null);
    }

    [Test]
    public void IsNotConfiguredWithoutAKey()
    {
        var source = new TripAdvisorPlaceSource(new HttpClient(), Options.Create(new TripAdvisorOptions { BaseUrl = "https://api.test/v1" }));

        Assert.That(source.IsConfigured, Is.False);
    }

    [Test]
    public void FailsWhenTripadvisorRefuses()
    {
        var source = Source([], _ => null);

        Assert.ThrowsAsync<HttpRequestException>(() => source.NearAsync(OldTown, CancellationToken.None));
    }

    private static TripAdvisorPlaceSource Source(List<HttpRequestMessage> asked, Func<HttpRequestMessage, string?> answer) =>
        new(new HttpClient(new Scripted(asked, answer)), Options.Create(new TripAdvisorOptions { Key = "secret", BaseUrl = "https://api.test/v1" }));

    private sealed class Scripted(List<HttpRequestMessage> asked, Func<HttpRequestMessage, string?> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            asked.Add(request);
            var body = answer(request);
            return Task.FromResult(body is null
                ? new HttpResponseMessage(HttpStatusCode.Forbidden)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}
