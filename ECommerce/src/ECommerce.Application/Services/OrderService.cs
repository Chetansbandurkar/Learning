using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces;
using ECommerce.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Application.Services;

public sealed class OrderService(
    IOrderRepository orderRepository,
    IProductRepository productRepository,
    IIdempotencyRepository idempotencyRepository,
    IUnitOfWork unitOfWork) : IOrderService
{
    public async Task<OrderResponse> CreateAsync(
        Guid userId,
        CreateOrderRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (!request.Items.Any())
            throw new InvalidOperationException("Order must contain at least one item.");

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await idempotencyRepository.GetByKeyAsync(idempotencyKey, userId, cancellationToken);
            if (existing is not null)
            {
                var cached = System.Text.Json.JsonSerializer.Deserialize<OrderResponse>(existing.ResponseData);
                return cached ?? throw new InvalidOperationException("Cached response is corrupted.");
            }
        }

        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await productRepository.Query()
            .Where(p => productIds.Contains(p.Id))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var productMap = products.ToDictionary(p => p.Id);
        decimal totalPrice = 0;
        var items = new List<OrderItem>();

        foreach (var itemRequest in request.Items)
        {
            if (!productMap.TryGetValue(itemRequest.ProductId, out var product))
                throw new KeyNotFoundException($"Product {itemRequest.ProductId} not found.");

            if (product.StockQuantity < itemRequest.Quantity)
                throw new InvalidOperationException(
                    $"Insufficient stock for product '{product.Name}'. Available: {product.StockQuantity}, Requested: {itemRequest.Quantity}.");

            totalPrice += product.Price * itemRequest.Quantity;
            items.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                ProductId = itemRequest.ProductId,
                Quantity = itemRequest.Quantity,
                UnitPrice = product.Price
            });
        }

        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Status = "Confirmed",
            TotalPrice = totalPrice,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IdempotencyKey = idempotencyKey,
            Items = items
        };

        await orderRepository.AddAsync(order, cancellationToken);

        foreach (var product in products)
        {
            var quantityOrdered = request.Items
                .Where(i => i.ProductId == product.Id)
                .Sum(i => i.Quantity);
            product.StockQuantity -= quantityOrdered;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var response = MapToResponse(order);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var record = new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                Key = idempotencyKey,
                UserId = userId,
                ResponseData = System.Text.Json.JsonSerializer.Serialize(response),
                StatusCode = 201,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            };
            await idempotencyRepository.AddAsync(record, cancellationToken);
            await idempotencyRepository.SaveChangesAsync(cancellationToken);
        }

        return response;
    }

    public async Task<OrderResponse?> GetByIdAsync(Guid orderId, Guid userId, CancellationToken cancellationToken = default)
    {
        var order = await orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order is null || order.UserId != userId)
            return null;
        return MapToResponse(order);
    }

    public async Task<(IReadOnlyList<OrderResponse> Items, int TotalCount)> GetCustomerOrdersAsync(
        Guid userId,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var orders = await orderRepository.GetCustomerOrdersAsync(userId, page, pageSize, cancellationToken);
        var total = await orderRepository.CountCustomerOrdersAsync(userId, cancellationToken);
        return (orders.Select(MapToResponse).ToList(), total);
    }

    private static OrderResponse MapToResponse(Order order) => new()
    {
        Id = order.Id,
        Status = order.Status,
        TotalPrice = order.TotalPrice,
        CreatedAt = order.CreatedAt,
        Items = order.Items.Select(item => new OrderItemResponse
        {
            Id = item.Id,
            ProductId = item.ProductId,
            ProductName = item.Product.Name,
            Quantity = item.Quantity,
            UnitPrice = item.UnitPrice
        }).ToList()
    };
}
