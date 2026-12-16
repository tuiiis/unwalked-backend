using Unwalked.Application.Abstractions;
using Unwalked.Application.Errors;
using Unwalked.Domain.Users;

namespace Unwalked.Application.Auth;

/// <summary>
/// Registration, sign-in and account deletion use cases.
/// </summary>
public sealed class AuthService(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    IAccessTokenIssuer tokenIssuer,
    IGoogleIdTokenVerifier googleTokens,
    IClock clock)
{
    /// <summary>
    /// Validates the email and password, stores a new account and returns its id. Throws ConflictException when the email is taken.
    /// </summary>
    public async Task<Guid> RegisterAsync(string email, string password, CancellationToken cancellationToken)
    {
        var normalizedEmail = EmailAddress.Normalize(email);
        PasswordPolicy.Validate(password);

        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            Email = normalizedEmail,
            PasswordHash = passwordHasher.Hash(password),
            CreatedAt = clock.UtcNow,
        };

        if (!await users.TryAddAsync(user, cancellationToken))
        {
            throw new ConflictException("An account with this email already exists.");
        }

        return user.Id;
    }

    /// <summary>
    /// Checks the credentials and issues an access token. A wrong email and a wrong password fail the same way.
    /// </summary>
    public async Task<AccessToken> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant(), cancellationToken);
        if (user?.PasswordHash is null || !passwordHasher.Verify(user.PasswordHash, password))
        {
            throw new AuthenticationFailedException();
        }

        return tokenIssuer.Issue(user);
    }

    public async Task<AccessToken> LoginWithGoogleAsync(string idToken, CancellationToken cancellationToken)
    {
        var identity = await googleTokens.VerifyAsync(idToken, cancellationToken)
            ?? throw new AuthenticationFailedException("The Google token is not valid.");

        var user = await users.FindByGoogleSubjectAsync(identity.Subject, cancellationToken)
            ?? await AddGoogleAccountAsync(identity, cancellationToken);

        return tokenIssuer.Issue(user);
    }

    private async Task<UserAccount> AddGoogleAccountAsync(GoogleIdentity identity, CancellationToken cancellationToken)
    {
        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            Email = EmailAddress.Normalize(identity.Email),
            GoogleSubject = identity.Subject,
            CreatedAt = clock.UtcNow,
        };

        if (await users.TryAddAsync(user, cancellationToken))
        {
            return user;
        }

        var linked = await users.FindByGoogleSubjectAsync(identity.Subject, cancellationToken);
        if (linked is not null)
        {
            return linked;
        }

        var existing = await users.FindByEmailAsync(user.Email, cancellationToken);
        if (existing is not null && await users.TryLinkGoogleAsync(existing.Id, identity.Subject, cancellationToken))
        {
            return existing;
        }

        throw new ConflictException("This email is already linked to another Google account.");
    }

    /// <summary>
    /// Deletes the caller's account together with its shares. Repeating it after the account is gone does nothing.
    /// </summary>
    public Task DeleteAccountAsync(Guid userId, CancellationToken cancellationToken) =>
        users.DeleteAsync(userId, cancellationToken);
}
