using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.PurchaseOrders;

namespace Warehouse.Infrastructure.Persistence.Configurations;

internal sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("goods_receipts");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        // Stored as text, so the table is readable without knowing the enum numbers.
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();

        builder.HasOne<PurchaseOrder>()
            .WithMany()
            .HasForeignKey(r => r.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // Same as order lines: "ReceiptId" is a shadow key the Domain never sees.
        builder.HasMany<GoodsReceiptLine>(r => r.Lines)
            .WithOne()
            .HasForeignKey("ReceiptId").IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}
