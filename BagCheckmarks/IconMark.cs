using System;
using FFXIVClientStructs.FFXIV.Client.System.Memory;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>The place of an icon inside a part of a window.</summary>
internal readonly record struct IconArea(float X, float Y, float Width, float Height);

/// <summary>
/// What we show on one icon: a check mark, a glowing border or nothing.
/// It is a real part of the game's window, not an overlay,
/// so tooltips and other windows cover it as they should.
/// </summary>
internal sealed unsafe class IconMark
{
    // The images have a soft glow around the mark, so they are placed a bit further out
    // than where the mark itself should be.

    // Bags: the mark is just inside the right corner of the icon, at the top if the item count is
    // at the bottom. From that corner to the top left corner of our image.
    private const float BagX = -24;
    private const float BagTopY = -2;
    private const float BagBottomY = -22;

    // Shops: where the market board has it, at the bottom of the icon and slightly past its
    // right edge. From the bottom right corner of the icon to the top left corner of our image.
    private const float BottomRightX = -17;
    private const float BottomRightY = -16;

    // Ids for our parts, far away from the ones the game uses.
    private const uint FirstNodeId = 0x42430000;

    // How to fill a node with an image: at its own size, or as large as the node.
    private const byte Tile = 1;
    private const byte Stretch = 2;

    private readonly AtkImageNode* node;

    /// <summary>
    /// Adds a hidden mark to a window: right on top of an existing part of it,
    /// or right behind that part.
    /// </summary>
    public IconMark(AtkResNode* neighbor, MarkImages images, uint number, bool behind = false)
    {
        node = IMemorySpace.GetUISpace()->Create<AtkImageNode>();
        node->Type = NodeType.Image;
        node->NodeId = FirstNodeId + number;
        node->NodeFlags = NodeFlags.AnchorTop | NodeFlags.AnchorLeft | NodeFlags.Enabled | NodeFlags.Visible;
        node->PartsList = images.PartsList;
        node->SetScale(1, 1);
        node->MultiplyRed = node->MultiplyGreen = node->MultiplyBlue = 100; // normal colors
        Hide();

        if (behind)
            LinkBehind(neighbor);
        else
            LinkAbove(neighbor);

        // Components, such as the rows of a list, don't count their children.
        if ((ushort)Node->ParentNode->Type < 1000)
            Node->ParentNode->ChildCount++;
    }

    public AtkResNode* Node => (AtkResNode*)node;

    /// <summary>Shows a check mark in the top right corner of an icon, for bags.</summary>
    public void ShowBagCheckMarkTopRight(IconArea icon, MarkColor color)
        => ShowCheckMark(icon.X + icon.Width + BagX, icon.Y + BagTopY, color);

    /// <summary>Shows a check mark in the bottom right corner of an icon, for bags.</summary>
    public void ShowBagCheckMarkBottomRight(IconArea icon, MarkColor color)
        => ShowCheckMark(icon.X + icon.Width + BagX, icon.Y + icon.Height + BagBottomY, color);

    /// <summary>Shows a check mark in the bottom right corner of an icon, for lists.</summary>
    public void ShowCheckMarkBottomRight(IconArea icon, MarkColor color)
        => ShowCheckMark(icon.X + icon.Width + BottomRightX, icon.Y + icon.Height + BottomRightY, color);

    private void ShowCheckMark(float x, float y, MarkColor color)
    {
        var (width, height) = MarkImages.CheckMarkSize(color);
        Show(MarkImages.CheckMark(color), x, y, width, height);
    }

    /// <summary>Shows a glowing border around an icon in a list.</summary>
    public void ShowGlow(IconArea icon, MarkColor color) => ShowGlow(icon, MarkImages.Glow(color));

    /// <summary>Shows a glowing border around an icon in a bag, with a faint line at the item count.</summary>
    public void ShowBagGlow(IconArea icon, MarkColor color) => ShowGlow(icon, MarkImages.BagGlow(color));

    private void ShowGlow(IconArea icon, ushort image)
    {
        var marginX = icon.Width * MarkImages.GlowMargin;
        var marginY = icon.Height * MarkImages.GlowMargin;

        Show(
            image,
            icon.X - marginX,
            icon.Y - marginY,
            (ushort)MathF.Round(icon.Width + (2 * marginX)),
            (ushort)MathF.Round(icon.Height + (2 * marginY)));
    }

    private void Show(ushort image, float x, float y, ushort width, ushort height)
    {
        // Only touch the window if something changed.
        if (node->PartId != image || node->Width != width || node->Height != height)
        {
            node->PartId = image;
            node->WrapMode = MarkImages.IsFromGame(image) ? Tile : Stretch;
            node->SetWidth(width);
            node->SetHeight(height);
            node->DrawFlags |= 1; // draw this again
        }

        if (node->X != x || node->Y != y)
            node->SetPositionFloat(x, y);

        if (node->Color.A != 255)
            node->SetAlpha(255);

        node->IsDrawDisabled = false;
    }

    // The game doesn't keep the position of invisible parts up to date, so a mark that
    // comes back could flash in its old place. That is why this makes it transparent instead.
    // That takes effect one frame later, so it is also not drawn from now on.
    public void Hide()
    {
        if (node->Color.A != 0)
            node->SetAlpha(0);

        node->IsDrawDisabled = true;
    }

    // The parts of a window form a linked list. "Previous" means drawn later, so on top.
    private void LinkAbove(AtkResNode* below)
    {
        Node->ParentNode = below->ParentNode;
        Node->NextSiblingNode = below;
        Node->PrevSiblingNode = below->PrevSiblingNode;

        if (below->PrevSiblingNode != null)
            below->PrevSiblingNode->NextSiblingNode = Node;

        below->PrevSiblingNode = Node;
    }

    // Only for a part that has something behind it already. See BagWindow.FindCount.
    private void LinkBehind(AtkResNode* above)
    {
        Node->ParentNode = above->ParentNode;
        Node->PrevSiblingNode = above;
        Node->NextSiblingNode = above->NextSiblingNode;

        above->NextSiblingNode->PrevSiblingNode = Node;
        above->NextSiblingNode = Node;
    }

    /// <summary>Takes the mark out of the window again.</summary>
    public void Unlink()
    {
        if (Node->PrevSiblingNode != null)
            Node->PrevSiblingNode->NextSiblingNode = Node->NextSiblingNode;

        if (Node->NextSiblingNode != null)
            Node->NextSiblingNode->PrevSiblingNode = Node->PrevSiblingNode;

        if (Node->ParentNode->ChildNode == Node)
            Node->ParentNode->ChildNode = Node->PrevSiblingNode;

        if ((ushort)Node->ParentNode->Type < 1000)
            Node->ParentNode->ChildCount--;
    }

    /// <summary>Gives the memory back. Call <see cref="Unlink"/> first.</summary>
    public void Free()
    {
        node->PartsList = null; // shared with the other marks, so it must survive
        node->Destroy(true);
    }
}
