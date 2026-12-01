using Unwalked.Application.Popular;

namespace Unwalked.Api.Contracts;

public sealed record PopularPlaceResponse(
    string LocationId,
    string Name,
    string? Category,
    double Lat,
    double Lon,
    double? Rating,
    int Reviews,
    string? RatingImageUrl,
    string? WebUrl,
    string? City)
{
    public static PopularPlaceResponse From(PopularPlace place) => new(
        place.LocationId,
        place.Name,
        place.Category,
        place.Latitude,
        place.Longitude,
        place.Rating,
        place.Reviews,
        place.RatingImageUrl,
        place.WebUrl,
        place.City);
}
