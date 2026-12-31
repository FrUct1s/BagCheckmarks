using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace BagCheckmarks;

/// <summary>Something that a coffer, treasure map, faded roll or exchange item can give.</summary>
/// <param name="Thing">What it gives.</param>
/// <param name="Price">How many a shop wants for it, or 0 if it doesn't come from a shop.</param>
internal readonly record struct ItemContent(RowRef Thing, uint Price = 0);

/// <summary>
/// Items that don't unlock anything themselves, but give something that does: faded orchestrion rolls, which are
/// crafted into orchestrion rolls, coffers, sacks, card packs and treasure maps, and everything that can be
/// exchanged for such items, for example totems, vouchers, scrips and tomestones.
/// </summary>
internal static class ItemContents
{
    // The kind of item for all orchestrion rolls: faded, blank and finished.
    private const uint OrchestrionRolls = 94;

    private const uint Gil = 1;

    // How a shop writes down what it wants. For tomestones and scrips it only has a number instead of the item.
    private const byte WantsItem = 0;
    private const byte WantsTomestone = 2;
    private const byte WantsScrip = 3;

    // The scrips behind those numbers: purple and orange, first for crafters and then for gatherers.
    // A new expansion can bring new ones. The game's own table is SpecialItemBucket in CurrencyManager.
    private static readonly Dictionary<uint, uint> Scrips = new() { [2] = 33913, [4] = 33914, [6] = 41784, [7] = 41785 };

    /// <summary>Goes through the game's data, which takes a moment.</summary>
    /// <returns>For each coffer, treasure map and faded roll, everything it can give.</returns>
    public static Dictionary<uint, List<ItemContent>> Find(IDataManager dataManager, IUnlockState unlockState, ContainerContents list)
    {
        var contents = new Dictionary<uint, List<ItemContent>>();
        var allItems = dataManager.GetExcelSheet<Item>();

        foreach (var recipe in dataManager.GetExcelSheet<Recipe>())
        {
            if (recipe.ItemResult.ValueNullable?.ItemUICategory.RowId != OrchestrionRolls)
                continue;

            foreach (var ingredient in recipe.Ingredient)
            {
                if (ingredient.ValueNullable is { } item && IsFadedRoll(item))
                    Add(contents, item.RowId, new ItemContent((RowRef)recipe.ItemResult));
            }
        }

        // The faded rolls have to be known by now, because they can be in coffers and treasure chests too.
        foreach (var (container, items) in list.Containers.Concat(list.Maps))
        {
            foreach (var number in items)
            {
                if (contents.TryGetValue(number, out var rolls))
                    rolls.ForEach(roll => Add(contents, container, roll));
                else if (allItems.TryGetRow(number, out var item) && unlockState.IsItemUnlockable(item))
                    Add(contents, container, new ItemContent(RowRef.Create<Item>(dataManager.Excel, number)));
            }
        }

        return contents;
    }

    /// <summary>
    /// Goes through all shops that exchange items and currencies. The game's data says what they offer,
    /// so unlike for coffers, this needs no list.
    /// </summary>
    /// <returns>For each item and currency, everything it can be exchanged for that unlocks something.</returns>
    public static Dictionary<uint, List<ItemContent>> FindExchanges(IDataManager dataManager, IUnlockState unlockState)
    {
        var allItems = dataManager.GetExcelSheet<Item>();
        var tomestones = new Dictionary<uint, uint>();
        foreach (var tomestone in dataManager.GetExcelSheet<TomestonesItem>())
        {
            if (tomestone.Tomestones.RowId != 0)
                tomestones[tomestone.Tomestones.RowId] = tomestone.Item.RowId;
        }

        var always = new Dictionary<uint, List<ItemContent>>();
        var duringEvents = new Dictionary<uint, List<ItemContent>>();

        foreach (var shop in dataManager.GetExcelSheet<SpecialShop>())
        {
            var exchanges = shop.RequiredFestival.RowId == 0 ? always : duringEvents;
            foreach (var offer in shop.Item)
            {
                foreach (var received in offer.ReceiveItems)
                {
                    if (received.Item.RowId == 0 || received.Item.ValueNullable is not { } item || !unlockState.IsItemUnlockable(item))
                        continue;

                    // Outside of the Occult Crescent, these would always count as missing.
                    if (Unlocks.IsSoulShard(item))
                        continue;

                    foreach (var cost in offer.ItemCosts)
                    {
                        if (cost.CurrencyCost > 0 && FindCost(cost.ItemCost.RowId, cost.CostType) is var id && id != 0)
                            Add(exchanges, id, new ItemContent(RowRef.Create<Item>(dataManager.Excel, item.RowId), cost.CurrencyCost));
                    }
                }
            }
        }

        // MGP can buy a few more things during some events. Those would be missing most of the year,
        // so event shops only count for items that have no other use, such as event tokens.
        foreach (var (item, things) in duringEvents)
            always.TryAdd(item, things);

        return always;

        uint FindCost(uint number, byte type) => type switch
        {
            // Skips gil, and food, potions and so on, which a few old shops wanted.
            WantsItem when allItems.TryGetRow(number, out var item) && item.ItemAction.RowId == 0 && number != Gil => number,
            WantsTomestone => tomestones.GetValueOrDefault(number),
            WantsScrip => Scrips.GetValueOrDefault(number),
            _ => 0, // high quality materials for old crafting books
        };
    }

    private static void Add(Dictionary<uint, List<ItemContent>> contents, uint item, ItemContent content)
    {
        if (!contents.TryGetValue(item, out var things))
            contents.Add(item, things = []);

        // A coffer can have an orchestrion roll and its faded version, and several shops can offer the same thing.
        var known = things.FindIndex(other => other.Thing.RowId == content.Thing.RowId);
        if (known < 0)
            things.Add(content);
        else if (content.Price < things[known].Price)
            things[known] = content; // the cheapest shop
    }

    // Blank rolls are an ingredient too, but have a higher item level.
    private static bool IsFadedRoll(Item item)
        => item.ItemUICategory.RowId == OrchestrionRolls && item.ItemAction.RowId == 0 && item.LevelItem.RowId == 1;
}
