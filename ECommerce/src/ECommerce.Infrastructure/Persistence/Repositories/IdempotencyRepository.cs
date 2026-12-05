using ECommerce.Application.Interfaces;
using ECommerce.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence.Repositories;

public sealed class IdempotencyRepository(AppDbContext context) : IIdempotencyRepository
{
    public Task<IdempotencyRecord?> GetByKeyAsync(string key, Guid userId, CancellationToken cancellationToken = default) =>
        context.IdempotencyRecords.FirstOrDefaultAsync(
            r => r.Key == key && r.UserId == userId && r.ExpiresAt > DateTime.UtcNow,
            cancellationToken);

    public Task AddAsync(IdempotencyRecord record, CancellationToken cancellationToken = default) =>
        context.IdempotencyRecords.AddAsync(record, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        context.SaveChangesAsync(cancellationToken);
}
