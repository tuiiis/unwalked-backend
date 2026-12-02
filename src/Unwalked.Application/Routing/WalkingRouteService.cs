using Unwalked.Application.Abstractions;
using Unwalked.Application.Errors;
using Unwalked.Domain.Common;
using Unwalked.Domain.Geo;

namespace Unwalked.Application.Routing;

public sealed class WalkingRouteService(IWalkingRouteSource source)
{
    public const int MinWaypoints = 2;
    public const int MaxWaypoints = 30;
    public const double MaxStraightLineMeters = 100_000;
    private const string Field = "waypoints";

    public async Task<WalkingRoute> FindAsync(IReadOnlyList<GeoCoordinate> waypoints, CancellationToken cancellationToken)
    {
        if (waypoints.Count is < MinWaypoints or > MaxWaypoints)
        {
            throw new DomainValidationException(Field, $"A route needs {MinWaypoints}-{MaxWaypoints} waypoints.");
        }

        if (waypoints.Zip(waypoints.Skip(1), (from, to) => from.DistanceMetersTo(to)).Sum() > MaxStraightLineMeters)
        {
            throw new DomainValidationException(Field, "Waypoints must be at most 100 km apart in total.");
        }

        WalkingRoute? route;
        try
        {
            route = await source.FindAsync(waypoints, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException("The routing server did not answer. Try again in a minute.");
        }

        return route ?? throw new NotFoundException("Walking route", "through these waypoints");
    }
}
