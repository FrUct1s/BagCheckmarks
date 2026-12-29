// AI declaration: Copilot. Claude (Anthropic) writes, FrUct1s plans, reviews and tests. See README.md.

using System;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>One of the game's windows that we add check marks and borders to.</summary>
internal abstract unsafe class MarkedWindow(AtkUnitBase* window)
{
    protected readonly AtkUnitBase* window = window;

    /// <summary>Shows and hides our marks. Runs each time the game is about to draw the window.</summary>
    public abstract void Update();

    /// <summary>Takes our marks out of the window and frees them.</summary>
    public abstract void Remove();

    /// <summary>
    /// The place of the picture in an icon. The game's icons have some empty space around the
    /// picture. If the node isn't an icon with a picture inside, this is the place of the node.
    /// </summary>
    protected static IconArea? GetImageArea(AtkResNode* node)
    {
        var picture = node;

        var component = GetComponent(node, ComponentType.DragDrop);
        if (component != null && ((AtkComponentDragDrop*)component)->AtkComponentIcon != null)
            picture = (AtkResNode*)((AtkComponentDragDrop*)component)->AtkComponentIcon->OwnerNode;

        component = GetComponent(picture, ComponentType.Icon);
        if (component != null && ((AtkComponentIcon*)component)->IconImage != null)
            picture = (AtkResNode*)((AtkComponentIcon*)component)->IconImage;

        return GetArea(picture, node->ParentNode);
    }

    /// <summary>The place of a node inside another one, or null if it isn't inside or is hidden.</summary>
    protected static IconArea? GetArea(AtkResNode* node, AtkResNode* inside)
    {
        var area = new IconArea(0, 0, node->Width, node->Height);

        for (; node != null; node = node->ParentNode)
        {
            if (node == inside)
                return area;

            if (!node->IsVisible())
                return null;

            // A node is scaled around its origin.
            area = new IconArea(
                (area.X * node->ScaleX) + node->X + (node->OriginX * (1 - node->ScaleX)),
                (area.Y * node->ScaleY) + node->Y + (node->OriginY * (1 - node->ScaleY)),
                area.Width * node->ScaleX,
                area.Height * node->ScaleY);
        }

        return null;
    }

    /// <summary>The component of a node if it has one of the given types, otherwise null.</summary>
    protected static AtkComponentBase* GetComponent(AtkResNode* node, params ReadOnlySpan<ComponentType> types)
    {
        // Types from 1000 on are components: lists, rows, buttons and so on.
        if (node == null || (ushort)node->Type < 1000)
            return null;

        var component = ((AtkComponentNode*)node)->Component;
        return component != null && types.Contains(component->GetComponentType()) ? component : null;
    }
}
