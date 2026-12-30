using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortuitous.Storage;

/// <summary>What more than one of the public model methods needs.</summary>
internal static class ModelParts
{
    /// <summary>The openings table, which numbering and saving share. Adding it twice is harmless.</summary>
    internal static ModelBuilder HasOpenings(this ModelBuilder modelBuilder, string? idCollation) =>
        modelBuilder.Entity<StoredOpening>(opening =>
        {
            opening.ToTable("FortuitousOpenings");
            opening.HasKey(row => row.OpeningId);
            opening.Property(row => row.OpeningId).IsId(idCollation);
            opening.Property(row => row.PlayerId).IsId(idCollation);
        });

    internal static void IsId(this PropertyBuilder<string> column, string? collation)
    {
        column.HasMaxLength(FortuitousStorageModelBuilderExtensions.MaximumKeyLength);

        if (collation is not null)
        {
            column.UseCollation(collation);
        }
    }
}
