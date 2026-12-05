using ECommerce.Application.DTOs.Orders;

namespace ECommerce.Application.Interfaces;

public interface IOrderService
{
    Task<OrderResponse> CreateAsync(Guid userId, CreateOrderRequest request, string? idempotencyKey = null, CancellationToken cancellationToken = default);
    Task<OrderResponse?> GetByIdAsync(Guid orderId, Guid userId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<OrderResponse> Items, int TotalCount)> GetCustomerOrdersAsync(Guid userId, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default);
}
