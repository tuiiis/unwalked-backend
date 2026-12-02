namespace Unwalked.Application.Popular;

public sealed record PopularAnswer(bool Ready, IReadOnlyList<PopularPlace> Places);

public sealed record PopularPlace(
    string Id,
    string Name,
    string Category,
    double Latitude,
    double Longitude,
    int Articles,
    string? WikipediaUrl,
    string OsmUrl,
    string? City);
