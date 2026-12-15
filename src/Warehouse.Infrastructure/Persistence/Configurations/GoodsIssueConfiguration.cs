using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain;
using Warehouse.Domain.GoodsIssues;
using Warehouse.Domain.GoodsReceipts;

namespace Warehouse.Infrastructure.Persistence.Configurations;

// No status column: an issue is created and issued in one step, so there is nothing to track.
internal sealed class GoodsIssueConfiguration : IEntityTypeConfiguration<GoodsIssue>
{
    public void Configure(EntityTypeBuilder<GoodsIssue> builder)
    {
        builder.ToTable("goods_issues");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.CustomerName).IsRequired();
        builder.Property(i => i.CreatedAt).IsRequired();

        // "IssueId" is a shadow key the Domain never sees, as for receipt lines.
        builder.HasMany<GoodsIssueLine>(i => i.Lines)
            .WithOne()
            .HasForeignKey("IssueId").IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}

// The line is a record without an id of its own, so its key is a shadow property too.
internal sealed class GoodsIssueLineConfiguration : IEntityTypeConfiguration<GoodsIssueLine>
{
    public void Configure(EntityTypeBuilder<GoodsIssueLine> builder)
    {
        builder.ToTable("goods_issue_lines", table => table.HasCheckConstraint(
            "ck_goods_issue_lines_quantity", "quantity > 0"));
        builder.Property<Guid>("Id");
        builder.HasKey("Id");
        builder.Property(l => l.Quantity).IsRequired();
        builder.Property(l => l.BatchNumber).HasMaxLength(GoodsReceipt.BatchNumberMaxLength).IsRequired();
        builder.Property(l => l.BestBeforeDate).IsRequired();

        builder.HasOne<Article>()
            .WithMany()
            .HasForeignKey(l => l.ArticleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
