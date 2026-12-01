using Unwalked.Application.Popular;
using Unwalked.Domain.Geo;

namespace Unwalked.Application.Abstractions;

public interface IPopularPlaceSource
{
    bool IsConfigured { get; }

    Task<IReadOnlyList<PopularPlace>> NearAsync(GeoCoordinate centre, CancellationToken cancellationToken);
}
