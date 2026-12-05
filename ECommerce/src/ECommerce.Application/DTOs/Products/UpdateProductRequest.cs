namespace ECommerce.Application.DTOs.Products;

using System.ComponentModel.DataAnnotations;

public class UpdateProductRequest
{
    [Required, StringLength(200, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    [Required]
    public Guid CategoryId { get; set; }

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}