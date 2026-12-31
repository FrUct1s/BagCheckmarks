using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Lumina.Excel;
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

    // Windows are drawn many times a second, so remember the answers instead of asking the game
    // each time. What an item is never changes: null means that it doesn't unlock anything.
    private readonly Dictionary<uint, Item?> itemsById = [];
    private readonly Dictionary<uint, ItemState> states = [];

    // What is unlocked stays unlocked, so this is only forgotten when the character changes.
    private readonly HashSet<uint> unlocked = [];

    // Going through all items takes a moment, so it happens in the background while the plugin starts.
    // That way nothing has to wait for it later.
    private Task<UnlockItems> unlockItems = Task.Run(() => ReadItems(dataManager, unlockState, ContainerContents.ReadBuiltIn()));

    /// <param name="ListVersion">The version of the <see cref="ContainerContents"/> this was made with.</param>
    /// <param name="ByName">Every item that unlocks something, by its name in the player's language.</param>
    /// <param name="Icons">The icons of those items.</param>
    /// <param name="Contents">What coffers, treasure maps and faded rolls can give, and what the rest can be exchanged for.</param>
    /// <param name="Indirect">The treasure maps and exchange items among them, which give nothing right away.</param>
    private sealed record UnlockItems(
        int ListVersion, Dictionary<string, List<Item>> ByName, HashSet<uint> Icons, Dictionary<uint, List<ItemContent>> Contents, HashSet<uint> Indirect);

    private static UnlockItems ReadItems(IDataManager dataManager, IUnlockState unlockState, ContainerContents list)
    {
        var contents = ItemContents.Find(dataManager, unlockState, list);
        var indirect = list.Maps.Keys.ToHashSet();
        foreach (var (item, things) in ItemContents.FindExchanges(dataManager, unlockState))
        {
            if (contents.TryAdd(item, things))
                indirect.Add(item);
        }

        var items = dataManager.GetExcelSheet<Item>()
            .Where(item => unlockState.IsItemUnlockable(item) || contents.ContainsKey(item.RowId))
            .ToList();
        var byName = items
            .GroupBy(item => CleanName(item.Name.ExtractText()))
            .Where(group => group.Key.Length > 0)
            .ToDictionary(group => group.Key, group => group.ToList());

        return new UnlockItems(list.Version, byName, items.Select(item => (uint)item.Icon).ToHashSet(), contents, indirect);
    }

    /// <summary>
    /// Downloads the list of what coffers can give and uses it if it is newer than the built-in one.
    /// Until then, and if anything goes wrong, the built-in list stays in use.
    /// </summary>
    public async Task LoadNewerListAsync(IFramework framework, IPluginLog log, CancellationToken cancel)
    {
        try
        {
            var list = await ContainerContents.DownloadAsync(cancel).ConfigureAwait(false);
            if (list.Version <= (await unlockItems.ConfigureAwait(false)).ListVersion)
                return;

            var newer = ReadItems(dataManager, unlockState, list);

            // Windows are drawn on the main thread, so only change there what they use.
            await framework.RunOnFrameworkThread(() =>
            {
                if (cancel.IsCancellationRequested)
                    return;

                unlockItems = Task.FromResult(newer);
                itemsById.Clear();
                ForgetCharacter();
            }).ConfigureAwait(false);

            log.Information($"Using version {list.Version} of the list of coffers from GitHub.");
        }
        catch (Exception exception)
        {
            // Also ends here when the plugin is turned off during the download. That needs no message.
            if (!cancel.IsCancellationRequested)
                log.Information($"Could not load the list of coffers from GitHub, so the built-in one is used: {exception.Message}");
        }
    }

    /// <summary>Goes up whenever an answer from here can be different than before.</summary>
    public int Changes { get; private set; }

    /// <summary>Call this when the character logs out. The next one has other things unlocked.</summary>
    public void ForgetCharacter()
    {
        states.Clear();
        unlocked.Clear();
        Changes++;
    }

    /// <summary>
    /// Whether any item with this icon unlocks something. Most items in a bag are gear, food and
    /// materials, so this rules them out without having to find out which item is in the slot.
    /// </summary>
    public bool CanBeMarked(uint iconId)
        => iconId != 0 && (!unlockItems.IsCompletedSuccessfully || unlockItems.Result.Icons.Contains(iconId));

    /// <summary>Call this when the character unlocked something. Asks the game again about the rest.</summary>
    public void ForgetNotUnlocked()
    {
        states.Clear();
        Changes++;
    }

    /// <summary>For bags, where the item is known.</summary>
    /// <param name="itemId">The item in the slot, or 0 for an empty slot.</param>
    /// <param name="shownIconId">The icon the slot shows on screen, or 0 for none.</param>
    public ItemState GetState(uint itemId, uint shownIconId)
    {
        if (itemId == 0 || shownIconId == 0)
            return ItemState.Other;

        if (GetItem(itemId) is not { } item)
            return ItemState.Other;

        // Safety net: if the slot shows another icon than the item we looked up, we have the
        // wrong item (for example while a bag is being sorted). No check mark beats a wrong one.
        return item.Icon == shownIconId ? GetState(item) : ItemState.Other;
    }

    /// <summary>For counting, where nothing is on screen.</summary>
    public ItemState GetState(uint itemId) => GetItem(itemId) is { } item ? GetState(item) : ItemState.Other;

    /// <summary>Whether several of this item fit into one slot. The game shows an item count on those, even for one.</summary>
    public bool IsStackable(uint itemId) => GetItem(itemId) is { StackSize: > 1 };

    /// <summary>The item if it unlocks something, otherwise null.</summary>
    private Item? GetItem(uint itemId)
    {
        if (itemsById.TryGetValue(itemId, out var known))
            return known;

        if (dataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var row))
        {
            if (unlockState.IsItemUnlockable(row))
                known = row;
            else if (!unlockItems.IsCompletedSuccessfully)
                return null; // it could still be a coffer or an exchange item, so ask again next time
            else if (unlockItems.Result.Contents.ContainsKey(itemId))
                known = row;
        }

        itemsById.Add(itemId, known);
        return known;
    }

    /// <summary>For coffers, treasure maps, faded rolls and exchange items: what they can give, but isn't unlocked yet.</summary>
    /// <returns>The names in the player's language with their price if it is more than 1, and how many things there are in total. Empty for other items.</returns>
    public (List<string> Names, int Total) GetMissing(uint itemId)
    {
        if (!unlockItems.IsCompletedSuccessfully || !unlockItems.Result.Contents.TryGetValue(itemId, out var contents))
            return ([], 0);

        var names = contents
            .Where(content => !unlockState.IsRowRefUnlocked(content.Thing))
            .Select(content => (Name: CleanName(content.Thing.GetValueOrDefault<Item>()?.Name.ExtractText() ?? string.Empty), content.Price))
            .OrderBy(content => content.Name, StringComparer.CurrentCulture)
            .Select(content => content.Price > 1 ? $"{content.Name} (x{content.Price.ToString("N0", CultureInfo.InvariantCulture)})" : content.Name)
            .ToList();

        return (names, contents.Count);
    }

    private ItemState GetState(Item item)
    {
        if (unlocked.Contains(item.RowId))
            return ItemState.Unlocked;

        if (!states.TryGetValue(item.RowId, out var state))
        {
            state = AskGame(item);
            if (state == ItemState.Unlocked)
                unlocked.Add(item.RowId);
            else if (state == ItemState.NotUnlocked)
                states.Add(item.RowId, state);
        }

        return state;
    }

    // Dalamud answers this from the game's own unlock data. Only for items that unlock something.
    private ItemState AskGame(Item item)
    {
        // Coffers, treasure maps, faded rolls and exchange items count as unlocked once everything they can give is unlocked.
        if (unlockItems.IsCompletedSuccessfully && unlockItems.Result.Contents.TryGetValue(item.RowId, out var contents))
            return contents.TrueForAll(content => unlockState.IsRowRefUnlocked(content.Thing)) ? ItemState.Unlocked : ItemState.NotUnlocked;

        if (unlockState.IsItemUnlocked(item))
            return ItemState.Unlocked;

        // The game only knows about soul shards while you are in the Occult Crescent.
        return IsSoulShard(item) ? ItemState.Other : ItemState.NotUnlocked;
    }

    public static bool IsSoulShard(Item item) => item.ItemAction.ValueNullable?.Action.RowId == SoulShardAction;

    /// <summary>False for a moment after the plugin starts, until all item names are read.</summary>
    public bool KnowsNames => unlockItems.IsCompletedSuccessfully;

    /// <summary>For shops, where only the name on screen is known. Needs <see cref="KnowsNames"/>.</summary>
    /// <returns>The items that unlock something and have this name. Usually one or none.</returns>
    public List<Item> FindItems(string name)
    {
        var names = unlockItems.Result.ByName;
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

    /// <summary>Whether this is a treasure map or exchange item. Needs <see cref="KnowsNames"/>.</summary>
    public bool IsIndirect(uint itemId) => unlockItems.Result.Indirect.Contains(itemId);

    /// <summary>Whether these are coffers, treasure maps, faded rolls or exchange items. Needs <see cref="KnowsNames"/>.</summary>
    public bool HaveContents(List<Item> items)
        => items.Count > 0 && items.TrueForAll(item => unlockItems.Result.Contents.ContainsKey(item.RowId));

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
