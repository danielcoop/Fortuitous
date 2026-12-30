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
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    public static ModelBuilder AddFortuitousEconomy(this ModelBuilder modelBuilder, string? idCollation = null)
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

        return modelBuilder.HasOpenings(idCollation);
    }
}
