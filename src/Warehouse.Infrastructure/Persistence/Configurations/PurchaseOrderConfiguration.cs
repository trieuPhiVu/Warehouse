using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain;
using Warehouse.Domain.PurchaseOrders;

namespace Warehouse.Infrastructure.Persistence.Configurations;

internal sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        builder.ToTable("purchase_orders");
        builder.HasKey(o => o.Id);
        // Domain creates the Guid itself, so EF must not expect the database to do it.
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Number).HasMaxLength(PurchaseOrder.NumberMaxLength).IsRequired();
        builder.Property(o => o.CreatedAt).IsRequired();
        // Last line of defence when two requests create the same number at once.
        builder.HasIndex(o => o.Number).IsUnique();

        // The aggregate only holds SupplierId, so the relationship has no navigation property.
        builder.HasOne<Supplier>()
            .WithMany()
            .HasForeignKey(o => o.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        // A line cannot exist without its order; "OrderId" is a shadow key, so Domain never sees it.
        builder.HasMany<PurchaseOrderLine>(o => o.Lines)
            .WithOne()
            .HasForeignKey("OrderId").IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}
