using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Serilog;
using Serilog.Formatting.Compact;
using Unwalked.Api.Caching;
using Unwalked.Api.ErrorHandling;
using Unwalked.Api.OpenApi;
using Unwalked.Application;
using Unwalked.Application.Abstractions;
using Unwalked.Infrastructure;
using Unwalked.Infrastructure.Persistence;
using Unwalked.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

if (builder.Configuration["PORT"] is { Length: > 0 } port)
{
    builder.WebHost.UseUrls($"http://*:{port}");
}

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services.AddOutputCache(options => options.AddPolicy(
    PlaceOutputCache.Policy,
    policy => policy.Expire(PlaceOutputCache.Lifetime).SetVaryByQuery("*").Tag(PlaceOutputCache.Policy)));
builder.Services.AddSingleton<IPlaceCache, PlaceOutputCache>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<ApplicationExceptionHandler>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
    {
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Value.Issuer,
            ValidAudience = jwt.Value.Audience,
            IssuerSigningKey = JwtAccessTokenIssuer.CreateSigningKey(jwt.Value),
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddHealthChecks()
    .AddNpgSql(provider => provider.GetRequiredService<NpgsqlDataSource>(), name: "postgres");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddUnwalkedSwagger();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var requireHttps = builder.Configuration.GetValue<bool>("Hosting:RequireHttps");
builder.Services.AddHttpsRedirection(options => options.HttpsPort = 443);

var app = builder.Build();

app.UseForwardedHeaders();
if (requireHttps)
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSwagger(options => options.RouteTemplate = "openapi/{documentName}.{extension:regex(^(json|yaml)$)}");
app.UseSwaggerUI(options => options.SwaggerEndpoint($"/openapi/{SwaggerSetup.DocumentName}.json", "v1"));
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
