// Written by Claude, Anthropic's AI model. See README.md.

using System;
using FFXIVClientStructs.FFXIV.Client.System.Memory;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>
/// The golden and the green check mark from the game's own files. The golden one is the check
/// mark the game shows on the item icon in tooltips. Both also follow texture mods.
/// </summary>
internal sealed unsafe class CheckMarkImages
{
    /// <summary>Where a check mark is inside one of the game's textures.</summary>
    private readonly record struct Source(string Texture, ushort Left, ushort Top, ushort Width, ushort Height);

    // In the order of CheckMarkColor. The game loads the sharper "_hr1" version of a texture
    // by itself when high resolution UI is on; the numbers stay the same.
    // Both images are cut out so that the mark itself starts about 4 pixels from the left and top.
    private static readonly Source[] Sources =
    [
        new("ui/uld/RecipeNoteBook.tex", 60, 28, 28, 24), // golden
        new("ui/uld/ListIcon.tex", 0, 25, 24, 23),        // green
    ];

    private readonly AtkUldPart* images;

    /// <summary>One of the images: its texture, and where the check mark is in it.</summary>
    public AtkUldPart Get(CheckMarkColor color) => images[(int)color];

    public CheckMarkImages()
    {
        // The game reads this memory, so it has to come from the game's own allocator.
        images = GameMemory.Allocate<AtkUldPart>(Sources.Length);

        for (var i = 0; i < Sources.Length; i++)
        {
            var asset = GameMemory.Allocate<AtkUldAsset>();
            asset->AtkTexture.Ctor();
            asset->AtkTexture.LoadTextureWithDefaultVersion(Sources[i].Texture);

            images[i].UldAsset = asset;
            images[i].U = Sources[i].Left;
            images[i].V = Sources[i].Top;
            images[i].Width = Sources[i].Width;
            images[i].Height = Sources[i].Height;
        }
    }

    /// <summary>Gives the memory back. Only call this once no check mark uses the images any more.</summary>
    public void Free()
    {
        for (var i = 0; i < Sources.Length; i++)
        {
            var asset = images[i].UldAsset;
            asset->AtkTexture.ReleaseTexture();
            GameMemory.Free(asset);
        }

        GameMemory.Free(images, Sources.Length);
    }
}

/// <summary>Memory that the game reads too.</summary>
internal static unsafe class GameMemory
{
    public static T* Allocate<T>(int count = 1) where T : unmanaged
    {
        var size = (ulong)(sizeof(T) * count);
        var memory = (T*)IMemorySpace.GetUISpace()->Malloc(size, 8);
        IMemorySpace.Memset(memory, 0, size);
        return memory;
    }

    public static void Free<T>(T* memory, int count = 1) where T : unmanaged
        => IMemorySpace.Free(memory, (ulong)(sizeof(T) * count));
}

/// <summary>
/// One check mark. It is a real part of the game's window, not an overlay,
/// so tooltips and other windows cover it as they should.
/// </summary>
internal sealed unsafe class CheckMark
{
    // The images have a soft glow around the mark, so they are placed a bit further out
    // than where the mark itself should be.

    // Bags: the mark is just inside the top right corner of the icon.
    // From that corner to the top left corner of our image.
    private const float TopRightX = -24;
    private const float TopRightY = -2;

    // Shops: where the market board has it, at the bottom of the icon and slightly past its
    // right edge. From the bottom right corner of the icon to the top left corner of our image.
    private const float BottomRightX = -17;
    private const float BottomRightY = -16;

    // Ids for our parts, far away from the ones the game uses.
    private const uint FirstNodeId = 0x42430000;

    private readonly CheckMarkImages images;
    private readonly AtkImageNode* node;

    // What the node shows. Each check mark has its own, so that each can be cut off on its own.
    private readonly AtkUldPartsList* partsList;

    /// <summary>Adds a hidden check mark to a window, right on top of an existing part of it.</summary>
    public CheckMark(AtkResNode* below, CheckMarkImages images, uint number)
    {
        this.images = images;

        partsList = GameMemory.Allocate<AtkUldPartsList>();
        partsList->PartCount = 1;
        partsList->Parts = GameMemory.Allocate<AtkUldPart>();
        partsList->Parts[0] = images.Get(CheckMarkColor.Golden);

        node = IMemorySpace.GetUISpace()->Create<AtkImageNode>();
        node->Type = NodeType.Image;
        node->NodeId = FirstNodeId + number;
        node->NodeFlags = NodeFlags.AnchorTop | NodeFlags.AnchorLeft | NodeFlags.Enabled; // hidden at first
        node->PartsList = partsList;
        node->WrapMode = 1;
        node->SetScale(1, 1);
        node->SetAlpha(255);
        node->MultiplyRed = node->MultiplyGreen = node->MultiplyBlue = 100; // normal colors

        LinkAbove(below);
    }

    public AtkResNode* Node => (AtkResNode*)node;

    /// <summary>Shows the check mark in the top right corner of an icon, for bags.</summary>
    public void ShowTopRight(float iconRight, float iconTop, CheckMarkColor color)
        => Show(iconRight + TopRightX, iconTop + TopRightY, color, float.MinValue, float.MaxValue);

    /// <summary>
    /// Shows the check mark in the bottom right corner of an icon, for lists. Like the row it is
    /// on, it is cut off where the list ends.
    /// </summary>
    public void ShowBottomRight(float iconRight, float iconBottom, CheckMarkColor color, float listTop, float listBottom)
        => Show(iconRight + BottomRightX, iconBottom + BottomRightY, color, listTop, listBottom);

    private void Show(float x, float y, CheckMarkColor color, float minY, float maxY)
    {
        var image = images.Get(color);

        // How many pixels to cut off at the top and at the bottom.
        var cutTop = Math.Clamp((int)MathF.Ceiling(minY - y), 0, image.Height);
        var cutBottom = Math.Clamp((int)MathF.Ceiling(y + image.Height - maxY), 0, image.Height);

        var height = image.Height - cutTop - cutBottom;
        if (height <= 0)
        {
            Hide();
            return;
        }

        image.V += (ushort)cutTop;
        image.Height = (ushort)height;
        y += cutTop;

        // Only touch the window if something changed.
        ref var shown = ref partsList->Parts[0];
        if (shown.UldAsset != image.UldAsset || shown.V != image.V || shown.Height != image.Height
            || node->Width != image.Width || node->Height != image.Height)
        {
            shown = image;
            node->SetWidth(image.Width);
            node->SetHeight(image.Height);
            node->DrawFlags |= 1; // draw this again
        }

        if (node->X != x || node->Y != y)
            node->SetPositionFloat(x, y);

        if (!node->IsVisible())
            node->ToggleVisibility(true);
    }

    public void Hide()
    {
        if (node->IsVisible())
            node->ToggleVisibility(false);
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
        Node->ParentNode->ChildCount++;
    }

    /// <summary>Takes the check mark out of the window again.</summary>
    public void Unlink()
    {
        if (Node->PrevSiblingNode != null)
            Node->PrevSiblingNode->NextSiblingNode = Node->NextSiblingNode;

        if (Node->NextSiblingNode != null)
            Node->NextSiblingNode->PrevSiblingNode = Node->PrevSiblingNode;

        if (Node->ParentNode->ChildNode == Node)
            Node->ParentNode->ChildNode = Node->PrevSiblingNode;

        Node->ParentNode->ChildCount--;
    }

    /// <summary>Gives the memory back. Call <see cref="Unlink"/> first.</summary>
    public void Free()
    {
        // We allocated the image list, so we free it. The texture itself is shared and stays.
        node->PartsList = null;
        node->Destroy(true);
        GameMemory.Free(partsList->Parts);
        GameMemory.Free(partsList);
    }
}
