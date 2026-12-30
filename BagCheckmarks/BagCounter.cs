using System;
using System.Collections.Generic;
using Dalamud.Game.Inventory;
using Dalamud.Game.Inventory.InventoryEventArgTypes;
using Dalamud.Plugin.Services;

namespace BagCheckmarks;

/// <summary>
/// Counts the different items in the player's bags that could still be unlocked. It only counts again after
/// something in the bags or the unlocks has changed, and only while somebody asks for the number.
/// </summary>
internal sealed class BagCounter : IDisposable
{
    private static readonly GameInventoryType[] Bags =
        [GameInventoryType.Inventory1, GameInventoryType.Inventory2, GameInventoryType.Inventory3, GameInventoryType.Inventory4];

    private readonly IGameInventory inventory;
    private readonly IClientState clientState;
    private readonly Unlocks unlocks;

    // Null means that something has changed since the last time.
    private int? count;
    private int changes;

    public BagCounter(IGameInventory inventory, IClientState clientState, Unlocks unlocks)
    {
        this.inventory = inventory;
        this.clientState = clientState;
        this.unlocks = unlocks;
        inventory.InventoryChangedRaw += OnInventoryChanged;
    }

    public void Dispose() => inventory.InventoryChangedRaw -= OnInventoryChanged;

    /// <summary>Several of the same item count as one. 0 while no character is logged in.</summary>
    public int Count
    {
        get
        {
            // Shortly after the start it isn't known yet what is inside coffers and faded rolls.
            if (!clientState.IsLoggedIn || !unlocks.KnowsNames)
                return 0;

            if (changes != unlocks.Changes)
            {
                changes = unlocks.Changes;
                count = null;
            }

            return count ??= CountItems();
        }
    }

    private void OnInventoryChanged(IReadOnlyCollection<InventoryEventArgs> events) => count = null;

    private int CountItems()
    {
        var found = new HashSet<uint>();
        foreach (var bag in Bags)
        {
            foreach (var item in inventory.GetInventoryItems(bag))
            {
                // Treasure maps only lead to a chance, so they aren't something to unlock right away.
                if (!item.IsEmpty && !unlocks.IsMap(item.BaseItemId) && unlocks.GetState(item.BaseItemId) == ItemState.NotUnlocked)
                    found.Add(item.BaseItemId);
            }
        }

        return found.Count;
    }
}
