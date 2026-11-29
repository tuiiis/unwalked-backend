using H3;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Unwalked.Application.Abstractions;
using Unwalked.Domain.Geo;
using Unwalked.Domain.Places;
using Unwalked.Infrastructure.Areas;
using Unwalked.UnitTests.Fakes;

namespace Unwalked.UnitTests.Infrastructure;

public class BackgroundAreaLoaderTests
{
    [Test]
    public async Task FetchesAtMostTwoAreasAtOnce()
    {
        var source = new GatedSource();
        var services = new ServiceCollection()
            .AddSingleton<IAreaPlaceSource>(source)
            .AddSingleton<IAreaRepository, FakeAreaRepository>()
            .BuildServiceProvider();
        using var loader = new BackgroundAreaLoader(services.GetRequiredService<IServiceScopeFactory>(), new FixedClock(), new Lifetime(), NullLogger<BackgroundAreaLoader>.Instance);
        var cells = new[] { (54.68, 25.27), (54.89, 23.90), (55.70, 21.13) }
            .Select(point => AreaCell.ForCoordinate(GeoCoordinate.Create(point.Item1, point.Item2)))
            .ToList();

        cells.ForEach(loader.Start);
        await source.WaitForCallsAsync(2);
        await Task.Delay(100);
        var whileBlocked = source.Calls;
        source.Open();
        await Task.WhenAll(cells.Select(loader.WaitAsync));

        Assert.Multiple(() =>
        {
            Assert.That(whileBlocked, Is.EqualTo(2));
            Assert.That(source.Calls, Is.EqualTo(3));
            Assert.That(cells.Any(loader.IsLoading), Is.False);
        });
    }

    private sealed class GatedSource : IAreaPlaceSource
    {
        private readonly TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int calls;

        public int Calls => Volatile.Read(ref calls);

        public void Open() => gate.TrySetResult();

        public async Task WaitForCallsAsync(int count)
        {
            while (Calls < count)
            {
                await Task.Delay(10);
            }
        }

        public async Task<IReadOnlyList<AreaPlace>> FetchAsync(H3Index cell, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref calls);
            await gate.Task.WaitAsync(cancellationToken);
            return [];
        }
    }

    private sealed class Lifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => CancellationToken.None;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication()
        {
        }
    }
}
