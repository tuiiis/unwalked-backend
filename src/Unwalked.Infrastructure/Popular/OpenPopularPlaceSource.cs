using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using H3;
using H3.Model;
using NetTopologySuite.Geometries;
using Unwalked.Application.Abstractions;
using Unwalked.Application.Popular;
using Unwalked.Domain.Geo;
using Unwalked.Infrastructure.Areas;

namespace Unwalked.Infrastructure.Popular;

public sealed class OpenPopularPlaceSource(HttpClient http, PopularEndpoints endpoints, TimeProvider time) : IPopularPlaceSource
{
    public const int RadiusMetres = 2000;
    public const int SearchRadiusMetres = 3700;
    private const int AreaResolution = 7;
    public static readonly TimeSpan Kept = TimeSpan.FromHours(12);
    public static TimeSpan PerEndpoint { get; set; } = TimeSpan.FromSeconds(8);
    private const string Languages = "en,pl,lt,lv,et,de,fr,es,it,uk,be,ru";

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
        var cell = H3Index.FromLatLng(LatLng.FromCoordinate(new Coordinate(centre.Longitude, centre.Latitude)), AreaResolution);
        var area = (ulong)cell;
        if (Recent.TryGetValue(area, out var kept) && time.GetUtcNow() - kept.At < Kept)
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
            Recent[area] = (time.GetUtcNow(), places);
            return places;
        }
        finally
        {
            Running.TryRemove(area, out _);
        }
    }

    private async Task<IReadOnlyList<PopularPlace>> FetchAsync(GeoCoordinate centre, CancellationToken cancellationToken)
    {
        var sights = SparqlAsync(Around(centre), cancellationToken);
        var town = OptionalAsync(SparqlAsync(City(centre), cancellationToken), CityName, null);
        var osm = OptionalAsync(OverpassAsync(Query(centre), cancellationToken), Features, []);
        using var found = await sights;
        var city = await town;
        var features = await osm;
        var fromWikidata = Sights(found);
        var missing = features.Select(feature => feature.Wikidata).Where(id => !fromWikidata.ContainsKey(id)).Distinct().ToList();
        IReadOnlyDictionary<string, (int Articles, string? Wikipedia)> fame = new Dictionary<string, (int, string?)>();
        if (missing.Count > 0)
        {
            fame = await OptionalAsync(SparqlAsync(Sparql(missing), cancellationToken), Fame, fame);
        }

        return Merge(fromWikidata.Values.ToList(), features, fame, city);
    }

    public static string Around(GeoCoordinate centre) =>
        "SELECT ?item ?itemLabel ?coord ?links ?type ?article WHERE { " +
        "SERVICE wikibase:around { ?item wdt:P625 ?coord . bd:serviceParam wikibase:center \"Point(" +
        string.Create(CultureInfo.InvariantCulture, $"{centre.Longitude} {centre.Latitude}") +
        ")\"^^geo:wktLiteral ; wikibase:radius \"" + string.Create(CultureInfo.InvariantCulture, $"{SearchRadiusMetres / 1000.0}") + "\" . } " +
        "VALUES ?type { " + string.Join(' ', WikidataTypes.Sights.Keys.Select(id => "wd:" + id)) + " } " +
        "?item wdt:P31 ?type ; wikibase:sitelinks ?links . " +
        "OPTIONAL { ?article schema:about ?item ; schema:isPartOf <https://en.wikipedia.org/> . } " +
        "SERVICE wikibase:label { bd:serviceParam wikibase:language \"" + Languages + "\" . } } ORDER BY DESC(?links) LIMIT 200";

    public static string City(GeoCoordinate centre) =>
        "SELECT ?item ?itemLabel ?links WHERE { " +
        "SERVICE wikibase:around { ?item wdt:P625 ?coord . bd:serviceParam wikibase:center \"Point(" +
        string.Create(CultureInfo.InvariantCulture, $"{centre.Longitude} {centre.Latitude}") +
        ")\"^^geo:wktLiteral ; wikibase:radius \"15\" . } " +
        "VALUES ?type { " + string.Join(' ', WikidataTypes.Cities.Select(id => "wd:" + id)) + " } " +
        "?item wdt:P31 ?type ; wikibase:sitelinks ?links . " +
        "SERVICE wikibase:label { bd:serviceParam wikibase:language \"en\" . } } ORDER BY DESC(?links) LIMIT 1";

    public static IReadOnlyDictionary<string, PopularPlace> Sights(JsonDocument answer)
    {
        var places = new Dictionary<string, PopularPlace>();
        foreach (var row in answer.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray())
        {
            var id = row.GetProperty("item").GetProperty("value").GetString()!.Split('/')[^1];
            var name = row.GetProperty("itemLabel").GetProperty("value").GetString()!;
            if (places.ContainsKey(id) || IsItem(name) || !TryPoint(row.GetProperty("coord").GetProperty("value").GetString()!, out var lat, out var lon))
            {
                continue;
            }

            var type = row.GetProperty("type").GetProperty("value").GetString()!.Split('/')[^1];
            var links = int.Parse(row.GetProperty("links").GetProperty("value").GetString()!, CultureInfo.InvariantCulture);
            var article = row.TryGetProperty("article", out var value) ? value.GetProperty("value").GetString() : null;
            places[id] = new PopularPlace(id, name, WikidataTypes.Sights.GetValueOrDefault(type, "tourist_attraction"), lat, lon, links, article, Map(lat, lon), null);
        }

        return places;
    }

    public static string? CityName(JsonDocument answer) =>
        answer.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray()
            .Select(row => row.GetProperty("itemLabel").GetProperty("value").GetString())
            .FirstOrDefault(name => name is not null && !IsItem(name));

    public static IReadOnlyList<PopularPlace> Merge(
        IReadOnlyList<PopularPlace> fromWikidata,
        IReadOnlyList<OsmFeature> features,
        IReadOnlyDictionary<string, (int Articles, string? Wikipedia)> fame,
        string? city)
    {
        var known = fromWikidata.Select(place => place.Id).ToHashSet();
        var onlyInOsm = Combine(features.Where(feature => !known.Contains(feature.Wikidata)).ToList(), fame);
        var osmLinks = features.GroupBy(feature => feature.Wikidata).ToDictionary(group => group.Key, group => group.First().OsmUrl);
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

    private static bool TryPoint(string wkt, out double lat, out double lon)
    {
        lat = lon = 0;
        var inside = wkt.Split('(', ')');
        if (inside.Length < 2)
        {
            return false;
        }

        var parts = inside[1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 &&
            double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out lon) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out lat);
    }

    private static string Map(double lat, double lon) =>
        string.Create(CultureInfo.InvariantCulture, $"https://www.openstreetmap.org/?mlat={lat:F5}&mlon={lon:F5}#map=18/{lat:F5}/{lon:F5}");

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

    public static string Sparql(IEnumerable<string> ids) =>
        "SELECT ?item ?links ?article WHERE { VALUES ?item { " + string.Join(' ', ids.Select(id => "wd:" + id)) + " } " +
        "?item wikibase:sitelinks ?links . " +
        "OPTIONAL { ?article schema:about ?item ; schema:isPartOf <https://en.wikipedia.org/> . } }";

    public static IReadOnlyList<OsmFeature> Features(JsonDocument answer)
    {
        var found = new List<OsmFeature>();
        foreach (var element in answer.RootElement.GetProperty("elements").EnumerateArray())
        {
            if (!element.TryGetProperty("tags", out var tagsElement))
            {
                continue;
            }

            var tags = tagsElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.GetString() ?? string.Empty);
            var position = element.TryGetProperty("center", out var center) ? center : element;
            if (!tags.TryGetValue("name", out var name) || string.IsNullOrWhiteSpace(name) ||
                !tags.TryGetValue("wikidata", out var wikidata) || !IsItem(wikidata) ||
                !position.TryGetProperty("lat", out var lat) || !position.TryGetProperty("lon", out var lon))
            {
                continue;
            }

            var type = element.GetProperty("type").GetString();
            var id = element.GetProperty("id").GetInt64();
            found.Add(new OsmFeature(
                wikidata,
                name.Trim(),
                OsmCategories.For(tags) ?? "landmark_and_historical_building",
                lat.GetDouble(),
                lon.GetDouble(),
                $"https://www.openstreetmap.org/{type}/{id}",
                tags.GetValueOrDefault("addr:city")));
        }

        return found;
    }

    public static IReadOnlyDictionary<string, (int Articles, string? Wikipedia)> Fame(JsonDocument answer)
    {
        var fame = new Dictionary<string, (int, string?)>();
        foreach (var row in answer.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray())
        {
            var id = row.GetProperty("item").GetProperty("value").GetString()!.Split('/')[^1];
            var links = int.Parse(row.GetProperty("links").GetProperty("value").GetString()!, CultureInfo.InvariantCulture);
            var article = row.TryGetProperty("article", out var value) ? value.GetProperty("value").GetString() : null;
            fame[id] = (links, article);
        }

        return fame;
    }

    public static IReadOnlyList<PopularPlace> Combine(IReadOnlyList<OsmFeature> features, IReadOnlyDictionary<string, (int Articles, string? Wikipedia)> fame)
    {
        var city = features.Select(feature => feature.City).OfType<string>().GroupBy(name => name).OrderByDescending(group => group.Count()).Select(group => group.Key).FirstOrDefault();
        return features
            .GroupBy(feature => feature.Wikidata)
            .Select(group => group.First())
            .Select(feature =>
            {
                var known = fame.TryGetValue(feature.Wikidata, out var entry) ? entry : (0, null);
                return new PopularPlace(feature.Wikidata, feature.Name, feature.Category, feature.Latitude, feature.Longitude, known.Item1, known.Item2, feature.OsmUrl, city);
            })
            .ToList();
    }

    private static bool IsItem(string id) => id.Length > 1 && id[0] == 'Q' && id[1..].All(char.IsAsciiDigit);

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

public sealed record OsmFeature(string Wikidata, string Name, string Category, double Latitude, double Longitude, string OsmUrl, string? City);

public sealed record PopularEndpoints(OverpassEndpoints Overpass, Uri Wikidata)
{
    public const string DefaultWikidata = "https://query.wikidata.org/sparql";
}
