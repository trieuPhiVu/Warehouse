using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain;
using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.Stock;

namespace Warehouse.Infrastructure.Persistence.Configurations;

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.BatchNumber).HasMaxLength(GoodsReceipt.BatchNumberMaxLength).IsRequired();
        builder.Property(m => m.BestBeforeDate).IsRequired();
        builder.Property(m => m.QuantityDelta).IsRequired();
        builder.Property(m => m.CreatedAt).IsRequired();

        builder.HasOne<Article>()
            .WithMany()
            .HasForeignKey(m => m.ArticleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<GoodsReceipt>()
            .WithMany()
            .HasForeignKey(m => m.ReceiptId)
            .OnDelete(DeleteBehavior.Restrict);

        // A receipt can reach the ledger only once per article and batch, even if two
        // requests both read it as a draft.
        builder.HasIndex(m => new { m.ReceiptId, m.ArticleId, m.BatchNumber }).IsUnique();
    }
}
