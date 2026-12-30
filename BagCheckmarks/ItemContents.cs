using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace BagCheckmarks;

/// <summary>
/// Items that don't unlock anything themselves, but give something that does: faded orchestrion rolls, which are
/// crafted into orchestrion rolls, and coffers, sacks, card packs and treasure maps.
/// </summary>
internal static class ItemContents
{
    // The kind of item for all orchestrion rolls: faded, blank and finished.
    private const uint OrchestrionRolls = 94;

    /// <summary>Goes through the game's data, which takes a moment.</summary>
    /// <returns>For each of these items, everything it can give.</returns>
    public static Dictionary<uint, List<RowRef>> Find(IDataManager dataManager, IUnlockState unlockState, ContainerContents list)
    {
        var contents = new Dictionary<uint, List<RowRef>>();
        var allItems = dataManager.GetExcelSheet<Item>();

        foreach (var recipe in dataManager.GetExcelSheet<Recipe>())
        {
            if (recipe.ItemResult.ValueNullable?.ItemUICategory.RowId != OrchestrionRolls)
                continue;

            foreach (var ingredient in recipe.Ingredient)
            {
                if (ingredient.ValueNullable is { } item && IsFadedRoll(item))
                    Add(item.RowId, (RowRef)recipe.ItemResult);
            }
        }

        // The faded rolls have to be known by now, because they can be in coffers and treasure chests too.
        foreach (var (container, items) in list.Containers.Concat(list.Maps))
        {
            foreach (var number in items)
            {
                if (contents.TryGetValue(number, out var rolls))
                    rolls.ForEach(roll => Add(container, roll));
                else if (allItems.TryGetRow(number, out var item) && unlockState.IsItemUnlockable(item))
                    Add(container, RowRef.Create<Item>(dataManager.Excel, number));
            }
        }

        return contents;

        void Add(uint item, RowRef thing)
        {
            if (!contents.TryGetValue(item, out var things))
                contents.Add(item, things = []);

            // A coffer can have an orchestrion roll and its faded version.
            if (!things.Exists(known => known.RowId == thing.RowId))
                things.Add(thing);
        }
    }

    // Blank rolls are an ingredient too, but have a higher item level.
    private static bool IsFadedRoll(Item item)
        => item.ItemUICategory.RowId == OrchestrionRolls && item.ItemAction.RowId == 0 && item.LevelItem.RowId == 1;
}
