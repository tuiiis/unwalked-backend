using Unwalked.Application.Abstractions;
using Unwalked.Application.Errors;
using Unwalked.Domain.Geo;

namespace Unwalked.Application.Popular;

public sealed class PopularPlaceService(IPopularPlaceSource source)
{
    public const int MaxPlaces = 30;
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    public async Task<PopularAnswer> NearAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        var centre = GeoCoordinate.Create(latitude, longitude);
        var answer = await Upstream.CallAsync(
            () => source.NearAsync(centre, Wait, cancellationToken),
            "Wikidata did not answer. Try again in a minute.",
            cancellationToken);

        if (!answer.Ready)
        {
            return answer;
        }

        return answer with
        {
            Places = answer.Places
                .OrderByDescending(place => place.Articles)
                .ThenBy(place => place.Name, StringComparer.Ordinal)
                .Take(MaxPlaces)
                .ToList(),
        };
    }
}
