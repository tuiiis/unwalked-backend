namespace Unwalked.Application.Popular;

public sealed record PopularPlace(
    string LocationId,
    string Name,
    string? Category,
    double Latitude,
    double Longitude,
    double? Rating,
    int Reviews,
    string? RatingImageUrl,
    string? WebUrl,
    string? City);
