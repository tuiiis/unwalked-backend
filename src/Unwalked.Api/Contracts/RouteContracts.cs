using System.ComponentModel.DataAnnotations;
using Unwalked.Application.Routing;
using Unwalked.Domain.Geo;

namespace Unwalked.Api.Contracts;

public sealed record RoutePoint(double Lat, double Lon);

public sealed record WalkingRouteRequest(
    [Required, MinLength(WalkingRouteService.MinWaypoints), MaxLength(WalkingRouteService.MaxWaypoints)] IReadOnlyList<RoutePoint> Waypoints)
{
    public IReadOnlyList<GeoCoordinate> ToCoordinates() =>
        Waypoints.Select(point => GeoCoordinate.Create(point.Lat, point.Lon)).ToList();
}

public sealed record WalkingRouteResponse(double DistanceMeters, IReadOnlyList<RoutePoint> Path)
{
    public static WalkingRouteResponse From(WalkingRoute route) => new(
        route.DistanceMeters,
        route.Path.Select(point => new RoutePoint(point.Latitude, point.Longitude)).ToList());
}
