// Written by Claude, Anthropic's AI model. See README.md.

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

    /// <summary>The images in the form the game's windows expect.</summary>
    public AtkUldPartsList* PartsList { get; private set; }

    public CheckMarkImages()
    {
        // The game reads this memory, so it has to come from the game's own allocator.
        var parts = Allocate<AtkUldPart>(Sources.Length);

        for (var i = 0; i < Sources.Length; i++)
        {
            var asset = Allocate<AtkUldAsset>();
            asset->AtkTexture.Ctor();
            asset->AtkTexture.LoadTextureWithDefaultVersion(Sources[i].Texture);

            parts[i].UldAsset = asset;
            parts[i].U = Sources[i].Left;
            parts[i].V = Sources[i].Top;
            parts[i].Width = Sources[i].Width;
            parts[i].Height = Sources[i].Height;
        }

        PartsList = Allocate<AtkUldPartsList>();
        PartsList->PartCount = (uint)Sources.Length;
        PartsList->Parts = parts;
    }

    /// <summary>Gives the memory back. Only call this once no check mark uses the images any more.</summary>
    public void Free()
    {
        for (var i = 0; i < Sources.Length; i++)
        {
            var asset = PartsList->Parts[i].UldAsset;
            asset->AtkTexture.ReleaseTexture();
            IMemorySpace.Free(asset, (ulong)sizeof(AtkUldAsset));
        }

        IMemorySpace.Free(PartsList->Parts, (ulong)(sizeof(AtkUldPart) * Sources.Length));
        IMemorySpace.Free(PartsList, (ulong)sizeof(AtkUldPartsList));
        PartsList = null;
    }

    private static T* Allocate<T>(int count = 1) where T : unmanaged
    {
        var size = (ulong)(sizeof(T) * count);
        var memory = (T*)IMemorySpace.GetUISpace()->Malloc(size, 8);
        IMemorySpace.Memset(memory, 0, size);
        return memory;
    }
}

/// <summary>
/// One check mark. It is a real part of the game's window, not an overlay,
/// so tooltips and other windows cover it as they should.
/// </summary>
internal sealed unsafe class CheckMark
{
    // From the top right corner of an item icon to the top left corner of our image.
    // The images have a soft glow, so this puts the mark itself 2 pixels inside the icon.
    private const float OffsetX = -24;
    private const float OffsetY = -2;

    /// <summary>The part of an icon that a check mark covers, measured from its top right corner.</summary>
    public const float MarkBottom = 18;

    // Ids for our parts, far away from the ones the game uses.
    private const uint FirstNodeId = 0x42430000;

    private readonly AtkImageNode* node;

    /// <summary>Adds a hidden check mark to a window, right on top of an existing part of it.</summary>
    public CheckMark(AtkResNode* below, CheckMarkImages images, uint number)
    {
        node = IMemorySpace.GetUISpace()->Create<AtkImageNode>();
        node->Type = NodeType.Image;
        node->NodeId = FirstNodeId + number;
        node->NodeFlags = NodeFlags.AnchorTop | NodeFlags.AnchorLeft | NodeFlags.Enabled; // hidden at first
        node->PartsList = images.PartsList;
        node->WrapMode = 1;
        node->SetScale(1, 1);
        node->SetAlpha(255);
        node->MultiplyRed = node->MultiplyGreen = node->MultiplyBlue = 100; // normal colors
        UseColor(CheckMarkColor.Golden);

        LinkAbove(below);
    }

    public AtkResNode* Node => (AtkResNode*)node;

    /// <summary>Shows the check mark in the top right corner of an icon.</summary>
    /// <param name="iconRight">The icon's right edge.</param>
    /// <param name="iconTop">The icon's top edge.</param>
    public void Show(float iconRight, float iconTop, CheckMarkColor color)
    {
        if (node->PartId != (ushort)color)
            UseColor(color);

        var x = iconRight + OffsetX;
        var y = iconTop + OffsetY;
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

    private void UseColor(CheckMarkColor color)
    {
        var part = node->PartsList->Parts[(int)color];
        node->PartId = (ushort)color;
        node->SetWidth(part.Width);
        node->SetHeight(part.Height);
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
        node->PartsList = null; // shared with the other check marks, so it must survive
        node->Destroy(true);
    }
}
