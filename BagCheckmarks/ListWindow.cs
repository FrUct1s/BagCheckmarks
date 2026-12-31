using System;
using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;

namespace BagCheckmarks;

/// <summary>
/// A shop or the market board: one mark inside each row of the list. The game moves it along with the
/// row and cuts it off at the edge of the list, just like the icon.
/// A list has only as many rows as fit on screen and fills them with other items while you
/// scroll. Each kind of window stores its items differently, so this reads the name in the row.
/// Only if several items fit the name, for example because it is cut off, it asks the window for the item's id.
/// </summary>
internal sealed unsafe class ListWindow : MarkedWindow
{
    /// <summary>The game's internal names of the shop windows.</summary>
    public static readonly string[] ShopNames =
    [
        "Shop",                  // merchants that take gil
        "ShopExchangeItem",      // items for other items
        "ShopExchangeCurrency",  // items for tomestones, tribal currencies and so on
        "InclusionShop",         // shops with categories, such as scrips
        "GrandCompanyExchange",  // items for company seals
        "FreeCompanyCreditShop", // items for company credits
    ];

    /// <summary>The market board. Only the search results; the offers for an item have no names.</summary>
    public const string MarketBoardName = "ItemSearch";

    private sealed class Row(nint icon, IconMark mark)
    {
        public readonly nint Icon = icon;
        public readonly IconMark Mark = mark;

        // The items that fit the texts in the row, remembered until the texts change.
        public int TextHash;
        public List<Item>? Items;
    }

    private readonly MarkImages images;
    private readonly Unlocks unlocks;
    private readonly Settings settings;
    private readonly string name;
    private readonly bool isMarketBoard;

    // The rows that have a check mark. The key is the row's address in memory.
    private readonly Dictionary<nint, Row> rows = [];

    // The result of FindRows, kept so that it doesn't need new memory for every frame.
    private readonly List<nint> found = [];

    public ListWindow(AtkUnitBase* window, string name, MarkImages images, Unlocks unlocks, Settings settings)
        : base(window)
    {
        this.images = images;
        this.unlocks = unlocks;
        this.settings = settings;
        this.name = name;
        isMarketBoard = name == MarketBoardName;
    }

    public override void Update()
    {
        // Switched off in the settings, and no marks left to hide.
        if (!IsWanted && rows.Count == 0)
            return;

        if (!unlocks.KnowsNames)
            return;

        foreach (var pointer in FindRows())
        {
            var component = (AtkComponentBase*)pointer;

            // A list keeps spare rows. Nobody sees those, so leave them until they are used.
            if (component->OwnerNode == null || !((AtkResNode*)component->OwnerNode)->IsVisible())
                continue;

            var row = GetRow(component) ?? AddMark(component);
            if (row == null)
                continue;

            var icon = (AtkResNode*)row.Icon;
            var state = IsWanted ? GetState(component, row) : ItemState.Other;

            if (state == ItemState.Unlocked && settings.ShowCheckMark && NeedsCheckMark(row) && GetArea(icon, icon->ParentNode) is { } area)
                row.Mark.ShowCheckMarkBottomRight(area, settings.Color);
            else if (state == ItemState.NotUnlocked && settings.ShowGlow && GetImageArea(icon) is { } imageArea)
                row.Mark.ShowGlow(imageArea, settings.GlowColor);
            else
                row.Mark.Hide();
        }
    }

    /// <summary>Whether the settings say that this window gets marks.</summary>
    private bool IsWanted => (isMarketBoard ? settings.ShowOnMarketBoard : settings.ShowInShops)
        && (settings.ShowCheckMark || settings.ShowGlow);

    /// <summary>
    /// The market board has the game's own check marks, except on coffers, treasure maps, faded rolls and exchange items.
    /// </summary>
    private bool NeedsCheckMark(Row row)
        => !isMarketBoard || (row.Items is { } items && unlocks.HaveContents(items));

    public override void Remove()
    {
        // Only touch rows that still exist.
        foreach (var pointer in FindRows())
        {
            var component = (AtkComponentBase*)pointer;
            if (GetRow(component) is not { } row)
                continue;

            // Free the check mark only once the row no longer lists it.
            row.Mark.Unlink();
            component->UldManager.UpdateDrawNodeList();
            row.Mark.Free();
        }

        rows.Clear();
    }

    /// <summary>All rows of all lists in the window, also those that are hidden right now.</summary>
    private List<nint> FindRows()
    {
        found.Clear();

        foreach (var node in window->UldManager.Nodes)
        {
            var list = GetComponent(node.Value, ComponentType.List, ComponentType.TreeList);
            if (list == null)
                continue;

            foreach (var child in list->UldManager.Nodes)
            {
                var row = GetComponent(child.Value, ComponentType.ListItemRenderer);
                if (row != null)
                    found.Add((nint)row);
            }
        }

        return found;
    }

    /// <summary>What we know about a row, or null if it doesn't have a check mark.</summary>
    private Row? GetRow(AtkComponentBase* component)
    {
        if (!rows.TryGetValue((nint)component, out var row))
            return null;

        // The game or another plugin can replace the rows. A new one may then be at the same
        // address, so make sure that this one really has our check mark.
        foreach (var node in component->UldManager.Nodes)
        {
            if (node.Value == row.Mark.Node)
                return row;
        }

        // The old row was destroyed together with our check mark.
        rows.Remove((nint)component);
        return null;
    }

    private Row? AddMark(AtkComponentBase* component)
    {
        var icon = IsWanted ? FindIcon(component) : null;
        if (icon == null)
            return null;

        var row = new Row((nint)icon, new IconMark(icon, images, 0));
        rows[(nint)component] = row;

        // Tell the row that it has a new part to draw.
        component->UldManager.UpdateDrawNodeList();
        return row;
    }

    private ItemState GetState(AtkComponentBase* component, Row row)
    {
        // Looking up names is the slow part, so only do it when the row shows something else.
        var hash = new HashCode();
        foreach (var node in component->UldManager.Nodes)
        {
            if (IsVisibleText(node.Value))
                hash.AddBytes(((AtkTextNode*)node.Value)->NodeText.AsSpan());
        }

        // Two items can look the same in the list, so the id counts too.
        var itemId = GetItemId(((AtkComponentListItemRenderer*)component)->ListItemIndex);
        hash.Add(itemId);

        var textHash = hash.ToHashCode();
        if (row.Items == null || row.TextHash != textHash)
        {
            row.Items = FindItems(component, itemId);
            row.TextHash = textHash;
        }

        // Whether they are unlocked can change while the window is open, so don't remember that here.
        return unlocks.GetState(row.Items);
    }

    /// <summary>Reads the texts of a row until one is the name of an item that unlocks something.</summary>
    /// <param name="itemId">The id from <see cref="GetItemId"/>, or 0.</param>
    private List<Item> FindItems(AtkComponentBase* component, uint itemId)
    {
        foreach (var node in component->UldManager.Nodes)
        {
            if (!IsVisibleText(node.Value))
                continue;

            var text = Unlocks.CleanName(
                new ReadOnlySeStringSpan(((AtkTextNode*)node.Value)->NodeText.AsSpan()).ExtractText());

            if (text.Length == 0 || unlocks.FindItems(text) is not { Count: > 0 } items)
                continue;

            // The id only chooses between items that fit the name. If a game patch moves the ids
            // to another place, none of them fits any more and it works by name alone.
            var exact = items.Count > 1 ? items.FindIndex(item => item.RowId == itemId) : -1;
            return exact >= 0 ? [items[exact]] : items;
        }

        return [];
    }

    /// <summary>The item at a position in the list, or 0 if the window isn't known to store it.</summary>
    private uint GetItemId(int index)
    {
        if (index < 0)
            return 0;

        switch (name)
        {
            case "Shop" or "ShopExchangeItem" or "ShopExchangeCurrency":
                var shop = AgentShop.Instance();
                return shop != null && index < shop->ItemReceiveSpan.Length ? shop->ItemReceiveSpan[index].ItemId : 0;

            case MarketBoardName:
                var search = AgentItemSearch.Instance();
                return search != null && index < search->ListingPageItemCount && index < search->ListingPageItems.Length
                    ? search->ListingPageItems[index].ItemId : 0;

            default:
                return 0;
        }
    }

    private static bool IsVisibleText(AtkResNode* node)
        => node != null && node->Type == NodeType.Text && node->IsVisible();

    /// <summary>The leftmost icon of a row. Icons further right show the price.</summary>
    private static AtkResNode* FindIcon(AtkComponentBase* row)
    {
        AtkResNode* best = null;
        var bestX = float.MaxValue;

        foreach (var pointer in row->UldManager.Nodes)
        {
            var node = pointer.Value;
            if (node == null)
                continue;

            // Depending on the window, the icon is a component of its own or a plain square image.
            var isIcon = GetComponent(node, ComponentType.Icon, ComponentType.DragDrop) != null;
            var isSquareImage = node->Type == NodeType.Image
                && node->Width is >= 20 and <= 64 && Math.Abs(node->Width - node->Height) <= 6;

            if ((isIcon || isSquareImage) && GetArea(node, (AtkResNode*)row->OwnerNode) is { } area && area.X < bestX)
            {
                best = node;
                bestX = area.X;
            }
        }

        return best;
    }
}
