using Unwalked.Application.Abstractions;
using Unwalked.Application.Errors;
using Unwalked.Domain.Geo;

namespace Unwalked.Application.Popular;

public sealed class PopularPlaceService(IPopularPlaceSource source)
{
    public async Task<IReadOnlyList<PopularPlace>> NearAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        var centre = GeoCoordinate.Create(latitude, longitude);
        if (!source.IsConfigured)
        {
            throw new ServiceUnavailableException("Popular places are not set up on this server.");
        }

        IReadOnlyList<PopularPlace> found;
        try
        {
            found = await source.NearAsync(centre, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new ServiceUnavailableException($"Tripadvisor did not answer: {exception.StatusCode?.ToString() ?? exception.Message}.");
        }

        return found
            .OrderByDescending(place => place.Reviews)
            .ThenByDescending(place => place.Rating ?? 0)
            .ToList();
    }
}
