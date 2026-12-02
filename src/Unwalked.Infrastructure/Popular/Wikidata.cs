using System.Globalization;
using System.Text.Json;
using Unwalked.Application.Popular;
using Unwalked.Domain.Geo;

namespace Unwalked.Infrastructure.Popular;

public sealed record Fame(int Articles, string? Wikipedia)
{
    public static Fame Unknown { get; } = new(0, null);
}

public static class Wikidata
{
    private const int CityRadiusKilometres = 15;
    private const string Languages = "en,pl,lt,lv,et,de,fr,es,it,uk,be,ru";
    private const string EnglishArticle = "OPTIONAL { ?article schema:about ?item ; schema:isPartOf <https://en.wikipedia.org/> . } ";

    public static string SightsQuery(GeoCoordinate centre, int radiusMetres) =>
        "SELECT ?item ?itemLabel ?coord ?links ?type ?article WHERE { " +
        Around(centre, radiusMetres / 1000.0) + OfTypes(WikidataTypes.Sights.Keys) + EnglishArticle + Labels(Languages) +
        "} ORDER BY DESC(?links) LIMIT 200";

    public static string CityQuery(GeoCoordinate centre) =>
        "SELECT ?item ?itemLabel ?links WHERE { " +
        Around(centre, CityRadiusKilometres) + OfTypes(WikidataTypes.Cities) + Labels("en") +
        "} ORDER BY DESC(?links) LIMIT 1";

    public static string FameQuery(IEnumerable<string> ids) =>
        "SELECT ?item ?links ?article WHERE { VALUES ?item { " + Items(ids) + " } ?item wikibase:sitelinks ?links . " + EnglishArticle + "}";

    public static IReadOnlyDictionary<string, PopularPlace> Sights(JsonDocument answer)
    {
        var places = new Dictionary<string, PopularPlace>();
        foreach (var row in Rows(answer))
        {
            var id = Id(row, "item");
            var name = Text(row, "itemLabel");
            if (places.ContainsKey(id) || IsItem(name) || !TryPoint(Text(row, "coord"), out var lat, out var lon))
            {
                continue;
            }

            var fame = ReadFame(row);
            var category = WikidataTypes.Sights.GetValueOrDefault(Id(row, "type"), "tourist_attraction");
            places[id] = new PopularPlace(id, name, category, lat, lon, fame.Articles, fame.Wikipedia, Map(lat, lon), null);
        }

        return places;
    }

    public static string? CityName(JsonDocument answer) =>
        Rows(answer).Select(row => Text(row, "itemLabel")).FirstOrDefault(name => !IsItem(name));

    public static IReadOnlyDictionary<string, Fame> Fame(JsonDocument answer)
    {
        var fame = new Dictionary<string, Fame>();
        foreach (var row in Rows(answer))
        {
            fame[Id(row, "item")] = ReadFame(row);
        }

        return fame;
    }

    public static bool IsItem(string id) => id.Length > 1 && id[0] == 'Q' && id[1..].All(char.IsAsciiDigit);

    private static string Around(GeoCoordinate centre, double radiusKilometres) =>
        string.Create(CultureInfo.InvariantCulture, $"SERVICE wikibase:around {{ ?item wdt:P625 ?coord . bd:serviceParam wikibase:center \"Point({centre.Longitude} {centre.Latitude})\"^^geo:wktLiteral ; wikibase:radius \"{radiusKilometres}\" . }} ");

    private static string OfTypes(IEnumerable<string> types) =>
        "VALUES ?type { " + Items(types) + " } ?item wdt:P31 ?type ; wikibase:sitelinks ?links . ";

    private static string Labels(string languages) =>
        "SERVICE wikibase:label { bd:serviceParam wikibase:language \"" + languages + "\" . } ";

    private static string Items(IEnumerable<string> ids) => string.Join(' ', ids.Select(id => "wd:" + id));

    private static JsonElement.ArrayEnumerator Rows(JsonDocument answer) =>
        answer.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray();

    private static string Text(JsonElement row, string name) => row.GetProperty(name).GetProperty("value").GetString()!;

    private static string Id(JsonElement row, string name) => Text(row, name).Split('/')[^1];

    private static Fame ReadFame(JsonElement row) => new(
        int.Parse(Text(row, "links"), CultureInfo.InvariantCulture),
        row.TryGetProperty("article", out _) ? Text(row, "article") : null);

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
}
