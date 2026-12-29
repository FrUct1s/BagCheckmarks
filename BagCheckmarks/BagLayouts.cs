<<<<<<< HEAD
// AI declaration: Copilot. Claude (Anthropic) writes, FrUct1s plans, reviews and tests. See README.md.

using System;
=======
>>>>>>> main
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>
/// Knows the game's bag windows: what they are called, where their slots are,
/// and which item belongs to which slot.
/// If a game patch breaks the plugin, the numbers in this file are the first thing to check.
/// </summary>
internal static unsafe class BagLayouts
{
    /// <summary>The game's internal names of all windows that show bag slots.</summary>
    public static readonly string[] Names =
    [
        // Inventory. The player picks one of three layouts in the game's settings.
        "InventoryGrid",                                                          // normal: one page
        "InventoryGrid0", "InventoryGrid1",                                       // large: two pages
        "InventoryGrid0E", "InventoryGrid1E", "InventoryGrid2E", "InventoryGrid3E", // open all: four pages

        // Chocobo saddlebags. The second name is used when they open next to another window.
        "InventoryBuddy", "InventoryBuddy2",

        // Retainer inventory, normal (one page) and large (several pages).
        "RetainerGrid",
        "RetainerGrid0", "RetainerGrid1", "RetainerGrid2", "RetainerGrid3", "RetainerGrid4",

        // Free company chest.
        "FreeCompanyChest",
    ];

    // Slots of one inventory or retainer page.
    private const int PageSize = 35;

    // Ids of the slots inside the windows, in reading order.
    private static readonly uint[] GridSlots = Ids(3, PageSize);
    private static readonly uint[] SaddlebagSlots = [.. Ids(10, PageSize), .. Ids(46, PageSize)];
    private static readonly uint[] CompanyChestSlots = Ids(23, 50);

    // Ids of the five item tabs of the free company chest.
    private static readonly uint[] CompanyChestTabs = Ids(10, 5);

    public static uint[] GetSlotNodeIds(string name) => name switch
    {
        "InventoryBuddy" or "InventoryBuddy2" => SaddlebagSlots,
        "FreeCompanyChest" => CompanyChestSlots,
        _ => GridSlots,
    };

    /// <summary>Finds out which bag page a window shows right now, or null if there is none.</summary>
    public static VisiblePage? GetVisiblePage(AtkUnitBase* window, string name)
    {
        var order = ItemOrderModule.Instance();
        if (order == null)
            return null;

        switch (name)
        {
            case "InventoryGrid":
                var inventory = (AddonInventory*)Find("Inventory"u8);
                return inventory == null ? null : Sorted(order->InventorySorter, inventory->TabIndex);

            case "InventoryGrid0" or "InventoryGrid1":
                // Each tab of the large layout shows two pages: 1 and 2, or 3 and 4.
                var large = (AddonInventoryLarge*)Find("InventoryLarge"u8);
                return large == null ? null : Sorted(order->InventorySorter, (large->TabIndex * 2) + Digit(name));

            case "InventoryGrid0E" or "InventoryGrid1E" or "InventoryGrid2E" or "InventoryGrid3E":
                return Sorted(order->InventorySorter, Digit(name));

            case "InventoryBuddy" or "InventoryBuddy2":
                // First tab: normal saddlebag. Second tab: premium saddlebag.
                var premium = ((AddonInventoryBuddy*)window)->TabIndex == 1;
                return Sorted(premium ? order->PremiumSaddleBagSorter : order->SaddleBagSorter, 0);

            case "RetainerGrid":
                var retainer = (AddonInventoryRetainer*)Find("InventoryRetainer"u8);
                return retainer == null ? null : Sorted(order->GetActiveRetainerSorter(), retainer->TabIndex);

            case "FreeCompanyChest":
                // This chest has no sort order of its own, so slots and items match one to one.
                for (var tab = 0; tab < CompanyChestTabs.Length; tab++)
                {
                    var node = window->GetNodeById(CompanyChestTabs[tab]);
                    var button = node == null ? null : node->GetAsAtkComponentRadioButton();
                    if (button != null && button->IsSelected)
                        return new VisiblePage(null, InventoryType.FreeCompanyPage1 + (uint)tab, 0);
                }

                return null;

            default: // RetainerGrid0 to RetainerGrid4
                return Sorted(order->GetActiveRetainerSorter(), Digit(name));
        }
    }

    private static VisiblePage? Sorted(ItemOrderModuleSorter* sorter, int page)
        => sorter == null ? null : new VisiblePage(sorter, sorter->InventoryType, page * PageSize);

    private static AtkUnitBase* Find(ReadOnlySpan<byte> name) => RaptureAtkUnitManager.Instance()->GetAddonByName(name);

    // The page number in names such as "InventoryGrid2E".
    private static int Digit(string name) => name[name.AsSpan().IndexOfAnyInRange('0', '9')] - '0';

    private static uint[] Ids(int first, int count) => [.. Enumerable.Range(first, count).Select(id => (uint)id)];
}

/// <summary>One page of a bag as it is shown on screen.</summary>
/// <param name="sorter">The bag's sort order, or null if the bag has none.</param>
/// <param name="container">The bag, or its first page if it has a sort order.</param>
/// <param name="firstSlot">Position of the page's first slot within the sorted bag.</param>
internal unsafe struct VisiblePage(ItemOrderModuleSorter* sorter, InventoryType container, int firstSlot)
{
    private readonly ItemOrderModuleSorter* sorter = sorter;

    // The bag of the last slot. Neighboring slots are mostly in the same one, so this saves
    // searching for it again.
    private InventoryType lastBag;
    private InventoryContainer* lastItems;

    /// <summary>The id of the item shown in a slot, or 0 if the slot is empty or not loaded.</summary>
    public uint GetItemId(int slot)
    {
        var bag = container;

        // Sorting a bag doesn't move the items themselves. The game keeps a list that says,
        // for each position on screen, on which page and in which slot the item really is.
        if (sorter != null)
        {
            var position = firstSlot + slot;
            if (position < 0 || position >= sorter->Items.LongCount)
                return 0;

            var entry = sorter->Items[position].Value;
            if (entry == null)
                return 0;

            bag += entry->Page;
            slot = entry->Slot;
        }

        if (lastItems == null || lastBag != bag)
        {
            lastBag = bag;
            lastItems = InventoryManager.Instance()->GetInventoryContainer(bag);
        }

        var items = lastItems;
        if (items == null || !items->IsLoaded || slot >= items->Size)
            return 0;

        var item = items->GetInventorySlot(slot);
        return item == null ? 0 : item->ItemId;
    }
}
