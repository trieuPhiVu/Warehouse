using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain;

namespace Warehouse.Infrastructure.Persistence.Configurations;

internal sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("suppliers");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();

        // Fake sample data (Domain-Lebensmittel.md). Fixed ids keep the migration
        // deterministic: HasData needs the key, and later slices can refer to them.
        builder.HasData(
            new Supplier { Id = new Guid("11111111-0000-0000-0000-000000000001"), Name = "Molkerei Weidenhof GmbH" },
            new Supplier { Id = new Guid("11111111-0000-0000-0000-000000000002"), Name = "Mühle Rheintal GmbH" });
    }
}
