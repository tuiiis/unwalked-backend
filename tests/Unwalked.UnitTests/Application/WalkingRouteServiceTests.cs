using Unwalked.Application.Abstractions;
using Unwalked.Application.Errors;
using Unwalked.Application.Routing;
using Unwalked.Domain.Common;
using Unwalked.Domain.Geo;

namespace Unwalked.UnitTests.Application;

public class WalkingRouteServiceTests
{
    private static readonly GeoCoordinate Vilnius = GeoCoordinate.Create(54.6872, 25.2797);
    private static readonly GeoCoordinate Uzupis = GeoCoordinate.Create(54.6806, 25.2965);
    private static readonly GeoCoordinate Warsaw = GeoCoordinate.Create(52.2297, 21.0122);

    [Test]
    public async Task ReturnsTheRouteOfTheSource()
    {
        var route = new WalkingRoute(1500, [Vilnius, Uzupis]);

        var found = await new WalkingRouteService(new Fixed(route)).FindAsync([Vilnius, Uzupis], CancellationToken.None);

        Assert.That(found, Is.SameAs(route));
    }

    [TestCase(1)]
    [TestCase(31)]
    public void RejectsTooFewOrTooManyWaypoints(int count)
    {
        var service = new WalkingRouteService(new Fixed(null));

        var error = Assert.ThrowsAsync<DomainValidationException>(() => service.FindAsync(Enumerable.Repeat(Vilnius, count).ToList(), CancellationToken.None));

        Assert.That(error.Field, Is.EqualTo("waypoints"));
    }

    [Test]
    public void RejectsWaypointsTooFarApart()
    {
        var service = new WalkingRouteService(new Fixed(null));

        Assert.ThrowsAsync<DomainValidationException>(() => service.FindAsync([Vilnius, Warsaw], CancellationToken.None));
    }

    [Test]
    public void NotFoundWhenThePointsAreNotConnected()
    {
        var service = new WalkingRouteService(new Fixed(null));

        Assert.ThrowsAsync<NotFoundException>(() => service.FindAsync([Vilnius, Uzupis], CancellationToken.None));
    }

    [TestCase(typeof(HttpRequestException))]
    [TestCase(typeof(TaskCanceledException))]
    public void UnavailableWhenTheSourceFails(Type failure)
    {
        var service = new WalkingRouteService(new Fixed(null, (Exception)Activator.CreateInstance(failure)!));

        Assert.ThrowsAsync<ServiceUnavailableException>(() => service.FindAsync([Vilnius, Uzupis], CancellationToken.None));
    }

    [Test]
    public void CancellationByTheCallerIsNotAnOutage()
    {
        var service = new WalkingRouteService(new Fixed(null, new TaskCanceledException()));

        Assert.ThrowsAsync<TaskCanceledException>(() => service.FindAsync([Vilnius, Uzupis], new CancellationToken(true)));
    }

    private sealed class Fixed(WalkingRoute? route, Exception? failure = null) : IWalkingRouteSource
    {
        public Task<WalkingRoute?> FindAsync(IReadOnlyList<GeoCoordinate> waypoints, CancellationToken cancellationToken) =>
            failure is null ? Task.FromResult(route) : Task.FromException<WalkingRoute?>(failure);
    }
}
