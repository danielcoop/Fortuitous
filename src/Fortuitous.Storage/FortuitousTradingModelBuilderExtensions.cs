using Microsoft.EntityFrameworkCore;

namespace Fortuitous.Storage;

/// <summary>Adds the trading table to a consumer's own <see cref="DbContext"/>.</summary>
public static class FortuitousTradingModelBuilderExtensions
{
    /// <summary>
    /// Adds <c>FortuitousTrades</c>, which notices a trade sent twice, for <see cref="TradeStore"/>.
    /// Call it from <c>OnModelCreating</c> after
    /// <see cref="FortuitousStorageModelBuilderExtensions.AddFortuitousStorage"/>, then create a migration.
    /// </summary>
    /// <param name="modelBuilder">The model being built.</param>
    /// <param name="idCollation">
    /// The collation for every id column, or null for the database's own. Pass the same one as to
    /// <see cref="FortuitousStorageModelBuilderExtensions.AddFortuitousStorage"/>.
    /// </param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    public static ModelBuilder AddFortuitousTrading(this ModelBuilder modelBuilder, string? idCollation = null)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        return modelBuilder.Entity<StoredTrade>(trade =>
        {
            trade.ToTable("FortuitousTrades");
            trade.HasKey(row => row.TradeId);
            trade.Property(row => row.TradeId).IsId(idCollation);
            trade.Property(row => row.FirstPlayerId).IsId(idCollation);
            trade.Property(row => row.SecondPlayerId).IsId(idCollation);
        });
    }
}
