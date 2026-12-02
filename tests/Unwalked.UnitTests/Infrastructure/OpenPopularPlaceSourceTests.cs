using System.Globalization;
using System.Net;
using H3;
using H3.Model;
using NetTopologySuite.Geometries;
using Unwalked.Application.Abstractions;
using Unwalked.Domain.Geo;
using Unwalked.Infrastructure.Areas;
using Unwalked.Infrastructure.Popular;
using Unwalked.Infrastructure.Time;

namespace Unwalked.UnitTests.Infrastructure;

public class OpenPopularPlaceSourceTests
{
    private const string Sights = """
        {"results":{"bindings":[
          {"item":{"value":"http://www.wikidata.org/entity/Q167566"},"itemLabel":{"value":"Palace of Culture and Science"},"coord":{"value":"Point(21.0067 52.2319)"},"links":{"value":"51"},"type":{"value":"http://www.wikidata.org/entity/Q16560"}},
          {"item":{"value":"http://www.wikidata.org/entity/Q1051891"},"itemLabel":{"value":"Royal Castle in Warsaw"},"coord":{"value":"Point(21.0152 52.2479)"},"links":{"value":"43"},"type":{"value":"http://www.wikidata.org/entity/Q23413"},"article":{"value":"https://en.wikipedia.org/wiki/Royal_Castle,_Warsaw"}},
          {"item":{"value":"http://www.wikidata.org/entity/Q1051891"},"itemLabel":{"value":"Royal Castle in Warsaw"},"coord":{"value":"Point(21.0152 52.2479)"},"links":{"value":"43"},"type":{"value":"http://www.wikidata.org/entity/Q16560"}},
          {"item":{"value":"http://www.wikidata.org/entity/Q4242"},"itemLabel":{"value":"Q4242"},"coord":{"value":"Point(21.01 52.24)"},"links":{"value":"2"},"type":{"value":"http://www.wikidata.org/entity/Q4989906"}}
        ]}}
        """;

    private const string Town = """{"results":{"bindings":[{"item":{"value":"http://www.wikidata.org/entity/Q270"},"itemLabel":{"value":"Warsaw"},"links":{"value":"300"}}]}}""";

    private const string Osm = """
        {"elements":[
          {"type":"way","id":11,"center":{"lat":52.2479,"lon":21.0152},"tags":{"name":"Zamek Królewski","wikidata":"Q1051891","historic":"castle"}},
          {"type":"node","id":13,"lat":52.2400,"lon":21.0100,"tags":{"name":"Neon Museum","wikidata":"Q999","tourism":"museum"}},
          {"type":"node","id":14,"lat":52.2401,"lon":21.0101,"tags":{"name":"No link","historic":"memorial"}}
        ]}
        """;

    private const string Extra = """{"results":{"bindings":[{"item":{"value":"http://www.wikidata.org/entity/Q999"},"links":{"value":"7"}}]}}""";

    private static readonly GeoCoordinate Centre = GeoCoordinate.Create(52.2350, 21.0122);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [SetUp]
    public void ForgetEarlierAnswers() => OpenPopularPlaceSource.Forget();

    [Test]
    public async Task RanksWikidataSightsAndAddsOnesOnlyOpenStreetMapKnows()
    {
        var source = Source([], Answer);

        var places = (await source.NearAsync(Centre, Wait, CancellationToken.None)).Places.ToDictionary(place => place.Id);

        Assert.Multiple(() =>
        {
            Assert.That(places.Keys, Is.EquivalentTo(new[] { "Q167566", "Q1051891", "Q999" }));
            Assert.That(places["Q167566"].Articles, Is.EqualTo(51));
            Assert.That(places["Q167566"].Category, Is.EqualTo("palace"));
            Assert.That(places["Q1051891"].WikipediaUrl, Is.EqualTo("https://en.wikipedia.org/wiki/Royal_Castle,_Warsaw"));
            Assert.That(places["Q1051891"].OsmUrl, Is.EqualTo("https://www.openstreetmap.org/way/11"));
            Assert.That(places["Q167566"].OsmUrl, Does.StartWith("https://www.openstreetmap.org/?mlat=52.23190"));
            Assert.That(places["Q999"].Articles, Is.EqualTo(7));
            Assert.That(places.Values.Select(place => place.City).Distinct(), Is.EqualTo(new[] { "Warsaw" }));
        });
    }

    [Test]
    public async Task WorksWithoutOpenStreetMap()
    {
        var source = Source([], request => request.RequestUri!.Host == "overpass.test" ? null : Answer(request));

        var answer = await source.NearAsync(Centre, Wait, CancellationToken.None);

        Assert.That(answer.Places.Select(place => place.Name), Is.EqualTo(new[] { "Palace of Culture and Science", "Royal Castle in Warsaw" }));
    }

    [Test]
    public async Task AsksAgainOnlyAfterTwelveHours()
    {
        var asked = new List<Uri>();
        var clock = new Clock();
        var source = Source(asked, Answer, clock);

        await source.NearAsync(Centre, Wait, CancellationToken.None);
        var first = asked.Count;
        await source.NearAsync(GeoCoordinate.Create(52.2351, 21.0123), Wait, CancellationToken.None);
        var again = asked.Count;
        clock.Now += OpenPopularPlaceSource.Kept;
        await source.NearAsync(Centre, Wait, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(first));
            Assert.That(asked.Count, Is.EqualTo(first * 2));
        });
    }

    [Test]
    public async Task EveryoneInTheAreaGetsSightsAroundTheirOwnPosition()
    {
        var cell = H3Index.FromLatLng(LatLng.FromCoordinate(new Coordinate(Centre.Longitude, Centre.Latitude)), 7);
        var middle = AreaCell.Centre(cell);
        var corners = AreaCell.Outline(cell, new GeometryFactory()).Coordinates;
        var here = Inside(corners[0], middle);
        var there = Inside(corners[3], middle);
        var sight = string.Create(CultureInfo.InvariantCulture, $"Point({corners[0].X} {corners[0].Y})");
        var asked = new List<Uri>();
        var source = Source(asked, request => Answer(request)?.Replace("Point(21.0067 52.2319)", sight, StringComparison.Ordinal));

        var far = await source.NearAsync(there, Wait, CancellationToken.None);
        var first = asked.Count;
        var near = await source.NearAsync(here, Wait, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Has.Count.EqualTo(first));
            Assert.That(far.Places.Select(place => place.Id), Does.Not.Contain("Q167566"));
            Assert.That(near.Places.Select(place => place.Id), Does.Contain("Q167566"));
        });
    }

    private static GeoCoordinate Inside(Coordinate corner, GeoCoordinate middle) =>
        GeoCoordinate.Create(middle.Latitude + (corner.Y - middle.Latitude) * 0.9, middle.Longitude + (corner.X - middle.Longitude) * 0.9);

    [Test]
    public async Task SaysItIsStillLookingWhenTheSearchIsSlow()
    {
        var gate = new TaskCompletionSource();
        var source = new OpenPopularPlaceSource(
            new HttpClient(new Slow(gate.Task, Answer)),
            new PopularEndpoints(OverpassEndpoints.Parse("http://overpass.test/api"), new Uri("http://wikidata.test/sparql")),
            new SystemClock());

        var first = await source.NearAsync(Centre, TimeSpan.FromMilliseconds(50), CancellationToken.None);
        gate.SetResult();
        var second = await source.NearAsync(Centre, Wait, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first.Ready, Is.False);
            Assert.That(second.Ready, Is.True);
            Assert.That(second.Places, Is.Not.Empty);
        });
    }

    [Test]
    public void QueriesAskForSightsAroundThePoint()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Wikidata.SightsQuery(Centre, OpenPopularPlaceSource.SearchRadiusMetres), Does.Contain("Point(21.0122 52.235)").And.Contain("wikibase:radius \"3.7\"").And.Contain("wd:Q23413"));
            Assert.That(Wikidata.CityQuery(Centre), Does.Contain("wikibase:radius \"15\"").And.Contain("wd:Q515"));
            Assert.That(OpenPopularPlaceSource.Query(Centre), Does.Contain("around:3700,52.235,21.0122"));
            Assert.That(Wikidata.FameQuery(["Q1", "Q2"]), Does.Contain("VALUES ?item { wd:Q1 wd:Q2 }"));
        });
    }

    [Test]
    public void FailsWhenWikidataRefuses()
    {
        var source = Source([], request => request.RequestUri!.Host == "wikidata.test" ? null : Answer(request));

        Assert.ThrowsAsync<HttpRequestException>(() => source.NearAsync(Centre, Wait, CancellationToken.None));
    }

    [TestCase("radius \"15\"")]
    [TestCase("VALUES ?item")]
    public async Task WorksWhenWikidataRefusesAnExtraQuery(string refused)
    {
        var source = Source([], request => request.RequestUri!.Host == "wikidata.test" && Sent(request).Contains(refused, StringComparison.Ordinal) ? null : Answer(request));

        var answer = await source.NearAsync(Centre, Wait, CancellationToken.None);

        Assert.That(answer.Places, Has.Count.EqualTo(3));
    }

    [Test]
    public void FailsAsUnreachableWhenWikidataDoesNotAnswerJson()
    {
        var source = Source([], request => request.RequestUri!.Host == "wikidata.test" ? "<html>" : Answer(request));

        Assert.ThrowsAsync<HttpRequestException>(() => source.NearAsync(Centre, Wait, CancellationToken.None));
    }

    [Test]
    public async Task WorksWhenOverpassDoesNotAnswerJson()
    {
        var source = Source([], request => request.RequestUri!.Host == "overpass.test" ? "<html>" : Answer(request));

        var answer = await source.NearAsync(Centre, Wait, CancellationToken.None);

        Assert.That(answer.Places, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task AsksTheNextOverpassServerWhenTheFirstHangs()
    {
        var perEndpoint = OpenPopularPlaceSource.PerEndpoint;
        OpenPopularPlaceSource.PerEndpoint = TimeSpan.FromMilliseconds(200);
        try
        {
            var source = new OpenPopularPlaceSource(
                new HttpClient(new Hanging("stuck.test", Answer)),
                new PopularEndpoints(OverpassEndpoints.Parse("http://stuck.test/api,http://overpass.test/api"), new Uri("http://wikidata.test/sparql")),
                new SystemClock());

            var answer = await source.NearAsync(Centre, Wait, CancellationToken.None);

            Assert.That(answer.Places.Select(place => place.Id), Does.Contain("Q999"));
        }
        finally
        {
            OpenPopularPlaceSource.PerEndpoint = perEndpoint;
        }
    }

    private static string? Answer(HttpRequestMessage request)
    {
        if (request.RequestUri!.Host == "overpass.test")
        {
            return Osm;
        }

        var query = Sent(request);
        return query.Contains("VALUES ?item", StringComparison.Ordinal) ? Extra
            : query.Contains("radius \"15\"", StringComparison.Ordinal) ? Town
            : Sights;
    }

    private static string Sent(HttpRequestMessage request) =>
        Uri.UnescapeDataString(request.Content!.ReadAsStringAsync().Result.Replace('+', ' '));

    private static OpenPopularPlaceSource Source(List<Uri> asked, Func<HttpRequestMessage, string?> answer, IClock? clock = null) =>
        new(new HttpClient(new Scripted(asked, answer)), new PopularEndpoints(OverpassEndpoints.Parse("http://overpass.test/api"), new Uri("http://wikidata.test/sparql")), clock ?? new SystemClock());

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

        public DateTimeOffset UtcNow => Now;
    }

    private sealed class Scripted(List<Uri> asked, Func<HttpRequestMessage, string?> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (asked)
            {
                asked.Add(request.RequestUri!);
            }

            var body = answer(request);
            return Task.FromResult(body is null
                ? new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }

    private sealed class Hanging(string host, Func<HttpRequestMessage, string?> answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host == host)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer(request)!) };
        }
    }

    private sealed class Slow(Task gate, Func<HttpRequestMessage, string?> answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await gate;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer(request)!) };
        }
    }
}
