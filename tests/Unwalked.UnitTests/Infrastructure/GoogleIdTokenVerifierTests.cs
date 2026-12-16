using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Unwalked.Application.Auth;
using Unwalked.Application.Errors;
using Unwalked.Infrastructure.Security;

namespace Unwalked.UnitTests.Infrastructure;

public class GoogleIdTokenVerifierTests
{
    private const string ClientId = "client.apps.googleusercontent.com";
    private const string Issuer = "https://accounts.google.com";

    private RSA rsa = null!;
    private RSA foreignRsa = null!;

    [SetUp]
    public void CreateKeys()
    {
        rsa = RSA.Create(2048);
        foreignRsa = RSA.Create(2048);
    }

    [TearDown]
    public void DisposeKeys()
    {
        rsa.Dispose();
        foreignRsa.Dispose();
    }

    [Test]
    public async Task Verify_ReturnsTheIdentityOfAValidToken()
    {
        var identity = await Verifier().VerifyAsync(Token(), CancellationToken.None);

        Assert.That(identity, Is.EqualTo(new GoogleIdentity("google-1", "walker@example.lt")));
    }

    [Test]
    public async Task Verify_RejectsTokensThatAreNotForThisAppOrNotFromGoogle()
    {
        var verifier = Verifier();
        string[] tokens =
        [
            Token(audience: "someone-else"),
            Token(issuer: "https://evil.example"),
            Token(expires: DateTime.UtcNow.AddMinutes(-5)),
            Token(emailVerified: false),
            Token(key: foreignRsa),
            "not-a-token",
        ];

        foreach (var token in tokens)
        {
            Assert.That(await verifier.VerifyAsync(token, CancellationToken.None), Is.Null);
        }
    }

    [Test]
    public async Task Verify_RefreshesTheKeysWhenGoogleRotatesThem()
    {
        var keys = new StubConfigurations(Configuration(foreignRsa, "old"), Configuration(rsa, "new"));
        var verifier = new GoogleIdTokenVerifier(keys, Options.Create(new GoogleOptions { ClientId = ClientId }));

        Assert.That(await verifier.VerifyAsync(Token(keyId: "new"), CancellationToken.None), Is.Not.Null);
    }

    [Test]
    public void Verify_IsUnavailableWithoutAClientId()
    {
        Assert.ThrowsAsync<ServiceUnavailableException>(() => Verifier(clientId: string.Empty).VerifyAsync(Token(), CancellationToken.None));
    }

    [Test]
    public void Verify_IsUnavailableWhenGoogleDoesNotAnswer()
    {
        var verifier = new GoogleIdTokenVerifier(new StubConfigurations(), Options.Create(new GoogleOptions { ClientId = ClientId }));

        Assert.ThrowsAsync<ServiceUnavailableException>(() => verifier.VerifyAsync(Token(), CancellationToken.None));
    }

    private GoogleIdTokenVerifier Verifier(string clientId = ClientId) =>
        new(new StubConfigurations(Configuration(rsa, "key")), Options.Create(new GoogleOptions { ClientId = clientId }));

    private static OpenIdConnectConfiguration Configuration(RSA key, string keyId)
    {
        var configuration = new OpenIdConnectConfiguration();
        configuration.SigningKeys.Add(new RsaSecurityKey(key) { KeyId = keyId });
        return configuration;
    }

    private string Token(string audience = ClientId, string issuer = Issuer, DateTime? expires = null, bool emailVerified = true, RSA? key = null, string keyId = "key") =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = DateTime.UtcNow.AddHours(-1),
            NotBefore = DateTime.UtcNow.AddHours(-1),
            Expires = expires ?? DateTime.UtcNow.AddHours(1),
            Claims = new Dictionary<string, object> { ["sub"] = "google-1", ["email"] = "walker@example.lt", ["email_verified"] = emailVerified },
            SigningCredentials = new SigningCredentials(
                new RsaSecurityKey(key ?? rsa) { KeyId = keyId, CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } },
                SecurityAlgorithms.RsaSha256),
        });

    private sealed class StubConfigurations(params OpenIdConnectConfiguration[] versions) : IConfigurationManager<OpenIdConnectConfiguration>
    {
        private int current;

        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel) =>
            versions.Length == 0 ? throw new InvalidOperationException("IDX20803") : Task.FromResult(versions[current]);

        public void RequestRefresh() => current = Math.Min(current + 1, versions.Length - 1);
    }
}
