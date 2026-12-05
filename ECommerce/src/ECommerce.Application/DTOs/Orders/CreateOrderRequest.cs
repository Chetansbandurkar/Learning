using System.ComponentModel.DataAnnotations;

namespace ECommerce.Application.DTOs.Orders;

public sealed class CreateOrderItemRequest
{
    [Required]
    public Guid ProductId { get; set; }

    [Range(1, 10000)]
    public int Quantity { get; set; }
}

public sealed class CreateOrderRequest
{
    [Required]
    public IReadOnlyList<CreateOrderItemRequest> Items { get; set; } = [];
}
