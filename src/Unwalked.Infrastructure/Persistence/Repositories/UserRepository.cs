using Microsoft.EntityFrameworkCore;
using Npgsql;
using Unwalked.Application.Abstractions;
using Unwalked.Domain.Users;

namespace Unwalked.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of account storage. A taken email is caught by the unique index.
/// </summary>
public sealed class UserRepository(UnwalkedDbContext db) : IUserRepository
{
    public Task<UserAccount?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Email == normalizedEmail, cancellationToken);

    public Task<UserAccount?> FindByGoogleSubjectAsync(string subject, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.GoogleSubject == subject, cancellationToken);

    public Task<bool> TryAddAsync(UserAccount user, CancellationToken cancellationToken) =>
        db.TryAddAsync(user, PostgresErrors.IsUniqueViolation, cancellationToken);

    public async Task<bool> TryLinkGoogleAsync(Guid id, string subject, CancellationToken cancellationToken)
    {
        try
        {
            return await db.Users
                .Where(user => user.Id == id && user.GoogleSubject == null)
                .ExecuteUpdateAsync(set => set.SetProperty(user => user.GoogleSubject, subject).SetProperty(user => user.PasswordHash, (string?)null), cancellationToken) > 0;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return false;
        }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Users.Where(user => user.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
}
