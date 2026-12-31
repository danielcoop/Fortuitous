using Fortuitous.Cards;
using Fortuitous.Economy;
using Fortuitous.Packs;

namespace Fortuitous.Tests.Economy;

/// <summary>
/// Paying for packs. What matters is that nobody is charged without asking, a refusal takes nothing,
/// and the timer neither loses nor invents a free pack.
/// </summary>
public sealed class PurseTests
{
    private static readonly CurrencyId Coins = new("coins");
    private static readonly CurrencyId Gems = new("gems");
    private static readonly FreePackId Shared = new("shared");
    private static readonly DateTimeOffset Noon = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private static readonly PackDefinition Booster = Pack("Booster");
    private static readonly PackDefinition Premium = Pack("Premium");

    private static readonly PriceList Prices = List(FreePackRule.Every(TimeSpan.FromHours(12), holdUpTo: 2));

    [Fact]
    public void Free_packs_go_first_and_then_the_named_currency()
    {
        var purse = Purse.Empty.Add(Coins, 250);

        purse = purse.Pay(Prices, Booster, Noon, Coins).Pay(Prices, Booster, Noon, Coins);
        Assert.Equal(250, purse.BalanceOf(Coins));

        purse = purse.Pay(Prices, Booster, Noon, Coins);
        Assert.Equal(150, purse.BalanceOf(Coins));
    }

    /// <remarks>A second tap on a "free pack" button must not cost anything.</remarks>
    [Fact]
    public void Nothing_is_charged_unless_a_currency_is_named()
    {
        var purse = Purse.Empty.Add(Coins, 1000).Pay(Prices, Booster, Noon).Pay(Prices, Booster, Noon);

        var error = Assert.Throws<NoFreePackException>(() => purse.Pay(Prices, Booster, Noon));

        Assert.Equal(("Booster", Noon.AddHours(12)), (error.PackName, error.NextFreePackAt));
        Assert.Equal(1000, purse.BalanceOf(Coins));
    }

    [Fact]
    public void The_player_chooses_between_prices()
    {
        var purse = Purse.Empty.Add(Coins, 100).Add(Gems, 5).WithFreePacks(new FreePackSupply(Shared, 0, Noon));

        Assert.Equal("100 coins", purse.Pay(Prices, Booster, Noon, Gems).ToString());
        Assert.Equal("5 gems", purse.Pay(Prices, Booster, Noon, Coins).ToString());
        Assert.Equal("100 coins, 5 gems", purse.ToString());
    }

    [Fact]
    public void Too_little_is_refused_and_takes_nothing()
    {
        var purse = Purse.Empty.Add(Coins, 99).WithFreePacks(new FreePackSupply(Shared, 0, Noon));

        var error = Assert.Throws<InsufficientFundsException>(() => purse.Pay(Prices, Booster, Noon, Coins));

        Assert.Equal((Coins, 100L, 99L), (error.Currency, error.Needed, error.Held));
        Assert.Throws<InsufficientFundsException>(() => purse.Spend(Gems, 1));
        Assert.Equal("empty", purse.Spend(Coins, 99).ToString());
    }

    [Fact]
    public void Packs_that_share_a_supply_use_it_together()
    {
        var purse = Purse.Empty.Pay(Prices, Booster, Noon).Pay(Prices, Premium, Noon);

        Assert.Equal(0u, Prices.Quote(purse, Booster, Noon).FreePacks);
        Assert.Equal(0u, Prices.Quote(purse, Premium, Noon).FreePacks);
    }

    [Fact]
    public void A_wrong_currency_is_noticed_even_while_a_free_pack_would_do()
    {
        Assert.Throws<ArgumentException>(() => Purse.Empty.Pay(Prices, Premium, Noon, Coins));
        Assert.Throws<ArgumentException>(() => Purse.Empty.Pay(Prices, Pack("Unpriced"), Noon));
    }

    [Fact]
    public void The_timer_keeps_the_part_already_waited()
    {
        // Both spent at noon. One arrives at midnight, and is spent 11 hours into the next wait.
        var purse = Purse.Empty.Pay(Prices, Booster, Noon).Pay(Prices, Booster, Noon).Pay(Prices, Booster, Noon.AddHours(23));

        Assert.Equal(Noon.AddHours(24), Prices.Quote(purse, Booster, Noon.AddHours(23)).NextFreePackAt);
        Assert.Equal(1u, Prices.Quote(purse, Booster, Noon.AddHours(24)).FreePacks);
    }

    [Fact]
    public void A_full_supply_gathers_nothing_and_the_wait_starts_when_one_is_used()
    {
        var later = Noon.AddDays(30);
        var purse = Purse.Empty.Pay(Prices, Booster, Noon);

        var quote = Prices.Quote(purse, Booster, later);
        Assert.Equal((2u, null), (quote.FreePacks, quote.NextFreePackAt));

        purse = purse.Pay(Prices, Booster, later);
        Assert.Equal(later.AddHours(12), Prices.Quote(purse, Booster, later).NextFreePackAt);
    }

    /// <remarks>
    /// Opens on an irregular schedule for a month, checked against counting minutes one by one. A
    /// calculation that rounded or restarted the timer would drift from the count.
    /// </remarks>
    [Fact]
    public void The_timer_agrees_with_counting_every_minute()
    {
        var purse = Purse.Empty;
        var held = 2;
        var waited = 0;

        for (var minute = 0; minute < 30 * 24 * 60; minute++)
        {
            if (minute > 0 && held < 2 && ++waited == 12 * 60)
            {
                held++;
                waited = 0;
            }

            if (minute % 977 != 0 && minute % 401 != 0)
            {
                continue;
            }

            var now = Noon.AddMinutes(minute);
            Assert.Equal((uint)held, Prices.Quote(purse, Booster, now).FreePacks);

            if (held > 0)
            {
                purse = purse.Pay(Prices, Booster, now);
                held--;
            }
        }
    }

    [Fact]
    public void A_clock_that_goes_backwards_gives_and_takes_nothing()
    {
        var purse = Purse.Empty.Pay(Prices, Booster, Noon);

        Assert.Equal(1u, Prices.Quote(purse, Booster, Noon.AddDays(-5)).FreePacks);

        // Spent "earlier" than the last time seen: the wait still runs from the later one.
        purse = purse.Pay(Prices, Booster, Noon.AddDays(-5));
        Assert.Equal(Noon.AddHours(12), Prices.Quote(purse, Booster, Noon.AddDays(-5)).NextFreePackAt);
    }

    [Fact]
    public void A_daily_supply_refills_at_the_reset_and_does_not_add_up()
    {
        var prices = List(FreePackRule.Daily(2, TimeSpan.FromHours(4)));
        var purse = Purse.Empty.Pay(prices, Booster, Noon).Pay(prices, Booster, Noon);
        var reset = new DateTimeOffset(2026, 12, 31, 4, 0, 0, TimeSpan.Zero);

        Assert.Equal((0u, reset), (prices.Quote(purse, Booster, Noon).FreePacks, prices.Quote(purse, Booster, Noon).NextFreePackAt));
        Assert.Equal(0u, prices.Quote(purse, Booster, reset.AddTicks(-1)).FreePacks);
        Assert.Equal(2u, prices.Quote(purse, Booster, reset).FreePacks);
        Assert.Equal(2u, prices.Quote(purse, Booster, reset.AddDays(9)).FreePacks);

        // The same moment, wherever the player says they are.
        Assert.Equal(0u, prices.Quote(purse, Booster, reset.AddTicks(-1).ToOffset(TimeSpan.FromHours(14))).FreePacks);

        // One used just before the reset, then a full day's worth just after.
        purse = purse.Pay(prices, Booster, reset);
        Assert.Equal(1u, prices.Quote(purse, Booster, reset.AddHours(23)).FreePacks);
        Assert.Equal(2u, prices.Quote(purse, Booster, reset.AddHours(24)).FreePacks);
    }

    [Fact]
    public void A_gift_above_the_limit_is_kept_and_nothing_is_gained_until_it_is_used()
    {
        var purse = Purse.Empty.WithFreePacks(new FreePackSupply(Shared, 4, Noon));

        purse = purse.Pay(Prices, Booster, Noon.AddDays(9));
        Assert.Equal(3u, Prices.Quote(purse, Booster, Noon.AddDays(20)).FreePacks);
    }

    [Fact]
    public void Changing_the_rule_neither_confiscates_nor_backdates()
    {
        var purse = Purse.Empty.Pay(Prices, Booster, Noon);

        Assert.Equal(1u, List(FreePackRule.Every(TimeSpan.FromHours(12), 1)).Quote(purse, Booster, Noon.AddDays(1)).FreePacks);
        Assert.Equal(3u, List(FreePackRule.Every(TimeSpan.FromHours(12), 5)).Quote(purse, Booster, Noon.AddDays(1)).FreePacks);
    }

    [Fact]
    public void The_ends_of_time_do_not_overflow()
    {
        var prices = List(FreePackRule.Every(TimeSpan.MaxValue, 2));
        var daily = List(FreePackRule.Daily(1, TimeSpan.FromHours(4)));
        var purse = Purse.Empty.Pay(prices, Booster, Noon);

        Assert.Equal(DateTimeOffset.MaxValue, prices.Quote(purse, Booster, Noon).NextFreePackAt);

        var last = Purse.Empty.Pay(daily, Booster, DateTimeOffset.MaxValue);
        Assert.Equal(DateTimeOffset.MaxValue, daily.Quote(last, Booster, DateTimeOffset.MaxValue).NextFreePackAt);

        var first = Purse.Empty.Pay(daily, Booster, DateTimeOffset.MinValue);
        Assert.Equal(DateTimeOffset.MinValue.AddHours(4), daily.Quote(first, Booster, DateTimeOffset.MinValue).NextFreePackAt);
    }

    [Fact]
    public void A_bundle_charges_its_own_price_and_leaves_free_packs_alone()
    {
        var purse = Purse.Empty.Add(Coins, 1000);

        Assert.Equal("100 coins", purse.PayForBundle(Prices, Booster, 10, Coins).ToString());
        Assert.Equal(2u, Prices.Quote(purse.PayForBundle(Prices, Booster, 10, Coins), Booster, Noon).FreePacks);
        Assert.Equal(900, Assert.Throws<InsufficientFundsException>(() => Purse.Empty.PayForBundle(Prices, Booster, 10, Coins)).Needed);

        // Neither the wrong size nor the wrong currency is charged as something else.
        Assert.Throws<ArgumentException>(() => purse.PayForBundle(Prices, Booster, 9, Coins));
        Assert.Throws<ArgumentException>(() => purse.PayForBundle(Prices, Booster, 10, Gems));
        Assert.Throws<ArgumentNullException>(() => purse.PayForBundle(null!, Booster, 10, Coins));
    }

    [Fact]
    public void A_bundle_that_makes_no_sense_is_refused()
    {
        static void Declare(Action<PackPriceBuilder> terms) => new PriceListBuilder().Pack(Booster, terms);

        Assert.Throws<ArgumentOutOfRangeException>(() => Declare(pack => pack.Bundle(1, Coins, 100)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Declare(pack => pack.Bundle(10, Coins, 0)));
        Assert.Throws<ArgumentException>(() => Declare(pack => pack.Bundle(10, default, 100)));
        Assert.Throws<ArgumentException>(() => Declare(pack => pack.Bundle(10, Coins, 900).Bundle(10, Coins, 800)));

        // Different sizes and currencies are different bundles, and a bundle alone is a price.
        Declare(pack => pack.Bundle(5, Coins, 475).Bundle(10, Coins, 900).Bundle(10, Gems, 45));
    }

    [Fact]
    public void Shortening_the_wait_moves_the_timer_and_charges_nothing()
    {
        var purse = Purse.Empty.Add(Coins, 7).WithFreePacks(new FreePackSupply(Shared, 0, Noon));

        purse = purse.ShortenWait(Prices, Booster, Noon.AddHours(1), TimeSpan.FromHours(3));
        Assert.Equal((0u, Noon.AddHours(9)), Wait(purse, Noon.AddHours(1)));

        // Eight hours were left. The other two count towards the one after.
        purse = purse.ShortenWait(Prices, Booster, Noon.AddHours(1), TimeSpan.FromHours(10));
        Assert.Equal((1u, Noon.AddHours(11)), Wait(purse, Noon.AddHours(1)));

        // Far more than was left fills it, and no further.
        Assert.Equal((2u, null), Wait(purse.ShortenWait(Prices, Booster, Noon.AddHours(1), TimeSpan.MaxValue), Noon.AddHours(1)));
        Assert.Equal("7 coins", purse.ToString());
    }

    [Fact]
    public void Skipping_the_wait_brings_one_pack_and_starts_the_next_wait()
    {
        var now = Noon.AddHours(5);
        var purse = Purse.Empty.WithFreePacks(new FreePackSupply(Shared, 0, Noon)).SkipWait(Prices, Booster, now);

        Assert.Equal((1u, now.AddHours(12)), Wait(purse, now));
        Assert.Equal((2u, null), Wait(purse.SkipWait(Prices, Booster, now), now));

        // On a clock that has gone backwards it still arrives at once.
        Assert.Equal(1u, Wait(Purse.Empty.WithFreePacks(new FreePackSupply(Shared, 0, Noon)).SkipWait(Prices, Booster, Noon.AddDays(-3)), Noon.AddDays(-3)).Free);
    }

    [Fact]
    public void Skipping_a_daily_wait_brings_the_whole_day_and_tomorrow_still_comes()
    {
        var prices = List(FreePackRule.Daily(2, TimeSpan.FromHours(4)));
        var purse = Purse.Empty.Pay(prices, Booster, Noon).Pay(prices, Booster, Noon);

        // One moment for everybody, so it cannot come nearer for one player.
        Assert.Contains("SkipWait", Assert.Throws<InvalidOperationException>(() => purse.ShortenWait(prices, Booster, Noon, TimeSpan.FromHours(1))).Message);

        purse = purse.SkipWait(prices, Booster, Noon);
        Assert.Equal(2u, prices.Quote(purse, Booster, Noon).FreePacks);
        Assert.Equal(2u, prices.Quote(purse.Pay(prices, Booster, Noon), Booster, Noon.AddHours(16)).FreePacks);
    }

    /// <remarks>
    /// A game charges for this itself, so if nothing happened the player would have paid for
    /// nothing.
    /// </remarks>
    [Fact]
    public void A_wait_that_does_not_exist_cannot_be_shortened()
    {
        var never = new PriceListBuilder().Pack(Booster, pack => pack.Price(Coins, 1)).Build();
        var used = Purse.Empty.Pay(Prices, Booster, Noon);

        Assert.Throws<InvalidOperationException>(() => Purse.Empty.SkipWait(Prices, Booster, Noon));
        Assert.Throws<InvalidOperationException>(() => Purse.Empty.ShortenWait(Prices, Booster, Noon, TimeSpan.FromHours(1)));
        Assert.Throws<InvalidOperationException>(() => used.SkipWait(Prices, Booster, Noon.AddHours(12)));
        Assert.Throws<ArgumentException>(() => Purse.Empty.SkipWait(never, Booster, Noon));
        Assert.Throws<ArgumentOutOfRangeException>(() => used.ShortenWait(Prices, Booster, Noon, TimeSpan.Zero));
        Assert.Throws<ArgumentNullException>(() => used.SkipWait(null!, Booster, Noon));
    }

    [Fact]
    public void A_purse_rebuilt_from_its_parts_is_the_same()
    {
        var purse = Purse.Empty.Add(Gems, 7).Add(Coins, 50).Pay(Prices, Booster, Noon);
        var restored = Purse.From(purse.Balances, purse.FreePacks);

        Assert.Equal("50 coins, 7 gems", restored.ToString());
        Assert.Equal(purse.FreePacks.Select(supply => supply.ToString()), restored.FreePacks.Select(supply => supply.ToString()));
        Assert.Equal("shared: 1 at 2026-12-30 12:00:00Z", Assert.Single(restored.FreePacks).ToString());
    }

    [Fact]
    public void A_purse_that_makes_no_sense_is_refused()
    {
        var supply = new FreePackSupply(Shared, 1, Noon);
        var none = Array.Empty<FreePackSupply>();
        KeyValuePair<CurrencyId, long>[] Balance(params long[] amounts) => amounts.Select(amount => KeyValuePair.Create(Coins, amount)).ToArray();

        Assert.Throws<ArgumentException>(() => Purse.From(Balance(-1), none));
        Assert.Throws<ArgumentException>(() => Purse.From(Balance(1, 2), none));
        Assert.Throws<ArgumentException>(() => Purse.From(Balance(), new[] { supply, supply }));
        Assert.Throws<ArgumentNullException>(() => Purse.From(Balance(), new FreePackSupply[] { null! }));
        Assert.Throws<ArgumentNullException>(() => Purse.From(null!, none));
        Assert.Throws<ArgumentNullException>(() => Purse.From(Balance(), null!));
        Assert.Throws<ArgumentException>(() => new FreePackSupply(default, 1, Noon));
        Assert.Throws<ArgumentNullException>(() => Purse.Empty.WithFreePacks(null!));
    }

    [Fact]
    public void An_amount_that_makes_no_sense_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Purse.Empty.Add(Coins, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Purse.Empty.Add(Coins, -5));
        Assert.Throws<ArgumentOutOfRangeException>(() => Purse.Empty.Add(Coins, 10).Spend(Coins, -5));
        Assert.Throws<ArgumentException>(() => Purse.Empty.Add(default, 1));
        Assert.Throws<OverflowException>(() => Purse.Empty.Add(Coins, long.MaxValue).Add(Coins, 1));
    }

    [Fact]
    public void A_price_list_that_makes_no_sense_is_refused()
    {
        var rule = FreePackRule.Daily(1);

        Assert.Throws<ArgumentException>(() => new PriceListBuilder().Pack(Booster, _ => { }));
        Assert.Throws<ArgumentException>(() => new PriceListBuilder().Pack(Booster, pack => pack.Price(Coins, 1).Price(Coins, 2)));
        Assert.Throws<ArgumentException>(() => new PriceListBuilder().Pack(Booster, pack => pack.Free(Shared).Free(Shared)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PriceListBuilder().Pack(Booster, pack => pack.Price(Coins, 0)));
        Assert.Throws<ArgumentException>(() => new PriceListBuilder().Pack(Booster, pack => pack.Price(Coins, 1)).Pack(Booster, pack => pack.Price(Coins, 1)));
        Assert.Throws<ArgumentException>(() => new PriceListBuilder().FreePacks(Shared, rule).FreePacks(Shared, rule));
        Assert.Contains("shared", Assert.Throws<InvalidOperationException>(() => new PriceListBuilder().Pack(Booster, pack => pack.Free(Shared)).Build()).Message);

        Assert.Throws<ArgumentNullException>(() => new PriceListBuilder().FreePacks(Shared, null!));
        Assert.Throws<ArgumentNullException>(() => new PriceListBuilder().Pack(null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => new PriceListBuilder().Pack(Booster, null!));
        Assert.Throws<ArgumentNullException>(() => Prices.Quote(null!, Booster, Noon));
        Assert.Throws<ArgumentNullException>(() => Prices.Quote(Purse.Empty, null!, Noon));
        Assert.Throws<ArgumentNullException>(() => Purse.Empty.Pay(null!, Booster, Noon));
    }

    [Fact]
    public void A_rule_that_makes_no_sense_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FreePackRule.Every(TimeSpan.Zero, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FreePackRule.Every(TimeSpan.FromHours(1), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => FreePackRule.Daily(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => FreePackRule.Daily(1, TimeSpan.FromHours(24)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FreePackRule.Daily(1, TimeSpan.FromHours(-1)));
    }

    [Fact]
    public void A_price_list_does_not_change_after_it_is_built()
    {
        PackPriceBuilder? kept = null;
        var builder = new PriceListBuilder().Pack(Booster, pack => kept = pack.Price(Coins, 100));
        var prices = builder.Build();

        kept!.Price(Gems, 1).Bundle(2, Gems, 1);
        builder.Pack(Premium, pack => pack.Price(Gems, 1));

        Assert.Equal("0 free, or 100 coins", prices.Quote(Purse.Empty, Booster, Noon).ToString());
        Assert.Throws<ArgumentException>(() => prices.Quote(Purse.Empty, Premium, Noon));
    }

    [Fact]
    public void A_pack_that_is_never_free_says_so()
    {
        var prices = new PriceListBuilder().Pack(Booster, pack => pack.Price(Coins, 100)).Build();

        Assert.Null(Assert.Throws<NoFreePackException>(() => Purse.Empty.Pay(prices, Booster, Noon)).NextFreePackAt);
    }

    [Fact]
    public void Everything_describes_itself()
    {
        Assert.Equal("2 free, or 100 coins, or 5 gems, or 10 for 900 coins", Prices.Quote(Purse.Empty, Booster, Noon).ToString());
        Assert.Equal("one every 12:00:00, up to 2", FreePackRule.Every(TimeSpan.FromHours(12), 2).ToString());
        Assert.Equal("2 a day, from 04:00:00 UTC", FreePackRule.Daily(2, TimeSpan.FromHours(4)).ToString());
    }

    [Fact]
    public void Ids_compare_exactly()
    {
        Assert.True(new CurrencyId("gems") == Gems && new CurrencyId("Gems") != Gems && Gems.Equals((object)new CurrencyId("gems")));
        Assert.True(new FreePackId("shared") == Shared && new FreePackId("Shared") != Shared && Shared.Equals((object)new FreePackId("shared")));
        Assert.Equal(Gems.GetHashCode(), new CurrencyId("gems").GetHashCode());
        Assert.Equal(Shared.GetHashCode(), new FreePackId("shared").GetHashCode());
        Assert.Throws<ArgumentException>(() => new CurrencyId(" gems"));
        Assert.Throws<ArgumentException>(() => new FreePackId(" "));
        Assert.Throws<ArgumentNullException>(() => new CurrencyId(null!));
    }

    private static (uint Free, DateTimeOffset? Next) Wait(Purse purse, DateTimeOffset now)
    {
        var quote = Prices.Quote(purse, Booster, now);
        return (quote.FreePacks, quote.NextFreePackAt);
    }

    private static PriceList List(FreePackRule rule) => new PriceListBuilder()
        .FreePacks(Shared, rule)
        .Pack(Booster, pack => pack.Free(Shared).Price(Coins, 100).Price(Gems, 5).Bundle(10, Coins, 900))
        .Pack(Premium, pack => pack.Free(Shared).Price(Gems, 20))
        .Build();

    private static PackDefinition Pack(string name)
    {
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder("common")
            .AddSet("base", "Base", set => set.AddCard("moth", "Moth", "common"))
            .Build();
        var builder = new PackDefinitionBuilder(catalogue, name);
        return builder.AddSlot("only", builder.Pool("all", CardFilter.Any.Rarity(new Rarity("common")))).Build();
    }
}
