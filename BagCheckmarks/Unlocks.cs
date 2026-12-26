// Written by Claude, Anthropic's AI model. See README.md.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace BagCheckmarks;

/// <summary>Answers whether the current character has already unlocked what an item gives.</summary>
internal sealed class Unlocks(IDataManager dataManager, IUnlockState unlockState)
{
    // Every item that unlocks something, by its name in the player's language. Going through all
    // items takes a moment, so it happens in the background while the plugin starts.
    private readonly Task<Dictionary<string, List<Item>>> itemsByName = Task.Run(() => dataManager
        .GetExcelSheet<Item>()
        .Where(unlockState.IsItemUnlockable)
        .GroupBy(item => CleanName(item.Name.ExtractText()))
        .Where(items => items.Key.Length > 0)
        .ToDictionary(items => items.Key, items => items.ToList()));

    // The items behind each text that was seen in a shop.
    private readonly Dictionary<string, List<Item>> itemsByShownName = [];

    /// <summary>For bags, where the item is known.</summary>
    /// <param name="itemId">The item in the slot, or 0 for an empty slot.</param>
    /// <param name="shownIconId">The icon the slot shows on screen, or 0 for none.</param>
    public bool IsUnlocked(uint itemId, uint shownIconId)
    {
        if (itemId == 0 || shownIconId == 0 || !dataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var item))
            return false;

        // Safety net: if the slot shows another icon than the item we looked up, we have the
        // wrong item (for example while a bag is being sorted). No check mark beats a wrong one.
        // Dalamud answers the rest from the game's own unlock data. It returns false for items
        // that can't be unlocked at all, such as potions or gear.
        return item.Icon == shownIconId && unlockState.IsItemUnlocked(item);
    }

    /// <summary>For shops, where only the name on screen is known.</summary>
    /// <returns>Null if no item that unlocks something has this name.</returns>
    public bool? IsUnlocked(string name)
    {
        if (!itemsByName.IsCompletedSuccessfully)
            return null;

        // Remember the search result, because this runs for every row each time a shop is drawn.
        if (!itemsByShownName.TryGetValue(name, out var items))
            itemsByShownName[name] = items = FindItems(name);

        // Should several items fit, only say yes if it is true for all of them.
        return items.Count == 0 ? null : items.TrueForAll(unlockState.IsItemUnlocked);
    }

    private List<Item> FindItems(string name)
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

    /// <summary>Removes invisible characters, such as the hyphenation hints in German item names.</summary>
    public static string CleanName(string name) => name.Replace("\u00AD", string.Empty).Trim();
}
