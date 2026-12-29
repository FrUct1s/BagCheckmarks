// Written by Claude, Anthropic's AI model. See README.md.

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

    // How long to remember what is unlocked, in milliseconds. After using an item, its mark
    // changes this much later at most.
    private const long RememberFor = 500;

    // Windows are drawn many times a second, so remember the answers instead of asking the game
    // each time. What an item is never changes: null means that it doesn't unlock anything.
    private readonly Dictionary<uint, Item?> itemsById = [];
    private readonly Dictionary<uint, ItemState> states = [];
    private long forgetAt;

    // Every item that unlocks something, by its name in the player's language.
    // Only lists need this, so it is read when the first one opens.
    private Task<Dictionary<string, List<Item>>>? itemsByName;

    /// <summary>Call this before updating a window. Forgets what is unlocked if that is too old.</summary>
    public void Refresh()
    {
        var now = Environment.TickCount64;
        if (now < forgetAt)
            return;

        forgetAt = now + RememberFor;
        states.Clear();
    }

    /// <summary>For bags, where the item is known.</summary>
    /// <param name="itemId">The item in the slot, or 0 for an empty slot.</param>
    /// <param name="shownIconId">The icon the slot shows on screen, or 0 for none.</param>
    public ItemState GetState(uint itemId, uint shownIconId)
    {
        if (itemId == 0 || shownIconId == 0)
            return ItemState.Other;

        if (!itemsById.TryGetValue(itemId, out var known))
        {
            known = dataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var row) && unlockState.IsItemUnlockable(row)
                ? row
                : null;
            itemsById.Add(itemId, known);
        }

        if (known is not { } item)
            return ItemState.Other;

        // Safety net: if the slot shows another icon than the item we looked up, we have the
        // wrong item (for example while a bag is being sorted). No check mark beats a wrong one.
        return item.Icon == shownIconId ? GetState(item) : ItemState.Other;
    }

    private ItemState GetState(Item item)
    {
        if (!states.TryGetValue(item.RowId, out var state))
        {
            state = AskGame(item);
            states.Add(item.RowId, state);
        }

        return state;
    }

    // Dalamud answers this from the game's own unlock data. Only for items that unlock something.
    private ItemState AskGame(Item item)
    {
        if (unlockState.IsItemUnlocked(item))
            return ItemState.Unlocked;

        // The game only knows about soul shards while you are in the Occult Crescent.
        return item.ItemAction.Value.Action.RowId == SoulShardAction ? ItemState.Other : ItemState.NotUnlocked;
    }

    /// <summary>
    /// Whether all item names are read. The first call starts that. It takes a moment, so it
    /// happens in the background.
    /// </summary>
    public bool KnowsNames => (itemsByName ??= Task.Run(ReadNames)).IsCompletedSuccessfully;

    private Dictionary<string, List<Item>> ReadNames() => dataManager
        .GetExcelSheet<Item>()
        .Where(unlockState.IsItemUnlockable)
        .GroupBy(item => CleanName(item.Name.ExtractText()))
        .Where(items => items.Key.Length > 0)
        .ToDictionary(items => items.Key, items => items.ToList());

    /// <summary>For shops, where only the name on screen is known. Needs <see cref="KnowsNames"/>.</summary>
    /// <returns>The items that unlock something and have this name. Usually one or none.</returns>
    public List<Item> FindItems(string name)
    {
        var names = itemsByName!.Result;
        if (names.TryGetValue(name, out var items))
            return items;

        // Names that are too long for the window end in "...", so compare what is left of them.
        var start = name.TrimEnd('.', '…').TrimEnd();
        if (start.Length == name.Length || start.Length < 5)
            return [];

        return names
            .Where(entry => entry.Key.StartsWith(start, StringComparison.Ordinal))
            .SelectMany(entry => entry.Value)
            .ToList();
    }

    /// <summary>Should several items fit a name, this only gives an answer that is true for all of them.</summary>
    public ItemState GetState(List<Item> items)
    {
        if (items.Count == 0)
            return ItemState.Other;

        var state = GetState(items[0]);
        for (var i = 1; i < items.Count; i++)
        {
            if (GetState(items[i]) != state)
                return ItemState.Other;
        }

        return state;
    }

    /// <summary>Removes invisible characters, such as the hyphenation hints in German item names.</summary>
    public static string CleanName(string name) => name.Replace("\u00AD", string.Empty).Trim();
}
