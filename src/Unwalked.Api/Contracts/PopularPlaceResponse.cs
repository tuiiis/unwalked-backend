using Unwalked.Application.Popular;

namespace Unwalked.Api.Contracts;

public sealed record PopularPlaceResponse(
    string Id,
    string Name,
    string Category,
    double Lat,
    double Lon,
    int Articles,
    string? WikipediaUrl,
    string OsmUrl,
    string? City)
{
    public static PopularPlaceResponse From(PopularPlace place) => new(
        place.Id,
        place.Name,
        place.Category,
        place.Latitude,
        place.Longitude,
        place.Articles,
        place.WikipediaUrl,
        place.OsmUrl,
        place.City);
}
