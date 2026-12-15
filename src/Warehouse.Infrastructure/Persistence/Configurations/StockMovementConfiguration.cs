using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain;
using Warehouse.Domain.GoodsIssues;
using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.Stock;

namespace Warehouse.Infrastructure.Persistence.Configurations;

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        // ADR-005: every row has exactly one source, matching its type. The database
        // enforces it too, so even raw SQL cannot write a row with both ids or none.
        builder.ToTable("stock_movements", table => table.HasCheckConstraint(
            "ck_stock_movements_one_source",
            "(type = 'Receipt' AND receipt_id IS NOT NULL AND issue_id IS NULL) " +
            "OR (type = 'Issue' AND issue_id IS NOT NULL AND receipt_id IS NULL)"));
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        // Text, like the receipt status. The default means "Receipt": rows from before S07
        // and the raw SQL inserts of older tests are receipts.
        builder.Property(m => m.Type)
            .HasConversion<string>()
            .HasMaxLength(10)
            .HasDefaultValue(StockMovementType.Receipt)
            .IsRequired();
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

        builder.HasOne<GoodsIssue>()
            .WithMany()
            .HasForeignKey(m => m.IssueId)
            .OnDelete(DeleteBehavior.Restrict);

        // A receipt can reach the ledger only once per article and batch, even if two
        // requests both read it as a draft. Rows without a receipt are not covered: PostgreSQL
        // treats NULLs as different, so issue rows get their own index below.
        builder.HasIndex(m => new { m.ReceiptId, m.ArticleId, m.BatchNumber }).IsUnique();

        // One issue takes from a batch of an article at most once (lines are merged per article).
        builder.HasIndex(m => new { m.IssueId, m.ArticleId, m.BatchNumber }).IsUnique();
    }
}
