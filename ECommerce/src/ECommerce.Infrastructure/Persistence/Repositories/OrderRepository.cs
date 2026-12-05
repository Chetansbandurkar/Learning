using ECommerce.Application.Interfaces;
using ECommerce.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence.Repositories;

public sealed class OrderRepository(AppDbContext context) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Orders.Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<IReadOnlyList<Order>> GetCustomerOrdersAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken = default) =>
        context.Orders.Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .ToListAsync(cancellationToken)
            .ContinueWith(t => (IReadOnlyList<Order>)t.Result, cancellationToken);

    public Task<int> CountCustomerOrdersAsync(Guid userId, CancellationToken cancellationToken = default) =>
        context.Orders.CountAsync(o => o.UserId == userId, cancellationToken);

    public Task AddAsync(Order order, CancellationToken cancellationToken = default) =>
        context.Orders.AddAsync(order, cancellationToken).AsTask();
}
