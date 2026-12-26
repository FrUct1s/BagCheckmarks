// Written by Claude, Anthropic's AI model. See README.md.

using System;
using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;

namespace BagCheckmarks;

/// <summary>
/// A shop window: one check mark inside each row of the list. The game moves it along with the
/// row and cuts it off at the edge of the list, just like the icon.
/// A shop has only as many rows as fit on screen and fills them with other items while you
/// scroll. Each kind of shop stores its items differently, so this reads the name in the row.
/// </summary>
internal sealed unsafe class ShopWindow : MarkedWindow
{
    /// <summary>The game's internal names of the shop windows.</summary>
    public static readonly string[] Names =
    [
        "Shop",                  // merchants that take gil
        "ShopExchangeItem",      // items for other items
        "ShopExchangeCurrency",  // items for tomestones, tribal currencies and so on
        "InclusionShop",         // shops with categories, such as scrips
        "GrandCompanyExchange",  // items for company seals
        "FreeCompanyCreditShop", // items for company credits
    ];

    private sealed class Row(nint icon, CheckMark mark)
    {
        public readonly nint Icon = icon;
        public readonly CheckMark Mark = mark;

        // The items that fit the texts in the row, remembered until the texts change.
        public int TextHash;
        public List<Item>? Items;
    }

    private readonly CheckMarkImages images;
    private readonly Unlocks unlocks;
    private readonly Settings settings;

    // The rows that have a check mark. The key is the row's address in memory.
    private readonly Dictionary<nint, Row> rows = [];

    public ShopWindow(AtkUnitBase* window, CheckMarkImages images, Unlocks unlocks, Settings settings) : base(window)
    {
        this.images = images;
        this.unlocks = unlocks;
        this.settings = settings;
    }

    public override void Update()
    {
        if (!unlocks.KnowsNames)
            return;

        foreach (var pointer in FindRows())
        {
            var component = (AtkComponentBase*)pointer;
            var row = GetRow(component) ?? AddMark(component);
            if (row == null)
                continue;

            var icon = (AtkResNode*)row.Icon;
            if (settings.ShowInShops && icon->IsVisible() && IsUnlocked(component, row))
                row.Mark.ShowBottomRight(icon->X + icon->Width, icon->Y + icon->Height, settings.Color);
            else
                row.Mark.Hide();
        }
    }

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
        var found = new List<nint>();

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
        var icon = settings.ShowInShops ? FindIcon(component) : null;
        if (icon == null)
            return null;

        var row = new Row((nint)icon, new CheckMark(icon, images, 0));
        rows[(nint)component] = row;

        // Tell the row that it has a new part to draw.
        component->UldManager.UpdateDrawNodeList();
        return row;
    }

    private bool IsUnlocked(AtkComponentBase* component, Row row)
    {
        // Looking up names is the slow part, so only do it when the row shows something else.
        var hash = new HashCode();
        foreach (var node in component->UldManager.Nodes)
        {
            if (IsVisibleText(node.Value))
                hash.AddBytes(((AtkTextNode*)node.Value)->NodeText.AsSpan());
        }

        var textHash = hash.ToHashCode();
        if (row.Items == null || row.TextHash != textHash)
        {
            row.Items = FindItems(component);
            row.TextHash = textHash;
        }

        // Always ask again whether they are unlocked, so that it's right after using an item.
        return unlocks.AreUnlocked(row.Items);
    }

    /// <summary>Reads the texts of a row until one is the name of an item that unlocks something.</summary>
    private List<Item> FindItems(AtkComponentBase* component)
    {
        foreach (var node in component->UldManager.Nodes)
        {
            if (!IsVisibleText(node.Value))
                continue;

            var name = Unlocks.CleanName(
                new ReadOnlySeStringSpan(((AtkTextNode*)node.Value)->NodeText.AsSpan()).ExtractText());

            if (name.Length > 0 && unlocks.FindItems(name) is { Count: > 0 } items)
                return items;
        }

        return [];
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

            // Depending on the shop, the icon is a component of its own or a plain square image.
            var isIcon = GetComponent(node, ComponentType.Icon, ComponentType.DragDrop) != null;
            var isSquareImage = node->Type == NodeType.Image
                && node->Width is >= 20 and <= 64 && Math.Abs(node->Width - node->Height) <= 6;

            if ((isIcon || isSquareImage) && GetPosition(node, (AtkResNode*)row->OwnerNode) is { } position && position.X < bestX)
            {
                best = node;
                bestX = position.X;
            }
        }

        return best;
    }

    /// <summary>The component of a node if it has one of the given types, otherwise null.</summary>
    private static AtkComponentBase* GetComponent(AtkResNode* node, params ReadOnlySpan<ComponentType> types)
    {
        // Types from 1000 on are components: lists, rows, buttons and so on.
        if (node == null || (ushort)node->Type < 1000)
            return null;

        var component = ((AtkComponentNode*)node)->Component;
        return component != null && types.Contains(component->GetComponentType()) ? component : null;
    }

    /// <summary>The position of a node inside another one, or null if it isn't inside or is hidden.</summary>
    private static (float X, float Y)? GetPosition(AtkResNode* node, AtkResNode* inside)
    {
        var (x, y) = (0f, 0f);

        for (; node != null; node = node->ParentNode)
        {
            if (node == inside)
                return (x, y);

            if (!node->IsVisible())
                return null;

            x += node->X;
            y += node->Y;
        }

        return null;
    }
}
