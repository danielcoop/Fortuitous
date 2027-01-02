# Checking card ids between releases

Players' cards are saved by id. If an id changes or is given to another card after you release, players lose
cards or end up with the wrong ones. Fortuitous loads only your new content, so it cannot notice.

A **content manifest** is a list of every id you have released. You keep it in git beside your content, and a
test compares the two.

**It is optional.** Nothing else in the library reads it, and it never runs in your game. You do not need one
before you have players, or if you never change an id. It is most useful when a tool generates your ids or
several people edit your cards.

It is in `Fortuitous.Json`, and works for content written in C# too.

## Set it up

Add this test. It compares your content with the manifest, and writes the manifest when you ask it to.

```csharp
[Fact]
public void Released_card_ids_still_mean_the_same_cards()
{
    const string path = "path/to/manifest.json";    // in your source folder, not the build output
    var catalogue = JsonContent.Read(File.ReadAllText("content.json")).Catalogue;

    if (Environment.GetEnvironmentVariable("UPDATE_MANIFEST") == "1")
    {
        var next = File.Exists(path)
            ? ContentManifest.Read(File.ReadAllText(path)).Update(catalogue)
            : ContentManifest.Create(catalogue);

        File.WriteAllText(path, next.Write());
    }

    Assert.Empty(ContentManifest.Read(File.ReadAllText(path)).Compare(catalogue));
}
```

Run it once with `UPDATE_MANIFEST=1`, and check the new file in.

## When you change your cards

1. Run your tests. If this one fails, the message names the id and says what to do.
2. Fix the content, or decide that the change is right.
3. Before you release, run it with `UPDATE_MANIFEST=1`. Read the difference in git, and check it in.

**Do step 3 even when nothing failed.** New cards are not reported, and they are not protected until they are in
the manifest.

## What it reports

| Kind | It means | Usual fix |
|---|---|---|
| `LostId` | A released id finds no card | Add it to the `previousIds` of the card that replaces it |
| `ChangedCard` | An id finds a card with a different set, name or variant | Put the old card back, or update the manifest if it is the same card |
| `ReusedRetiredId` | An id you gave up is in use for a different card | Give the new card an id that was never used |

`LikelyMatches` lists cards that look like the one that went missing, which is often the same card under a new id.

**`IsError` is false when a change is probably harmless**, such as a corrected spelling. A `ChangedCard` is an
error when more than one of its set, name and variant changed, or when the old card is now under another id. The
other two are always errors. To let corrections through without updating the manifest:

```csharp
Assert.DoesNotContain(manifest.Compare(catalogue), problem => problem.IsError);
```

## Things to know

- **Rarity, tags, print runs and order are not compared.** Changing them does not change which card a player owns.
- **`Update` accepts what `Compare` reported**, including a card you removed. The one thing it refuses is a retired
  id used for a different card.
- **Removed ids are kept under `retired`** for good, so reuse is caught years later.
- **If a merge leaves an id in twice, reading the file fails** and says where both are.
