namespace Unwalked.Infrastructure.Popular;

public sealed class TripAdvisorOptions
{
    public const string SectionName = "TripAdvisor";

    public string? Key { get; set; }

    public string? BaseUrl { get; set; }

    public string NearbyPath { get; set; } = "locations/nearby?latLong={lat},{lon}&category=attractions&language=en";

    public string DetailsPath { get; set; } = "locations/{id}?language=en";

    public int MaxPlaces { get; set; } = 10;
}
