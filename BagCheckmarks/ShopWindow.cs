// Written by Claude, Anthropic's AI model. See README.md.

using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.ReadOnly;

namespace BagCheckmarks;

/// <summary>
/// A shop window. Shops reuse a handful of rows while you scroll, and each kind of shop stores
/// its items differently. So this looks at what is on screen: it reads the item name in each
/// row and puts a check mark on the icon in front of it.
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

    // More rows than a shop can show at once, even with plugins that make the list longer.
    private const int MaxRows = 60;

    private readonly Unlocks unlocks;
    private readonly Settings settings;

    public ShopWindow(AtkUnitBase* window, CheckMarkImages images, Unlocks unlocks, Settings settings) : base(window)
    {
        this.unlocks = unlocks;
        this.settings = settings;

        // Find the topmost part of the window and stack the check marks on top of it.
        var top = window->RootNode->ChildNode;
        if (top == null)
            return;

        while (top->PrevSiblingNode != null)
            top = top->PrevSiblingNode;

        for (var row = 0; row < MaxRows; row++)
        {
            var mark = new CheckMark(top, images, (uint)row);
            marks.Add(mark);
            top = mark.Node;
        }

        // Tell the window that it has new parts to draw.
        window->UldManager.UpdateDrawNodeList();
    }

    public override void Update()
    {
        var used = 0;

        if (settings.ShowInShops)
        {
            foreach (var pointer in window->UldManager.Nodes)
            {
                var list = GetComponent(pointer.Value, ComponentType.List, ComponentType.TreeList);
                if (list != null)
                    UpdateList(list, pointer.Value, ref used);
            }
        }

        foreach (var mark in marks.Skip(used))
            mark.Hide();
    }

    private void UpdateList(AtkComponentBase* list, AtkResNode* listNode, ref int used)
    {
        if (GetPosition(listNode, window->RootNode) is not { } listPosition)
            return;

        foreach (var pointer in list->UldManager.Nodes)
        {
            var row = GetComponent(pointer.Value, ComponentType.ListItemRenderer);
            if (row == null || used >= marks.Count || !IsRowUnlocked(row))
                continue;

            var icon = FindIcon(row);
            if (icon == null || GetPosition(icon, listNode) is not { } iconPosition)
                continue;

            // Rows at the edge of the list can be cut off. Only draw what fits.
            if (iconPosition.Y < 0 || iconPosition.Y + CheckMark.MarkBottom > listNode->Height)
                continue;

            marks[used++].Show(
                listPosition.X + iconPosition.X + icon->Width,
                listPosition.Y + iconPosition.Y,
                settings.Color);
        }
    }

    /// <summary>Reads the texts of a row until one is the name of an item that unlocks something.</summary>
    private bool IsRowUnlocked(AtkComponentBase* row)
    {
        foreach (var pointer in row->UldManager.Nodes)
        {
            var node = pointer.Value;
            if (node == null || node->Type != NodeType.Text || !node->IsVisible())
                continue;

            var name = ToName(((AtkTextNode*)node)->NodeText.AsSpan());
            if (name.Length > 0 && unlocks.IsUnlocked(name) is { } unlocked)
                return unlocked;
        }

        return false;
    }

    /// <summary>The leftmost icon of a row. Icons further right show the price.</summary>
    private static AtkResNode* FindIcon(AtkComponentBase* row)
    {
        AtkResNode* best = null;
        var bestX = float.MaxValue;

        foreach (var pointer in row->UldManager.Nodes)
        {
            var node = pointer.Value;
            if (node == null || !node->IsVisible())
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

    /// <summary>The component of a visible node if it has one of the given types, otherwise null.</summary>
    private static AtkComponentBase* GetComponent(AtkResNode* node, params ReadOnlySpan<ComponentType> types)
    {
        // Types from 1000 on are components: lists, rows, buttons and so on.
        if (node == null || (ushort)node->Type < 1000 || !node->IsVisible())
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

    private static string ToName(ReadOnlySpan<byte> text)
        => Unlocks.CleanName(new ReadOnlySeStringSpan(text).ExtractText());
}
