// Written by Claude, Anthropic's AI model. See README.md.

using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>A bag window: one mark for each slot.</summary>
internal sealed unsafe class BagWindow : MarkedWindow
{
    private readonly record struct Slot(int Number, nint Node, nint Component, IconMark Mark);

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

            var mark = new IconMark(node, images, (uint)number);
            slots.Add(new Slot(number, (nint)node, (nint)component, mark));
        }

        // Tell the window that it has new parts to draw.
        window->UldManager.UpdateDrawNodeList();
    }

    public override void Update()
    {
        // Which part of which bag this window shows right now. Null if it can't be determined.
        var page = BagLayouts.GetVisiblePage(window, name);

        foreach (var slot in slots)
        {
            var node = (AtkResNode*)slot.Node;
            var icon = ((AtkComponentDragDrop*)slot.Component)->AtkComponentIcon;
            var iconNode = (AtkResNode*)icon->OwnerNode;

            // The icon is hidden if the slot is empty or its item is being dragged.
            var iconId = iconNode->IsVisible() ? icon->IconId : 0;

            var state = page is { } p ? unlocks.GetState(p.GetItemId(slot.Number), iconId) : ItemState.Other;

            if (state == ItemState.Unlocked)
                slot.Mark.ShowCheckMarkTopRight(
                    new IconArea(node->X + iconNode->X, node->Y + iconNode->Y, iconNode->Width, iconNode->Height),
                    settings.Color);
            else if (state == ItemState.NotUnlocked && settings.ShowGlow && GetImageArea(node) is { } imageArea)
                slot.Mark.ShowGlow(imageArea, settings.GlowColor);
            else
                slot.Mark.Hide();
        }
    }

    public override void Remove()
    {
        // Free the check marks only once the window no longer lists them.
        foreach (var slot in slots)
            slot.Mark.Unlink();

        window->UldManager.UpdateDrawNodeList();

        foreach (var slot in slots)
            slot.Mark.Free();

        slots.Clear();
    }
}
