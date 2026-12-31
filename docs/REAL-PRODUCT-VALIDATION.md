# Validation against a real product

[`examples/10-real-product-validation`](https://github.com/danielcoop/Fortuitous/tree/main/examples/10-real-product-validation) models a *Bloomburrow* Play Booster (Magic: The Gathering, August 2024), opens 200,000 of them, and compares the results with the odds Wizards of the Coast publishes. **Every published figure is reproduced within tolerance.**

- **Card data:** [Scryfall](https://scryfall.com), `set:blb is:booster`. 261 playable printings (81 common, 100 uncommon, 60 rare, 20 mythic) and 20 seasonal full-art basic lands.
- **Pack structure and odds:** ["Collecting Bloomburrow"](https://magic.wizards.com/en/news/feature/collecting-bloomburrow), Wizards of the Coast.

## Results

200,000 packs, seed 20260829:

| Figure | Simulated | Published | Source |
|---|---|---|---|
| The List replaces a common | 1.531% | 1.500% | official |
| Land is spring / summer / autumn / winter | 39.88 / 30.05 / 20.05 / 10.02% | 40 / 30 / 20 / 10% | official |
| ...and foil | 8.00 / 6.01 / 4.02 / 2.05% | 8 / 6 / 4 / 2% | official |
| Foil slot yields a foil | 100.000% | 100% | official |
| Rare slot upgrades to mythic | 14.394% | 14.286% (1 in 7) | widely reported |
| Packs with a duplicate common | 0.000% | 0% | how boosters are printed |

**One thing cannot be checked.** Wizards does not publish which rarities the two wildcard slots produce. The model draws them evenly from every printing and averages 1.63 rares or better per pack, where the published average is 1.48. The real slots must therefore favour lower rarities.

## What modelling a real product needs

**Commons drawn without replacement.** A booster cannot contain the same common twice, because commons are cut from a print sheet. With ordinary independent slots, 23.2% of these packs would contain a repeat: seven slots over 81 commons. Use `WithoutReplacement()` on the pool (ARCHITECTURE §4.1).

**Filters that leave foils out.** A generated foil has its base card's rarity, so filtering on `common` alone matches 162 printings here and not 81. Add `WithoutVariant()` for the base printings. The importer lists every pool entry explicitly, so it does not meet this problem.

**Tags for groups inside a set.** The seasons of the basic lands are tags, and `CardFilter.Tagged` selects them.

**Rarity as the pack uses it, not as the card prints it.** Scryfall lists basic lands as common, but they have a slot of their own. The importer relabels them `land`, a tier off the ladder, so neither the common pool nor a "rare or better" filter can reach them.

**Integer weights.** The published land odds convert to whole numbers over a total of 1,000, with no rounding.

**Published odds compared at the right level.** "1 traditional foil" describes one *slot*. A pack averages 1.2 foils, because a foil land appears in 20% of packs and is published separately.

## What the model leaves out

- **The List's own cards.** The 1.5% replacement is modelled, with a stand-in pool in place of cards from other sets.
- **The token and art card slot.** These could be ordinary printings in a set of their own, but Scryfall's booster list does not include them.
- **Numbered cards.** This product has none, so it says nothing about print runs.
