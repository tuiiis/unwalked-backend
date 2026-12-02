using Unwalked.Application.Routing;
using Unwalked.Domain.Geo;

namespace Unwalked.Application.Abstractions;

public interface IWalkingRouteSource
{
    Task<WalkingRoute?> FindAsync(IReadOnlyList<GeoCoordinate> waypoints, CancellationToken cancellationToken);
}
