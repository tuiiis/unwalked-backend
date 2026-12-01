using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Unwalked.Application.Abstractions;
using Unwalked.Application.Popular;
using Unwalked.Domain.Geo;

namespace Unwalked.Infrastructure.Popular;

public sealed class TripAdvisorPlaceSource(HttpClient http, IOptions<TripAdvisorOptions> settings) : IPopularPlaceSource
{
    private readonly TripAdvisorOptions options = settings.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Key) && !string.IsNullOrWhiteSpace(options.BaseUrl);

    public async Task<IReadOnlyList<PopularPlace>> NearAsync(GeoCoordinate centre, CancellationToken cancellationToken)
    {
        var nearby = options.NearbyPath
            .Replace("{lat}", centre.Latitude.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{lon}", centre.Longitude.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        using var list = await GetAsync(nearby, cancellationToken);
        var ids = Ids(list).Take(options.MaxPlaces).ToList();
        var details = await Task.WhenAll(ids.Select(async id =>
        {
            using var answer = await GetAsync(options.DetailsPath.Replace("{id}", Uri.EscapeDataString(id), StringComparison.Ordinal), cancellationToken);
            return Parse(answer.RootElement, id);
        }));
        return details.OfType<PopularPlace>().ToList();
    }

    public static IEnumerable<string> Ids(JsonDocument answer)
    {
        var root = answer.RootElement;
        var items = root.ValueKind == JsonValueKind.Array ? root : First(root, "data", "locations", "results") ?? default;
        if (items.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (Text(item, "location_id", "locationId", "id") is { } id)
            {
                yield return id;
            }
        }
    }

    public static PopularPlace? Parse(JsonElement place, string id)
    {
        var coordinates = First(place, "coordinates", "geo");
        var latitude = Number(place, "latitude", "lat") ?? (coordinates is { } c ? Number(c, "latitude", "lat") : null);
        var longitude = Number(place, "longitude", "lon", "lng") ?? (coordinates is { } d ? Number(d, "longitude", "lon", "lng") : null);
        var name = Text(place, "name");
        if (name is null || latitude is null || longitude is null)
        {
            return null;
        }

        var address = First(place, "address_obj", "address");
        var category = First(place, "category") is { } single ? Text(single, "name", "localized_name") : FirstCategory(place);
        return new PopularPlace(
            id,
            name,
            category,
            latitude.Value,
            longitude.Value,
            Number(place, "rating"),
            (int)(Number(place, "num_reviews", "numReviews", "review_count", "reviewCount") ?? 0),
            Text(place, "rating_image_url", "ratingImageUrl"),
            Text(place, "web_url", "webUrl", "url"),
            address is { } a && a.ValueKind == JsonValueKind.Object ? Text(a, "city") : null);
    }

    private async Task<JsonDocument> GetAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(options.BaseUrl!.TrimEnd('/') + "/"), path));
        request.Headers.Add("X-API-Key", options.Key);
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
    }

    private static string? FirstCategory(JsonElement place) =>
        First(place, "categories") is { ValueKind: JsonValueKind.Array } list && list.GetArrayLength() > 0
            ? list[0].ValueKind == JsonValueKind.String ? list[0].GetString() : Text(list[0], "name", "localized_name")
            : null;

    private static JsonElement? First(JsonElement element, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null)
            {
                return value;
            }
        }

        return null;
    }

    private static string? Text(JsonElement element, params string[] names) => First(element, names) switch
    {
        { ValueKind: JsonValueKind.String } value => value.GetString(),
        { ValueKind: JsonValueKind.Number } value => value.GetRawText(),
        _ => null,
    };

    private static double? Number(JsonElement element, params string[] names) => First(element, names) switch
    {
        { ValueKind: JsonValueKind.Number } value => value.GetDouble(),
        { ValueKind: JsonValueKind.String } value when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => null,
    };
}
