using Unwalked.Application.Abstractions;
using Unwalked.Application.Sharing;
using Unwalked.Domain.Sharing;

namespace Unwalked.UnitTests.Fakes;

public sealed class InMemoryShareRepository : IShareRepository
{
    public Dictionary<Guid, AchievementShare> Shares { get; } = [];

    public HashSet<Guid> DeletedOwners { get; } = [];

    public Task<bool> TryAddAsync(AchievementShare share, CancellationToken cancellationToken)
    {
        if (DeletedOwners.Contains(share.OwnerId))
        {
            return Task.FromResult(false);
        }

        Shares.Add(share.Id, share);
        return Task.FromResult(true);
    }

    public Task<AchievementShare?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Shares.GetValueOrDefault(id));

    public Task<ShareDetails?> FindDetailsAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Shares.TryGetValue(id, out var share)
            ? new ShareDetails(share.Id, share.AchievementName, share.AchievedOn, share.ImageContentType, share.CreatedAt)
            : null);

    public Task<bool> DeleteOwnedAsync(Guid id, Guid ownerId, CancellationToken cancellationToken)
    {
        var owned = Shares.TryGetValue(id, out var share) && share.OwnerId == ownerId;
        return Task.FromResult(owned && Shares.Remove(id));
    }
}
