using Microsoft.EntityFrameworkCore;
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

    public Task<bool> TryAddAsync(UserAccount user, CancellationToken cancellationToken) =>
        db.TryAddAsync(user, PostgresErrors.IsUniqueViolation, cancellationToken);

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Users.Where(user => user.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
}
