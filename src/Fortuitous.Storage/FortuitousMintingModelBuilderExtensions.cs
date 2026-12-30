using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortuitous.Storage;

/// <summary>Adds the numbered-copy tables to a consumer's own <see cref="DbContext"/>.</summary>
public static class FortuitousMintingModelBuilderExtensions
{
    /// <summary>
    /// Adds three tables: <c>FortuitousPrintRuns</c>, <c>FortuitousOpenings</c> and
    /// <c>FortuitousCopies</c>, for <see cref="CopyStore"/>. Call it from <c>OnModelCreating</c>, then create a migration.
    /// </summary>
    /// <remarks>
    /// Fortuitous compares ids exactly, and MySQL and SQL Server by default do not. On those, name a
    /// collation that is exact, such as <c>utf8mb4_0900_bin</c> or <c>Latin1_General_BIN2</c>. SQLite
    /// and PostgreSQL need nothing.
    /// </remarks>
    /// <param name="modelBuilder">The model being built.</param>
    /// <param name="idCollation">The collation for every id column, or null for the database's own.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    public static ModelBuilder AddFortuitousMinting(this ModelBuilder modelBuilder, string? idCollation = null)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<StoredPrintRun>(run =>
        {
            run.ToTable("FortuitousPrintRuns");
            run.HasKey(row => row.CardId);
            Id(run.Property(row => row.CardId));
            run.Property(row => row.ShuffleKey).HasMaxLength(NumberShuffle.KeyLength);
        });

        modelBuilder.Entity<StoredOpening>(opening =>
        {
            opening.ToTable("FortuitousOpenings");
            opening.HasKey(row => row.OpeningId);
            Id(opening.Property(row => row.OpeningId));
            Id(opening.Property(row => row.PlayerId));
        });

        modelBuilder.Entity<StoredCopy>(copy =>
        {
            copy.ToTable("FortuitousCopies");

            // The last line of defence: whatever else goes wrong, no number exists twice.
            copy.HasKey(row => new { row.CardId, row.Number });
            Id(copy.Property(row => row.CardId));
            Id(copy.Property(row => row.PlayerId));
            Id(copy.Property(row => row.OpeningId));
            copy.HasIndex(row => row.PlayerId);
            copy.HasIndex(row => new { row.OpeningId, row.Position }).IsUnique();
            copy.HasOne<StoredPrintRun>().WithMany().HasForeignKey(row => row.CardId).OnDelete(DeleteBehavior.Restrict);
            copy.HasOne<StoredOpening>().WithMany().HasForeignKey(row => row.OpeningId).OnDelete(DeleteBehavior.Restrict);
        });

        return modelBuilder;

        void Id(PropertyBuilder<string> column)
        {
            column.HasMaxLength(FortuitousStorageModelBuilderExtensions.MaximumKeyLength);

            if (idCollation is not null)
            {
                column.UseCollation(idCollation);
            }
        }
    }
}
