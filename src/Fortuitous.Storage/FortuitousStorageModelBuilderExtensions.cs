using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortuitous.Storage;

/// <summary>Adds the player tables to a consumer's own <see cref="DbContext"/>.</summary>
public static class FortuitousStorageModelBuilderExtensions
{
    // Every key column has to fit an index. The tightest common limit is SQL Server's 900 bytes for
    // a clustered key, and two 128-character columns take 512.
    internal const int MaximumKeyLength = 128;

    /// <summary>
    /// Adds three tables: <c>FortuitousPlayers</c>, <c>FortuitousCards</c> and
    /// <c>FortuitousPityCounters</c>. Call it from <c>OnModelCreating</c>, then create a migration.
    /// </summary>
    /// <remarks>
    /// Fortuitous compares ids exactly, and MySQL and SQL Server by default do not: <c>Ada</c> and
    /// <c>ada</c> would be one player. On those, name a collation that is exact, such as
    /// <c>utf8mb4_0900_bin</c> or <c>Latin1_General_BIN2</c>. SQLite and PostgreSQL need nothing.
    /// </remarks>
    /// <param name="modelBuilder">The model being built.</param>
    /// <param name="idCollation">The collation for every id column, or null for the database's own.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    public static ModelBuilder AddFortuitousStorage(this ModelBuilder modelBuilder, string? idCollation = null)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<StoredPlayer>(player =>
        {
            player.ToTable("FortuitousPlayers");
            player.HasKey(row => row.PlayerId);
            Id(player.Property(row => row.PlayerId));
            player.Property(row => row.Version).IsConcurrencyToken();
        });

        modelBuilder.Entity<StoredCard>(card =>
        {
            card.ToTable("FortuitousCards");
            card.HasKey(row => new { row.PlayerId, row.CardId });
            Id(card.Property(row => row.PlayerId));
            Id(card.Property(row => row.CardId));
            card.HasOne<StoredPlayer>().WithMany().HasForeignKey(row => row.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoredPityCounter>(counter =>
        {
            counter.ToTable("FortuitousPityCounters");
            counter.HasKey(row => new { row.PlayerId, row.CounterKey });
            Id(counter.Property(row => row.PlayerId));
            Id(counter.Property(row => row.CounterKey));
            counter.HasOne<StoredPlayer>().WithMany().HasForeignKey(row => row.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });

        return modelBuilder;

        void Id(PropertyBuilder<string> column)
        {
            column.HasMaxLength(MaximumKeyLength);

            if (idCollation is not null)
            {
                column.UseCollation(idCollation);
            }
        }
    }
}
