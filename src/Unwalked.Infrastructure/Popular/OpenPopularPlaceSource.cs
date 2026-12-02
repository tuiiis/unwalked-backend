using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Unwalked.Application.Abstractions;
using Unwalked.Application.Popular;
using Unwalked.Domain.Geo;
using Unwalked.Infrastructure.Areas;

namespace Unwalked.Infrastructure.Popular;

public sealed class OpenPopularPlaceSource(HttpClient http, PopularEndpoints endpoints, IClock clock) : IPopularPlaceSource
{
    public const int RadiusMetres = 2000;
    public const int SearchRadiusMetres = 3700;
    private const int AreaResolution = 7;
    public static readonly TimeSpan Kept = TimeSpan.FromHours(12);
    public static TimeSpan PerEndpoint { get; set; } = TimeSpan.FromSeconds(8);

    private static readonly ConcurrentDictionary<ulong, (DateTimeOffset At, IReadOnlyList<PopularPlace> Places)> Recent = new();
    private static readonly ConcurrentDictionary<ulong, Task<IReadOnlyList<PopularPlace>>> Running = new();

    private static readonly (string Key, string Values)[] Kinds =
    [
        ("tourism", "attraction|museum|gallery|viewpoint|zoo|artwork|theme_park"),
        ("historic", "castle|monument|memorial|building|church|city_gate|palace|ruins|fort|manor|tower"),
        ("leisure", "park|garden|stadium"),
        ("amenity", "place_of_worship|theatre|arts_centre|library|fountain|concert_hall|university"),
        ("place", "square"),
        ("man_made", "tower|lighthouse|bridge"),
    ];

    public async Task<PopularAnswer> NearAsync(GeoCoordinate centre, TimeSpan wait, CancellationToken cancellationToken)
    {
        var cell = H3Cell.IndexFor(centre, AreaResolution);
        var area = (ulong)cell;
        if (Recent.TryGetValue(area, out var kept) && clock.UtcNow - kept.At < Kept)
        {
            return new PopularAnswer(true, Within(kept.Places, centre));
        }

        var search = Running.GetOrAdd(area, key => Task.Run(() => SearchAsync(key, AreaCell.Centre(cell))));
        if (await Task.WhenAny(search, Task.Delay(wait, cancellationToken)) != search)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new PopularAnswer(false, []);
        }

        return new PopularAnswer(true, Within(await search, centre));
    }

    private static List<PopularPlace> Within(IReadOnlyList<PopularPlace> places, GeoCoordinate centre) =>
        places.Where(place => centre.DistanceMetersTo(GeoCoordinate.Create(place.Latitude, place.Longitude)) <= RadiusMetres).ToList();

    private async Task<IReadOnlyList<PopularPlace>> SearchAsync(ulong area, GeoCoordinate centre)
    {
        try
        {
            var places = await FetchAsync(centre, CancellationToken.None);
            Recent[area] = (clock.UtcNow, places);
            return places;
        }
        finally
        {
            Running.TryRemove(area, out _);
        }
    }

    private async Task<IReadOnlyList<PopularPlace>> FetchAsync(GeoCoordinate centre, CancellationToken cancellationToken)
    {
        var sights = SparqlAsync(Wikidata.SightsQuery(centre, SearchRadiusMetres), cancellationToken);
        var town = OptionalAsync(SparqlAsync(Wikidata.CityQuery(centre), cancellationToken), Wikidata.CityName, null);
        var osm = OptionalAsync(OverpassAsync(Query(centre), cancellationToken), Features, []);
        using var found = await sights;
        var city = await town;
        var features = await osm;
        var fromWikidata = Wikidata.Sights(found);
        var missing = features.Select(feature => feature.Wikidata).Where(id => !fromWikidata.ContainsKey(id)).Distinct().ToList();
        IReadOnlyDictionary<string, Fame> fame = new Dictionary<string, Fame>();
        if (missing.Count > 0)
        {
            fame = await OptionalAsync(SparqlAsync(Wikidata.FameQuery(missing), cancellationToken), Wikidata.Fame, fame);
        }

        return Merge(fromWikidata.Values, features, fame, city);
    }

    public static IReadOnlyList<PopularPlace> Merge(
        IEnumerable<PopularPlace> fromWikidata,
        IReadOnlyList<OsmFeature> features,
        IReadOnlyDictionary<string, Fame> fame,
        string? city)
    {
        var known = fromWikidata.Select(place => place.Id).ToHashSet();
        var onlyInOsm = Combine(features.Where(feature => !known.Contains(feature.Wikidata)).ToList(), fame);
        var osmLinks = features.DistinctBy(feature => feature.Wikidata).ToDictionary(feature => feature.Wikidata, feature => feature.OsmUrl);
        return fromWikidata
            .Select(place => place with { OsmUrl = osmLinks.GetValueOrDefault(place.Id, place.OsmUrl) })
            .Concat(onlyInOsm)
            .Select(place => place with { City = city ?? place.City })
            .ToList();
    }

    private static async Task<T> OptionalAsync<T>(Task<JsonDocument> search, Func<JsonDocument, T> read, T missing)
    {
        try
        {
            using var answer = await search;
            return read(answer);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            return missing;
        }
    }

    public static void Forget()
    {
        Recent.Clear();
        Running.Clear();
    }

    public static string Query(GeoCoordinate centre)
    {
        var around = string.Create(CultureInfo.InvariantCulture, $"around:{SearchRadiusMetres},{centre.Latitude},{centre.Longitude}");
        var parts = Kinds.Select(kind => $"nwr({around})[\"name\"][\"wikidata\"][\"{kind.Key}\"~\"^({kind.Values})$\"];");
        return $"[out:json][timeout:25];({string.Concat(parts)});out center tags;";
    }

    public static IReadOnlyList<OsmFeature> Features(JsonDocument answer) =>
        OsmElement.ReadNamed(answer)
            .Where(element => element.Tags.TryGetValue("wikidata", out var item) && Wikidata.IsItem(item))
            .Select(element => new OsmFeature(
                element.Tags["wikidata"],
                element.Name,
                OsmCategories.For(element.Tags) ?? "landmark_and_historical_building",
                element.Latitude,
                element.Longitude,
                $"https://www.openstreetmap.org/{element.Type}/{element.Id}",
                element.Tags.GetValueOrDefault("addr:city")))
            .ToList();

    private static IEnumerable<PopularPlace> Combine(IReadOnlyList<OsmFeature> features, IReadOnlyDictionary<string, Fame> fame)
    {
        var city = features.Select(feature => feature.City).OfType<string>().GroupBy(name => name).MaxBy(group => group.Count())?.Key;
        return features
            .DistinctBy(feature => feature.Wikidata)
            .Select(feature =>
            {
                var known = fame.GetValueOrDefault(feature.Wikidata, Fame.Unknown);
                return new PopularPlace(feature.Wikidata, feature.Name, feature.Category, feature.Latitude, feature.Longitude, known.Articles, known.Wikipedia, feature.OsmUrl, city);
            });
    }

    private async Task<JsonDocument> OverpassAsync(string query, CancellationToken cancellationToken)
    {
        Exception? last = null;
        foreach (var url in endpoints.Overpass.Urls)
        {
            using var content = new FormUrlEncodedContent([new KeyValuePair<string, string>("data", query)]);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(PerEndpoint);
            try
            {
                using var response = await http.PostAsync(url, content, limit.Token);
                response.EnsureSuccessStatusCode();
                return await ReadAsync(response, limit.Token);
            }
            catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                last = exception;
            }
        }

        throw new HttpRequestException("No Overpass endpoint answered.", last);
    }

    private async Task<JsonDocument> SparqlAsync(string query, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoints.Wikidata)
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("query", query)]),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/sparql-results+json"));
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await ReadAsync(response, cancellationToken);
    }

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new HttpRequestException("The answer is not JSON.", exception);
        }
    }
}
