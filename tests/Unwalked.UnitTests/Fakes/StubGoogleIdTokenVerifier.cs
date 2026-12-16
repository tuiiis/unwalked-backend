using Unwalked.Application.Abstractions;
using Unwalked.Application.Auth;

namespace Unwalked.UnitTests.Fakes;

public sealed class StubGoogleIdTokenVerifier : IGoogleIdTokenVerifier
{
    public Dictionary<string, GoogleIdentity> Identities { get; } = new(StringComparer.Ordinal);

    public Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken) =>
        Task.FromResult(Identities.GetValueOrDefault(idToken));
}
