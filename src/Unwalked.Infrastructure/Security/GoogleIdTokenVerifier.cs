using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Unwalked.Application.Abstractions;
using Unwalked.Application.Auth;
using Unwalked.Application.Errors;

namespace Unwalked.Infrastructure.Security;

public sealed class GoogleIdTokenVerifier(
    IConfigurationManager<OpenIdConnectConfiguration> configurations,
    IOptions<GoogleOptions> options) : IGoogleIdTokenVerifier
{
    private const string EmailVerifiedClaim = "email_verified";
    private static readonly string[] Issuers = ["https://accounts.google.com", "accounts.google.com"];
    private readonly JsonWebTokenHandler handler = new() { MapInboundClaims = false };

    public async Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken)
    {
        var clientId = options.Value.ClientId;
        if (clientId.Length == 0)
        {
            throw new ServiceUnavailableException("Sign-in with Google is not configured.");
        }

        var result = await ValidateAsync(idToken, clientId, cancellationToken);
        if (!result.IsValid && result.Exception is SecurityTokenSignatureKeyNotFoundException)
        {
            configurations.RequestRefresh();
            result = await ValidateAsync(idToken, clientId, cancellationToken);
        }

        if (!result.IsValid || result.SecurityToken is not JsonWebToken token)
        {
            return null;
        }

        var verified = token.TryGetPayloadValue<bool>(EmailVerifiedClaim, out var emailVerified) && emailVerified;
        var hasEmail = token.TryGetPayloadValue<string>(JwtRegisteredClaimNames.Email, out var email) && !string.IsNullOrEmpty(email);
        return verified && hasEmail && token.Subject.Length is > 0 and <= Domain.Users.UserAccount.MaxGoogleSubjectLength
            ? new GoogleIdentity(token.Subject, email)
            : null;
    }

    private async Task<TokenValidationResult> ValidateAsync(string idToken, string clientId, CancellationToken cancellationToken)
    {
        var configuration = await LoadConfigurationAsync(cancellationToken);
        return await handler.ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuers = Issuers,
            ValidAudience = clientId,
            IssuerSigningKeys = configuration.SigningKeys,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
        });
    }

    private async Task<OpenIdConnectConfiguration> LoadConfigurationAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await configurations.GetConfigurationAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            throw new ServiceUnavailableException("Google did not answer. Try again later.");
        }
    }
}
