using Unwalked.Domain.Geo;

namespace Unwalked.Application.Routing;

public sealed record WalkingRoute(double DistanceMeters, IReadOnlyList<GeoCoordinate> Path);
