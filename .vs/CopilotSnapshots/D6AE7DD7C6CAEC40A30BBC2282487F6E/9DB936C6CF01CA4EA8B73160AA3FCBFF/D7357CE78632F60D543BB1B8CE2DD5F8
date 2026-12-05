using ECommerce.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ECommerce.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(p => p.Description)
            .HasMaxLength(2000);

        builder.Property(p => p.Price)
            .HasPrecision(18, 2);

        builder.Property(p => p.StockQuantity)
            .IsRequired();

        builder.HasIndex(p => p.Name);

        builder.HasIndex(p => p.CategoryId);

        builder.HasIndex(p => new { p.IsDeleted, p.CategoryId }).HasFilter("[IsDeleted] = 0");

        builder.HasIndex(p => new { p.IsDeleted, p.Name }).HasFilter("[IsDeleted] = 0");

        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
       builder.Property(p => p.RowVersion)
            .IsRowVersion();
        builder.HasQueryFilter(p => !p.IsDeleted);
    }
}