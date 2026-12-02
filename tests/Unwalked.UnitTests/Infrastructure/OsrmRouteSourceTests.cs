using System.Net;
using Unwalked.Domain.Geo;
using Unwalked.Infrastructure.Routing;

namespace Unwalked.UnitTests.Infrastructure;

public class OsrmRouteSourceTests
{
    private static readonly GeoCoordinate[] Waypoints = [GeoCoordinate.Create(54.68721234, 25.2797), GeoCoordinate.Create(54.6806, 25.2965)];

    [Test]
    public async Task ReadsTheFirstRoute()
    {
        var handler = new Scripted(HttpStatusCode.OK, """{"code":"Ok","routes":[{"distance":1500.5,"geometry":{"coordinates":[[25.2797,54.6872],[25.2965,54.6806]]}}]}""");

        var route = await Source(handler).FindAsync(Waypoints, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(route!.DistanceMeters, Is.EqualTo(1500.5));
            Assert.That(route.Path, Is.EqualTo(new[] { GeoCoordinate.Create(54.6872, 25.2797), GeoCoordinate.Create(54.6806, 25.2965) }));
            Assert.That(handler.Asked!.AbsoluteUri, Does.StartWith("http://osrm.test/foot/25.27970,54.68721;25.29650,54.68060?"));
        });
    }

    [TestCase(HttpStatusCode.BadRequest, """{"code":"NoRoute"}""")]
    [TestCase(HttpStatusCode.OK, """{"code":"Ok","routes":[]}""")]
    [TestCase(HttpStatusCode.OK, """{"code":"Ok"}""")]
    public async Task NothingWhenThereIsNoRoute(HttpStatusCode status, string body)
    {
        var route = await Source(new Scripted(status, body)).FindAsync(Waypoints, CancellationToken.None);

        Assert.That(route, Is.Null);
    }

    [TestCase(HttpStatusCode.TooManyRequests, "")]
    [TestCase(HttpStatusCode.OK, "<html>busy</html>")]
    public void FailsWhenTheServerDoesNotAnswerProperly(HttpStatusCode status, string body)
    {
        Assert.ThrowsAsync<HttpRequestException>(() => Source(new Scripted(status, body)).FindAsync(Waypoints, CancellationToken.None));
    }

    private static OsrmRouteSource Source(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://osrm.test/foot/") });

    private sealed class Scripted(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
