using Microsoft.EntityFrameworkCore;

namespace Unwalked.Infrastructure.Persistence;

internal static class DbContextExtensions
{
    public static async Task<bool> TryAddAsync<TEntity>(
        this DbContext db,
        TEntity entity,
        Func<DbUpdateException, bool> isRejection,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        var entry = db.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (isRejection(exception))
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }
}
