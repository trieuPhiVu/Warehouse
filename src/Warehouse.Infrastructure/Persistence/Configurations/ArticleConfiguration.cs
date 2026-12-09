using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Warehouse.Domain;

namespace Warehouse.Infrastructure.Persistence.Configurations;

internal sealed class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> builder)
    {
        builder.ToTable("articles");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Number).HasMaxLength(20).IsRequired();
        builder.Property(a => a.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(a => a.Number).IsUnique();

        // Fake sample data (Domain-Lebensmittel.md); fixed ids, see SupplierConfiguration.
        builder.HasData(
            new Article { Id = new Guid("22222222-0000-0000-0000-000000200101"), Number = "200101", Name = "Naturjoghurt 500 g" },
            new Article { Id = new Guid("22222222-0000-0000-0000-000000200102"), Number = "200102", Name = "Vollmilch 1 l" },
            new Article { Id = new Guid("22222222-0000-0000-0000-000000200301"), Number = "200301", Name = "Butter 250 g" },
            new Article { Id = new Guid("22222222-0000-0000-0000-000000200201"), Number = "200201", Name = "Weizenmehl Type 405, 1 kg" },
            new Article { Id = new Guid("22222222-0000-0000-0000-000000200202"), Number = "200202", Name = "Haferflocken 500 g" });
    }
}
