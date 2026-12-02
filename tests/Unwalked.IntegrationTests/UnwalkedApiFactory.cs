using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Unwalked.IntegrationTests;

public class UnwalkedApiFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "integration-test-signing-key-long-enough";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Unwalked", PostgisEnvironment.ApiConnectionString);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("Popular:OverpassUrls", "http://127.0.0.1:9/api/interpreter");
        builder.UseSetting("Popular:WikidataUrl", "http://127.0.0.1:9/sparql");
        builder.UseSetting("Routing:OsrmUrl", "http://127.0.0.1:9/route/v1/foot/");
    }
}
