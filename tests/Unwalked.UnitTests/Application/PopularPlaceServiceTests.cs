using Unwalked.Application.Abstractions;
using Unwalked.Application.Errors;
using Unwalked.Application.Popular;
using Unwalked.Domain.Common;
using Unwalked.Domain.Geo;

namespace Unwalked.UnitTests.Application;

public class PopularPlaceServiceTests
{
    [Test]
    public async Task BestKnownComeFirst()
    {
        var service = new PopularPlaceService(new Fixed([Place("Quiet chapel", 3), Place("Royal Castle", 48), Place("City park", 12)]));

        var answer = await service.NearAsync(52.23, 21.01, CancellationToken.None);

        Assert.That(answer.Places.Select(place => place.Name), Is.EqualTo(new[] { "Royal Castle", "City park", "Quiet chapel" }));
    }

    [Test]
    public async Task KeepsAtMostThirty()
    {
        var service = new PopularPlaceService(new Fixed(Enumerable.Range(1, 40).Select(i => Place($"Sight {i}", i)).ToList()));

        var answer = await service.NearAsync(52.23, 21.01, CancellationToken.None);

        Assert.That(answer.Places, Has.Count.EqualTo(PopularPlaceService.MaxPlaces));
    }

    [Test]
    public void UnavailableWhenWikidataFails()
    {
        var service = new PopularPlaceService(new Fixed([], new HttpRequestException("busy", null, System.Net.HttpStatusCode.TooManyRequests)));

        Assert.ThrowsAsync<ServiceUnavailableException>(() => service.NearAsync(52.23, 21.01, CancellationToken.None));
    }

    [Test]
    public void RejectsImpossibleCoordinates()
    {
        var service = new PopularPlaceService(new Fixed([]));

        Assert.ThrowsAsync<DomainValidationException>(() => service.NearAsync(120, 21.01, CancellationToken.None));
    }

    private static PopularPlace Place(string name, int articles) =>
        new(name, name, "museum", 52.23, 21.01, articles, null, "https://www.openstreetmap.org/node/1", "Warszawa");

    private sealed class Fixed(IReadOnlyList<PopularPlace> places, Exception? failure = null) : IPopularPlaceSource
    {
        public Task<PopularAnswer> NearAsync(GeoCoordinate centre, TimeSpan wait, CancellationToken cancellationToken) =>
            failure is null ? Task.FromResult(new PopularAnswer(true, places)) : Task.FromException<PopularAnswer>(failure);
    }
}
