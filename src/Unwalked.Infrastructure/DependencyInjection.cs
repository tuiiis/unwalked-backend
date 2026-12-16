using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Npgsql;
using Unwalked.Application.Abstractions;
using Unwalked.Infrastructure.Areas;
using Unwalked.Infrastructure.Persistence;
using Unwalked.Infrastructure.Popular;
using Unwalked.Infrastructure.Persistence.Repositories;
using Unwalked.Infrastructure.Routing;
using Unwalked.Infrastructure.Security;
using Unwalked.Infrastructure.Time;

namespace Unwalked.Infrastructure;

/// <summary>
/// Registers the infrastructure layer: database, repositories, security and time.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Spatial reference id of WGS84, used for every geometry column.
    /// </summary>
    public const int Wgs84Srid = 4326;

    /// <summary>
    /// Adds the data source, the DbContext, repositories, the password hasher and the JWT issuer. Fails at startup when the connection string or JWT settings are missing.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(UnwalkedDbContextOptions.ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{UnwalkedDbContextOptions.ConnectionStringName}' is not configured.");

        services.AddSingleton(_ => UnwalkedDbContextOptions.CreateDataSource(connectionString));
        services.AddDbContext<UnwalkedDbContext>((provider, options) =>
            UnwalkedDbContextOptions.Configure(options, provider.GetRequiredService<NpgsqlDataSource>()));
        services.AddSingleton(NtsGeometryServices.Instance.CreateGeometryFactory(Wgs84Srid));
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(OverpassEndpoints.Parse(configuration["Areas:OverpassUrls"] ?? OverpassEndpoints.Default));
        services.AddHttpClient<IAreaPlaceSource, OverpassPlaceSource>(client => Identify(client, TimeSpan.FromSeconds(95)));

        services.AddSingleton(new PopularEndpoints(
            OverpassEndpoints.Parse(configuration["Popular:OverpassUrls"] ?? configuration["Areas:OverpassUrls"] ?? OverpassEndpoints.Default),
            new Uri(configuration["Popular:WikidataUrl"] ?? PopularEndpoints.DefaultWikidata)));
        services.AddHttpClient<IPopularPlaceSource, OpenPopularPlaceSource>(client => Identify(client, TimeSpan.FromSeconds(60)));

        services.AddHttpClient<IWalkingRouteSource, OsrmRouteSource>(client =>
        {
            client.BaseAddress = new Uri(configuration["Routing:OsrmUrl"] ?? OsrmRouteSource.DefaultUrl);
            Identify(client, TimeSpan.FromSeconds(15));
        }).RemoveAllLoggers();

        services.AddOptions<GoogleOptions>().Bind(configuration.GetSection(GoogleOptions.SectionName));
        services.AddSingleton<IConfigurationManager<OpenIdConnectConfiguration>>(
            new ConfigurationManager<OpenIdConnectConfiguration>(GoogleOptions.MetadataAddress, new OpenIdConnectConfigurationRetriever()));

        return services
            .AddSingleton<IClock, SystemClock>()
            .AddSingleton<BackgroundAreaLoader>()
            .AddSingleton<IAreaLoader>(provider => provider.GetRequiredService<BackgroundAreaLoader>())
            .AddScoped<IAreaRepository, AreaRepository>()
            .AddSingleton<IPasswordHasher, AspNetPasswordHasher>()
            .AddSingleton<IGoogleIdTokenVerifier, GoogleIdTokenVerifier>()
            .AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>()
            .AddScoped<IPlaceReadRepository, PlaceReadRepository>()
            .AddScoped<ICategoryRepository, CategoryRepository>()
            .AddScoped<IUserRepository, UserRepository>()
            .AddScoped<IShareRepository, ShareRepository>()
            .AddScoped<IFeedbackRepository, FeedbackRepository>();
    }

    private static void Identify(HttpClient client, TimeSpan timeout)
    {
        client.Timeout = timeout;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Unwalked/0.2 (student diploma project)");
    }
}
