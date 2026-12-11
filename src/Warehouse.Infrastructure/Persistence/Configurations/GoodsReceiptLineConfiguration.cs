using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain;
using Warehouse.Domain.GoodsReceipts;

namespace Warehouse.Infrastructure.Persistence.Configurations;

internal sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> builder)
    {
        builder.ToTable("goods_receipt_lines", table => table.HasCheckConstraint(
            "ck_goods_receipt_lines_quantity_received", "quantity_received > 0"));
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.QuantityReceived).IsRequired();
        builder.Property(l => l.BatchNumber).HasMaxLength(GoodsReceipt.BatchNumberMaxLength).IsRequired();
        builder.Property(l => l.BestBeforeDate).IsRequired();

        builder.HasOne<Article>()
            .WithMany()
            .HasForeignKey(l => l.ArticleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
