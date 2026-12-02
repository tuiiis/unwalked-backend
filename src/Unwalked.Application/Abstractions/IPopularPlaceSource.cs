using Unwalked.Application.Popular;
using Unwalked.Domain.Geo;

namespace Unwalked.Application.Abstractions;

public interface IPopularPlaceSource
{
    Task<PopularAnswer> NearAsync(GeoCoordinate centre, TimeSpan wait, CancellationToken cancellationToken);
}
