// AI declaration: Copilot. Claude (Anthropic) writes, FrUct1s plans, reviews and tests. See README.md.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace BagCheckmarks;

internal enum ItemState
{
    /// <summary>The item doesn't unlock anything, or we can't tell.</summary>
    Other,
    Unlocked,
    NotUnlocked,
}

/// <summary>Answers whether the current character has already unlocked what an item gives.</summary>
internal sealed class Unlocks(IDataManager dataManager, IUnlockState unlockState)
{
    // The kind of item that unlocks a phantom job in the Occult Crescent.
    private const uint SoulShardAction = 43142;

    // Every item that unlocks something, by its name in the player's language. Going through all
    // items takes a moment, so it happens in the background while the plugin starts.
    private readonly Task<Dictionary<string, List<Item>>> itemsByName = Task.Run(() => dataManager
        .GetExcelSheet<Item>()
        .Where(unlockState.IsItemUnlockable)
        .GroupBy(item => CleanName(item.Name.ExtractText()))
        .Where(items => items.Key.Length > 0)
        .ToDictionary(items => items.Key, items => items.ToList()));

    /// <summary>For bags, where the item is known.</summary>
    /// <param name="itemId">The item in the slot, or 0 for an empty slot.</param>
    /// <param name="shownIconId">The icon the slot shows on screen, or 0 for none.</param>
    public ItemState GetState(uint itemId, uint shownIconId)
    {
        if (itemId == 0 || shownIconId == 0 || !dataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var item))
            return ItemState.Other;

        // Safety net: if the slot shows another icon than the item we looked up, we have the
        // wrong item (for example while a bag is being sorted). No check mark beats a wrong one.
        return item.Icon == shownIconId ? GetState(item) : ItemState.Other;
    }

    // Dalamud answers this from the game's own unlock data.
    private ItemState GetState(Item item)
    {
        if (!unlockState.IsItemUnlockable(item))
            return ItemState.Other;

        if (unlockState.IsItemUnlocked(item))
            return ItemState.Unlocked;

        // The game only knows about soul shards while you are in the Occult Crescent.
        return item.ItemAction.Value.Action.RowId == SoulShardAction ? ItemState.Other : ItemState.NotUnlocked;
    }

    /// <summary>False for a moment after the plugin starts, until all item names are read.</summary>
    public bool KnowsNames => itemsByName.IsCompletedSuccessfully;

    /// <summary>For shops, where only the name on screen is known.</summary>
    /// <returns>The items that unlock something and have this name. Usually one or none.</returns>
    public List<Item> FindItems(string name)
    {
        if (itemsByName.Result.TryGetValue(name, out var items))
            return items;

        // Names that are too long for the window end in "...", so compare what is left of them.
        var start = name.TrimEnd('.', '…').TrimEnd();
        if (start.Length == name.Length || start.Length < 5)
            return [];

        return itemsByName.Result
            .Where(entry => entry.Key.StartsWith(start, StringComparison.Ordinal))
            .SelectMany(entry => entry.Value)
            .ToList();
    }

    /// <summary>Should several items fit a name, this only gives an answer that is true for all of them.</summary>
    public ItemState GetState(List<Item> items)
    {
        var states = items.Select(GetState).Distinct().ToList();
        return states.Count == 1 ? states[0] : ItemState.Other;
    }

    /// <summary>Removes invisible characters, such as the hyphenation hints in German item names.</summary>
    public static string CleanName(string name) => name.Replace("\u00AD", string.Empty).Trim();
}
