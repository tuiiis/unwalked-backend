using Unwalked.Application.Auth;

namespace Unwalked.Application.Abstractions;

public interface IGoogleIdTokenVerifier
{
    Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken);
}
