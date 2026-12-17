using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain;
using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.Reservations;

namespace Warehouse.Infrastructure.Persistence.Configurations;

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("reservations");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();

        // Availability reads "active reservations of these articles", so index exactly that.
        builder.HasIndex(r => new { r.ArticleId, r.Status });

        builder.HasOne<Article>()
            .WithMany()
            .HasForeignKey(r => r.ArticleId)
            .OnDelete(DeleteBehavior.Restrict);

        // "ReservationId" is a shadow key the Domain never sees, as for issue lines.
        builder.HasMany<ReservationLine>(r => r.Lines)
            .WithOne()
            .HasForeignKey("ReservationId").IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ReservationLineConfiguration : IEntityTypeConfiguration<ReservationLine>
{
    public void Configure(EntityTypeBuilder<ReservationLine> builder)
    {
        builder.ToTable("reservation_lines", table => table.HasCheckConstraint(
            "ck_reservation_lines_quantity", "quantity > 0"));
        builder.Property<Guid>("Id");
        builder.HasKey("Id");
        builder.Property(l => l.Quantity).IsRequired();
        builder.Property(l => l.BatchNumber).HasMaxLength(GoodsReceipt.BatchNumberMaxLength).IsRequired();
        builder.Property(l => l.BestBeforeDate).IsRequired();

        // A batch is (batch number, best-before date), as in the ledger: one line per batch.
        builder.HasIndex("ReservationId", nameof(ReservationLine.BatchNumber), nameof(ReservationLine.BestBeforeDate))
            .IsUnique();
    }
}
