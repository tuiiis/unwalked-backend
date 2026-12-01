using Unwalked.Application.Abstractions;
using Unwalked.Application.Errors;
using Unwalked.Application.Popular;
using Unwalked.Domain.Common;
using Unwalked.Domain.Geo;

namespace Unwalked.UnitTests.Application;

public class PopularPlaceServiceTests
{
    [Test]
    public async Task MostReviewedComeFirst()
    {
        var service = new PopularPlaceService(new Fixed(true, [Place("quiet", 12, 5), Place("famous", 4812, 4.5), Place("known", 900, 4)]));

        var places = await service.NearAsync(54.68, 25.28, CancellationToken.None);

        Assert.That(places.Select(place => place.Name), Is.EqualTo(new[] { "famous", "known", "quiet" }));
    }

    [Test]
    public void UnavailableWithoutAKey()
    {
        var service = new PopularPlaceService(new Fixed(false, []));

        Assert.ThrowsAsync<ServiceUnavailableException>(() => service.NearAsync(54.68, 25.28, CancellationToken.None));
    }

    [Test]
    public void UnavailableWhenTripadvisorFails()
    {
        var service = new PopularPlaceService(new Fixed(true, [], new HttpRequestException("refused", null, System.Net.HttpStatusCode.Forbidden)));

        var error = Assert.ThrowsAsync<ServiceUnavailableException>(() => service.NearAsync(54.68, 25.28, CancellationToken.None));

        Assert.That(error!.Message, Does.Contain("Forbidden"));
    }

    [Test]
    public void RejectsImpossibleCoordinates()
    {
        var service = new PopularPlaceService(new Fixed(true, []));

        Assert.ThrowsAsync<DomainValidationException>(() => service.NearAsync(120, 25.28, CancellationToken.None));
    }

    private static PopularPlace Place(string name, int reviews, double rating) =>
        new(name, name, "attraction", 54.68, 25.28, rating, reviews, null, null, "Vilnius");

    private sealed class Fixed(bool configured, IReadOnlyList<PopularPlace> places, Exception? failure = null) : IPopularPlaceSource
    {
        public bool IsConfigured => configured;

        public Task<IReadOnlyList<PopularPlace>> NearAsync(GeoCoordinate centre, CancellationToken cancellationToken) =>
            failure is null ? Task.FromResult(places) : Task.FromException<IReadOnlyList<PopularPlace>>(failure);
    }
}
