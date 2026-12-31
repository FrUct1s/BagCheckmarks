using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>A bag window: a check mark and a border for each slot.</summary>
internal sealed unsafe class BagWindow : MarkedWindow
{
    private readonly record struct Slot(int Number, nint Node, nint Component, IconMark CheckMark, IconMark Glow);

    // The borders are numbered from here on, the check marks from 0.
    private const uint GlowNumber = 1000;

    private readonly string name;
    private readonly Unlocks unlocks;
    private readonly Settings settings;
    private readonly List<Slot> slots = [];

    public BagWindow(AtkUnitBase* window, string name, MarkImages images, Unlocks unlocks, Settings settings)
        : base(window)
    {
        this.name = name;
        this.unlocks = unlocks;
        this.settings = settings;

        var nodeIds = BagLayouts.GetSlotNodeIds(name);
        for (var number = 0; number < nodeIds.Length; number++)
        {
            var node = window->GetNodeById(nodeIds[number]);
            var component = node == null ? null : node->GetAsAtkComponentDragDrop();
            if (component == null || component->AtkComponentIcon == null)
                continue;

            // The border goes behind the item count, so the number stays readable. If this icon
            // is built differently than expected, the border goes on top of it instead.
            var count = FindCount(component->AtkComponentIcon);
            var glow = count != null
                ? new IconMark(count, images, GlowNumber, behind: true)
                : new IconMark(node, images, GlowNumber + (uint)number);
            var checkMark = new IconMark(node, images, (uint)number);

            // Tell the icon that it has a new part to draw.
            component->AtkComponentIcon->UldManager.UpdateDrawNodeList();

            slots.Add(new Slot(number, (nint)node, (nint)component, checkMark, glow));
        }

        // Tell the window that it has new parts to draw.
        window->UldManager.UpdateDrawNodeList();
    }

    public override void Update()
    {
        // Which part of which bag this window shows right now, if that can be determined.
        var visiblePage = BagLayouts.GetVisiblePage(window, name);
        var hasPage = visiblePage.HasValue && (settings.ShowCheckMark || settings.ShowGlow);
        var page = visiblePage.GetValueOrDefault();

        foreach (var slot in slots)
        {
            var node = (AtkResNode*)slot.Node;
            var icon = ((AtkComponentDragDrop*)slot.Component)->AtkComponentIcon;
            var iconNode = (AtkResNode*)icon->OwnerNode;

            // The icon is hidden if the slot is empty or its item is being dragged.
            var iconId = iconNode->IsVisible() ? icon->IconId : 0;

            // Only look up the item if its icon says that it could unlock something.
            var state = hasPage && unlocks.CanBeMarked(iconId) ? unlocks.GetState(page.GetItemId(slot.Number), iconId) : ItemState.Other;

            if (state == ItemState.Unlocked && settings.ShowCheckMark)
            {
                // The item count is at the bottom right, so only go there if there is none.
                var area = new IconArea(node->X + iconNode->X, node->Y + iconNode->Y, iconNode->Width, iconNode->Height);
                if (ShowsCount(icon))
                    slot.CheckMark.ShowBagCheckMarkTopRight(area, settings.Color);
                else
                    slot.CheckMark.ShowBagCheckMarkBottomRight(area, settings.Color);
            }
            else
                slot.CheckMark.Hide();

            if (state == ItemState.NotUnlocked && settings.ShowGlow && icon->IconImage != null
                && GetArea((AtkResNode*)icon->IconImage, slot.Glow.Node->ParentNode) is { } imageArea)
                slot.Glow.ShowBagGlow(imageArea, settings.GlowColor);
            else
                slot.Glow.Hide();
        }
    }

    public override void Remove()
    {
        // Free our marks only once the window and its icons no longer list them.
        foreach (var slot in slots)
        {
            slot.CheckMark.Unlink();
            slot.Glow.Unlink();
            ((AtkComponentDragDrop*)slot.Component)->AtkComponentIcon->UldManager.UpdateDrawNodeList();
        }

        window->UldManager.UpdateDrawNodeList();

        foreach (var slot in slots)
        {
            slot.CheckMark.Free();
            slot.Glow.Free();
        }

        slots.Clear();
    }

    /// <summary>
    /// The part of an icon that holds the item count and is drawn after the picture, so that
    /// something put right behind it is on top of the picture. Null if there is no such part.
    /// </summary>
    private static AtkResNode* FindCount(AtkComponentIcon* icon)
    {
        var owner = (AtkResNode*)icon->OwnerNode;

        // Go up from the count until there is a neighbor, drawn earlier, that has the picture.
        for (var part = (AtkResNode*)icon->QuantityText; part != null && part != owner; part = part->ParentNode)
        {
            // "Next" means drawn earlier.
            for (var earlier = part->NextSiblingNode; earlier != null; earlier = earlier->NextSiblingNode)
            {
                if (Contains(earlier, (AtkResNode*)icon->IconImage))
                    return part;
            }
        }

        return null;
    }

    /// <summary>Whether the player can see an item count on this icon.</summary>
    private static bool ShowsCount(AtkComponentIcon* icon)
    {
        if (icon->QuantityText == null || icon->QuantityText->NodeText.IsEmpty)
            return false;

        // The text can be hidden together with the part it belongs to.
        var owner = (AtkResNode*)icon->OwnerNode;
        for (var part = (AtkResNode*)icon->QuantityText; part != null && part != owner; part = part->ParentNode)
        {
            if (!part->IsVisible())
                return false;
        }

        return true;
    }

    private static bool Contains(AtkResNode* part, AtkResNode* node)
    {
        while (node != null && node != part)
            node = node->ParentNode;

        return node != null;
    }
}
