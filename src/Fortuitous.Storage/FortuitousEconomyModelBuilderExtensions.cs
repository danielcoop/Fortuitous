using Microsoft.EntityFrameworkCore;

namespace Fortuitous.Storage;

/// <summary>Adds the currency and free-pack tables to a consumer's own <see cref="DbContext"/>.</summary>
public static class FortuitousEconomyModelBuilderExtensions
{
    /// <summary>
    /// Adds <c>FortuitousBalances</c> and <c>FortuitousFreePacks</c>, which hold
    /// <see cref="PlayerSnapshot.Purse"/>, and <c>FortuitousOpenings</c>, which notices an opening sent
    /// twice. Call it from <c>OnModelCreating</c> after
    /// <see cref="FortuitousStorageModelBuilderExtensions.AddFortuitousStorage"/>, then create a migration.
    /// </summary>
    /// <param name="modelBuilder">The model being built.</param>
    /// <param name="idCollation">
    /// The collation for every id column, or null for the database's own. Pass the same one as to
    /// <see cref="FortuitousStorageModelBuilderExtensions.AddFortuitousStorage"/>.
    /// </param>
    /// <param name="keepHistory">
    /// True to add <c>FortuitousPurseHistory</c> too. Every save then records each change to the
    /// player's currency and each free pack used, for <see cref="PlayerStore.FindPurseHistoryAsync"/>.
    /// It only grows, and starts empty: what happened before it was turned on is not in it.
    /// </param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    public static ModelBuilder AddFortuitousEconomy(this ModelBuilder modelBuilder, string? idCollation = null, bool keepHistory = false)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<StoredBalance>(balance =>
        {
            balance.ToTable("FortuitousBalances");
            balance.HasKey(row => new { row.PlayerId, row.CurrencyId });
            balance.Property(row => row.PlayerId).IsId(idCollation);
            balance.Property(row => row.CurrencyId).IsId(idCollation);
            balance.HasOne<StoredPlayer>().WithMany().HasForeignKey(row => row.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoredFreePacks>(supply =>
        {
            supply.ToTable("FortuitousFreePacks");
            supply.HasKey(row => new { row.PlayerId, row.FreePackId });
            supply.Property(row => row.PlayerId).IsId(idCollation);
            supply.Property(row => row.FreePackId).IsId(idCollation);
            supply.HasOne<StoredPlayer>().WithMany().HasForeignKey(row => row.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });

        if (keepHistory)
        {
            modelBuilder.Entity<StoredPurseChange>(change =>
            {
                change.ToTable("FortuitousPurseHistory");
                change.HasKey(row => new { row.PlayerId, row.Version, row.Line });
                change.Property(row => row.PlayerId).IsId(idCollation);
                change.Property(row => row.ItemId).IsId(idCollation);
                change.Property(row => row.OpeningId).HasMaxLength(FortuitousStorageModelBuilderExtensions.MaximumKeyLength);
                change.HasOne<StoredPlayer>().WithMany().HasForeignKey(row => row.PlayerId).OnDelete(DeleteBehavior.Cascade);
            });
        }

        return modelBuilder.HasOpenings(idCollation);
    }
}
