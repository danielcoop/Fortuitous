using Microsoft.EntityFrameworkCore;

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
    /// <param name="modelBuilder">The model being built.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    public static ModelBuilder AddFortuitousStorage(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<StoredPlayer>(player =>
        {
            player.ToTable("FortuitousPlayers");
            player.HasKey(row => row.PlayerId);
            player.Property(row => row.PlayerId).HasMaxLength(MaximumKeyLength);
            player.Property(row => row.Version).IsConcurrencyToken();
        });

        modelBuilder.Entity<StoredCard>(card =>
        {
            card.ToTable("FortuitousCards");
            card.HasKey(row => new { row.PlayerId, row.CardId });
            card.Property(row => row.PlayerId).HasMaxLength(MaximumKeyLength);
            card.Property(row => row.CardId).HasMaxLength(MaximumKeyLength);
            card.HasOne<StoredPlayer>().WithMany().HasForeignKey(row => row.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoredPityCounter>(counter =>
        {
            counter.ToTable("FortuitousPityCounters");
            counter.HasKey(row => new { row.PlayerId, row.CounterKey });
            counter.Property(row => row.PlayerId).HasMaxLength(MaximumKeyLength);
            counter.Property(row => row.CounterKey).HasMaxLength(MaximumKeyLength);
            counter.HasOne<StoredPlayer>().WithMany().HasForeignKey(row => row.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });

        return modelBuilder;
    }
}
