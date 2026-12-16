using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Unwalked.Application.Abstractions;
using Unwalked.Application.Auth;

namespace Unwalked.IntegrationTests;

public class GoogleSignInApiTests
{
    private UnwalkedApiFactory factory = null!;

    [OneTimeSetUp]
    public void StartApi() => factory = new UnwalkedApiFactory();

    [OneTimeTearDown]
    public void StopApi() => factory.Dispose();

    [Test]
    public async Task Google_CreatesAnAccountThatCanDeleteItself()
    {
        var identity = new GoogleIdentity(Guid.NewGuid().ToString("N"), $"google-{Guid.NewGuid():N}@example.lt");
        using var client = ClientSeeing(identity);

        var first = await client.PostAsJsonAsync("/api/v1/auth/google", new { idToken = "token" });
        var second = await client.PostAsJsonAsync("/api/v1/auth/google", new { idToken = "token" });
        var token = (await second.Content.ReadFromJsonAsync<System.Text.Json.Nodes.JsonNode>())!["accessToken"]!.GetValue<string>();
        using var delete = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/account");
        delete.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var deleted = await client.SendAsync(delete);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }

    [Test]
    public async Task Google_LinksAPasswordAccountAndRetiresThePassword()
    {
        var email = $"walker-{Guid.NewGuid():N}@example.lt";
        using var client = ClientSeeing(new GoogleIdentity(Guid.NewGuid().ToString("N"), email));
        await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "integration password" });

        var google = await client.PostAsJsonAsync("/api/v1/auth/google", new { idToken = "token" });
        var again = await client.PostAsJsonAsync("/api/v1/auth/google", new { idToken = "token" });
        var password = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "integration password" });

        Assert.Multiple(() =>
        {
            Assert.That(google.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(password.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    [Test]
    public async Task Google_AnswersConflictWhenTheEmailBelongsToAnotherGoogleAccount()
    {
        var email = $"walker-{Guid.NewGuid():N}@example.lt";
        using var first = ClientSeeing(new GoogleIdentity(Guid.NewGuid().ToString("N"), email));
        using var second = ClientSeeing(new GoogleIdentity(Guid.NewGuid().ToString("N"), email));
        await first.PostAsJsonAsync("/api/v1/auth/google", new { idToken = "token" });

        var response = await second.PostAsJsonAsync("/api/v1/auth/google", new { idToken = "token" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Google_AnswersUnauthorizedForAnInvalidToken()
    {
        using var client = ClientSeeing(null);

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new { idToken = "forged" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Google_AnswersUnavailableWithoutAClientId()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new { idToken = "token" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
    }

    private HttpClient ClientSeeing(GoogleIdentity? identity) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IGoogleIdTokenVerifier>(new StubVerifier(identity)))).CreateClient();

    private sealed class StubVerifier(GoogleIdentity? identity) : IGoogleIdTokenVerifier
    {
        public Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken) => Task.FromResult(identity);
    }
}
