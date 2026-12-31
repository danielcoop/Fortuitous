#!/usr/bin/env python3
"""Regenerates bloomburrow.json from Scryfall.

Run:  python import-scryfall.py

The output is checked in, so the example runs without the network. This script shows where the
content came from, and can produce it again.

What it does
------------
Scryfall is queried for `set:blb is:booster`, the printings that appear in a Bloomburrow
Play Booster. Those become a Fortuitous content document (schema version 1).

Two choices (see also docs/REAL-PRODUCT-VALIDATION.md):

1. Basic lands are relabelled from Scryfall's "common" to "land". They are printed as
   common, but a Play Booster draws them in a slot of their own and never from the common
   slots. Fortuitous treats rarity as a label, so this is allowed. It also keeps basics off
   the rarity ladder, so a "rare or better" filter never matches them.

2. Every pool is written as a list of entries, even where a filter would be shorter.
   Foils are separate printings (ARCHITECTURE 2.2) and a generated foil inherits its base
   card's rarity, so a filter for `rarities: ["common"]` matches the foil printings too. A
   filter can exclude them with `WithoutVariant()`; listing the entries shows exactly what
   each pool holds.
"""

import json
import subprocess
import time
from collections import OrderedDict

SET_CODE = "blb"
SET_NAME = "Bloomburrow"
USER_AGENT = "Fortuitous-Example/1.0"

# Seasonal full-art basics, collector numbers 262-281: five basics, four seasons each, in
# collector-number order. Wizards publishes how often each season appears; those weights are in the
# pack definition below.
SEASONS = ["spring", "summer", "autumn", "winter"]


def scryfall(url, out):
    subprocess.run(
        ["curl", "-s", "-m", "30", "-A", USER_AGENT, "-H", "Accept: application/json", url, "-o", out],
        check=True,
    )
    return json.load(open(out, encoding="utf-8"))


def fetch(query):
    url = f"https://api.scryfall.com/cards/search?q={query}&unique=prints&order=set"
    cards, page = [], 0
    while url:
        data = scryfall(url, f".scryfall-page-{page}.json")
        cards.extend(data["data"])
        url = data.get("next_page")
        page += 1
        time.sleep(0.15)
    return cards


def card_id(card):
    return f"{SET_CODE}-{card['collector_number']}"


def main():
    booster = fetch("set%3Ablb%20is%3Abooster")
    basics = [c for c in fetch("set%3Ablb%20t%3Abasic") if c.get("full_art")]

    playables = [c for c in booster if "Basic Land" not in c.get("type_line", "")]
    playables.sort(key=lambda c: int(c["collector_number"]))
    basics.sort(key=lambda c: int(c["collector_number"]))

    cards = []

    # Playable cards, each declaring its foil printing. The variant generator expands them.
    for c in playables:
        cards.append(OrderedDict([
            ("id", card_id(c)),
            ("name", c["name"]),
            ("rarity", c["rarity"]),
            ("variants", [OrderedDict([("variant", "foil")])]),
        ]))

    # Seasonal basics. Relabelled "land": see the module docstring.
    for index, c in enumerate(basics):
        cards.append(OrderedDict([
            ("id", card_id(c)),
            ("name", c["name"]),
            ("rarity", "land"),
            ("tags", [SEASONS[index % 4]]),
            ("variants", [OrderedDict([("variant", "foil")])]),
        ]))

    by_rarity = {r: [card_id(c) for c in playables if c["rarity"] == r]
                 for r in ("common", "uncommon", "rare", "mythic")}
    all_playable = [card_id(c) for c in playables]
    basic_ids = [card_id(c) for c in basics]

    document = OrderedDict([
        ("schemaVersion", 1),
        ("rarityLadder", ["common", "uncommon", "rare", "mythic"]),
        ("sets", [OrderedDict([("id", SET_CODE), ("name", SET_NAME), ("cards", cards)])]),
        ("packs", [play_booster(by_rarity, all_playable, basic_ids)]),
    ])

    with open("bloomburrow.json", "w", encoding="utf-8", newline="\n") as f:
        json.dump(document, f, indent=2, ensure_ascii=False)
        f.write("\n")

    print(f"{len(playables)} playable printings ({ {r: len(v) for r, v in by_rarity.items()} })")
    print(f"{len(basics)} seasonal basics")
    print(f"{len(cards)} declared cards, {len(cards) * 2} after foil expansion")


def entries(ids, weight=None):
    out = []
    for i in ids:
        entry = OrderedDict([("card", i)])
        if weight is not None:
            entry["weight"] = weight
        out.append(entry)
    return out


def play_booster(by_rarity, all_playable, basic_ids):
    """The Bloomburrow Play Booster, as published in 'Collecting Bloomburrow'."""

    pools = [
        OrderedDict([("name", "blb:common"), ("entries", entries(by_rarity["common"]))]),
        OrderedDict([("name", "blb:uncommon"), ("entries", entries(by_rarity["uncommon"]))]),
        OrderedDict([("name", "blb:rare"), ("entries", entries(by_rarity["rare"]))]),
        OrderedDict([("name", "blb:mythic"), ("entries", entries(by_rarity["mythic"]))]),

        # "1 Wildcard of any rarity". Non-foil, so every printing is named: a filter by rarity alone
        # would match the generated foils too.
        OrderedDict([("name", "blb:wildcard"), ("entries", entries(all_playable))]),

        # "1 Traditional foil of any rarity".
        OrderedDict([("name", "blb:wildcard-foil"),
                     ("entries", entries([i + "-foil" for i in all_playable]))]),

        # The List slot, with a stand-in pool. The List is drawn from other sets, which this
        # document does not contain. docs/REAL-PRODUCT-VALIDATION.md records the difference.
        OrderedDict([("name", "blb:the-list"), ("entries", entries(by_rarity["rare"][:10]))]),

        OrderedDict([("name", "blb:land"), ("entries", seasonal_land_entries(basic_ids))]),
    ]

    slots = [
        # Six commons, then a seventh that The List replaces 1.5% of the time.
        OrderedDict([("name", "common"), ("pool", "blb:common"), ("count", 6)]),
        OrderedDict([
            ("name", "common-or-list"),
            ("pool", "blb:common"),
            ("upgrade", OrderedDict([
                ("numerator", 3), ("denominator", 200), ("pool", "blb:the-list"),
            ])),
        ]),
        OrderedDict([("name", "uncommon"), ("pool", "blb:uncommon"), ("count", 3)]),
        OrderedDict([("name", "wildcard"), ("pool", "blb:wildcard")]),
        OrderedDict([
            ("name", "rare"),
            ("pool", "blb:rare"),
            ("upgrade", OrderedDict([
                ("numerator", 1), ("denominator", 7), ("pool", "blb:mythic"),
            ])),
        ]),
        OrderedDict([("name", "foil"), ("pool", "blb:wildcard-foil")]),
        OrderedDict([("name", "land"), ("pool", "blb:land")]),
    ]

    return OrderedDict([("name", "Bloomburrow Play Booster"), ("pools", pools), ("slots", slots)])


def seasonal_land_entries(basic_ids):
    """Weights out of 1000 reproducing the published seasonal distribution exactly.

       Spring 40% (32 non-foil / 8 foil), Summer 30% (24/6), Autumn 20% (16/4), Winter 10%
       (8/2), each split evenly between the five basics. Each share of 1000 divides by five
       exactly, so nothing is rounded.

    """
    per_season = {"spring": (64, 16), "summer": (48, 12), "autumn": (32, 8), "winter": (16, 4)}
    out = []

    for index, card in enumerate(basic_ids):
        nonfoil, foil = per_season[SEASONS[index % 4]]
        out.append(OrderedDict([("card", card), ("weight", nonfoil)]))
        out.append(OrderedDict([("card", card + "-foil"), ("weight", foil)]))

    return out


if __name__ == "__main__":
    main()
