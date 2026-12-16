namespace Unwalked.Domain.Users;

/// <summary>
/// An account used only to publish achievements. Stores no location data.
/// </summary>
public sealed class UserAccount
{
    public const int MaxGoogleSubjectLength = 255;

    public Guid Id { get; set; }

    public required string Email { get; set; }

    /// <summary>
    /// Salted hash of the password, never the password itself. Null when the account signs in with Google.
    /// </summary>
    public string? PasswordHash { get; set; }

    public string? GoogleSubject { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
