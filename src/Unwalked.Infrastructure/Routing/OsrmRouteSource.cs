using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Unwalked.Application.Abstractions;
using Unwalked.Application.Routing;
using Unwalked.Domain.Geo;

namespace Unwalked.Infrastructure.Routing;

public sealed class OsrmRouteSource(HttpClient client) : IWalkingRouteSource
{
    public const string DefaultUrl = "https://routing.openstreetmap.de/routed-foot/route/v1/foot/";

    public async Task<WalkingRoute?> FindAsync(IReadOnlyList<GeoCoordinate> waypoints, CancellationToken cancellationToken)
    {
        var coordinates = string.Join(';', waypoints.Select(point =>
            string.Create(CultureInfo.InvariantCulture, $"{point.Longitude:F5},{point.Latitude:F5}")));
        using var response = await client.GetAsync(
            new Uri($"{coordinates}?overview=full&geometries=geojson&continue_straight=true", UriKind.Relative),
            cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        try
        {
            var body = await response.Content.ReadFromJsonAsync<OsrmResponse>(cancellationToken);
            return body?.Routes is [var route, ..]
                ? new WalkingRoute(route.Distance, route.Geometry.Coordinates.Select(point => GeoCoordinate.Create(point[1], point[0])).ToList())
                : null;
        }
        catch (JsonException exception)
        {
            throw new HttpRequestException("The routing server sent an unreadable answer.", exception);
        }
    }

    private sealed record OsrmResponse(OsrmRoute[]? Routes);

    private sealed record OsrmRoute(double Distance, OsrmGeometry Geometry);

    private sealed record OsrmGeometry(IReadOnlyList<double[]> Coordinates);
}
