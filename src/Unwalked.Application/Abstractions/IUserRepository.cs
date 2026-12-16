using Unwalked.Domain.Users;

namespace Unwalked.Application.Abstractions;

/// <summary>
/// Storage of user accounts.
/// </summary>
public interface IUserRepository
{
    /// <summary>
    /// Returns the account with this normalised email, or null.
    /// </summary>
    Task<UserAccount?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<UserAccount?> FindByGoogleSubjectAsync(string subject, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the account. Returns false when the email or the Google account is already taken.
    /// </summary>
    Task<bool> TryAddAsync(UserAccount user, CancellationToken cancellationToken);

    /// <summary>
    /// Links the Google account and drops the password. Returns false when the account is already linked or the Google account belongs to another one.
    /// </summary>
    Task<bool> TryLinkGoogleAsync(Guid id, string subject, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the account and, through the database, its shares. Returns false when it no longer exists.
    /// </summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
