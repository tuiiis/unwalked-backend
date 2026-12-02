using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serilog.Core;
using Serilog.Events;
using Unwalked.Application.Abstractions;
using Unwalked.Infrastructure.Routing;

namespace Unwalked.IntegrationTests;

public class RoutesApiTests : ApiTestBase
{
    private static readonly object Walk = new { waypoints = new[] { new { lat = 54.6858, lon = 25.2877 }, new { lat = 54.6867, lon = 25.2906 } } };

    [Test]
    public async Task Walking_ReturnsTheRouteWithoutAnAccount()
    {
        await using var factory = new UnwalkedApiFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IWalkingRouteSource>();
            services.AddSingleton<IWalkingRouteSource>(new OsrmRouteSource(new HttpClient(new Answering()) { BaseAddress = new Uri("http://osrm.test/") }));
        }));
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/routes/walking", Walk);
        var route = await ReadJsonAsync(response);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(route["distanceMeters"]!.GetValue<double>(), Is.EqualTo(312.4));
            Assert.That(route["path"]!.AsArray(), Has.Count.EqualTo(2));
            Assert.That(route["path"]![0]!["lat"]!.GetValue<double>(), Is.EqualTo(54.6858));
        });
    }

    [Test]
    public async Task Walking_AnswersUnavailableWhenTheRoutingServerIsDown()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/routes/walking", Walk);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
    }

    [Test]
    public async Task Walking_RejectsASinglePoint()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/routes/walking", new { waypoints = new[] { new { lat = 54.6858, lon = 25.2877 } } });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Walking_NeverLogsTheWaypoints()
    {
        var sink = new CollectingSink();
        await using var factory = new UnwalkedApiFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Serilog:MinimumLevel:Default", "Debug");
            builder.ConfigureServices(services => services.AddSingleton<ILogEventSink>(sink));
        });
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/v1/routes/walking", Walk);

        Assert.Multiple(() =>
        {
            Assert.That(sink.Lines, Has.Some.Contains("/api/v1/routes/walking"));
            Assert.That(sink.Lines, Has.None.Contains("54.68"));
        });
    }

    private sealed class Answering : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"routes":[{"distance":312.4,"geometry":{"coordinates":[[25.2877,54.6858],[25.2906,54.6867]]}}]}"""),
            });
    }

    private sealed class CollectingSink : ILogEventSink
    {
        private readonly ConcurrentQueue<string> lines = new();

        public IEnumerable<string> Lines => lines;

        public void Emit(LogEvent logEvent) => lines.Enqueue(logEvent.RenderMessage(null) + string.Join(' ', logEvent.Properties.Values) + logEvent.Exception);
    }
}
