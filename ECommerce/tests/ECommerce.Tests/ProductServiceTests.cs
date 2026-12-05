using ECommerce.Application.DTOs.Products;
using ECommerce.Application.Interfaces;
using ECommerce.Application.Services;
using ECommerce.Domain.Entities;
using Moq;
using Xunit;

namespace ECommerce.Tests;

public sealed class ProductServiceTests
{
    [Fact]
    public async Task CreateAsync_WithValidRequest_ReturnsProductResponse()
    {
        // Arrange
        var productRepository = new Mock<IProductRepository>();
        var categoryRepository = new Mock<ICategoryRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();

        var category = new Category { Id = Guid.NewGuid(), Name = "Electronics" };
        var request = new CreateProductRequest
        {
            Name = "Laptop",
            Description = "High-performance laptop",
            Price = 1500,
            StockQuantity = 10,
            CategoryId = category.Id
        };

        categoryRepository
            .Setup(r => r.GetByIdAsync(category.Id))
            .ReturnsAsync(category);

        var service = new ProductService(productRepository.Object, categoryRepository.Object, unitOfWork.Object);

        // Act
        var result = await service.CreateAsync(request);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Laptop", result.Name);
        Assert.Equal(category.Name, result.CategoryName);
        unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithMissingCategory_ThrowsKeyNotFoundException()
    {
        // Arrange
        var productRepository = new Mock<IProductRepository>();
        var categoryRepository = new Mock<ICategoryRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();

        var request = new CreateProductRequest
        {
            Name = "Laptop",
            CategoryId = Guid.NewGuid()
        };

        categoryRepository
            .Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Category?)null);

        var service = new ProductService(productRepository.Object, categoryRepository.Object, unitOfWork.Object);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateAsync(request));
    }
}
