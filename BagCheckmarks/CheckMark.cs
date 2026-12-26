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

    private readonly AtkImageNode* node;

    /// <summary>Adds a hidden check mark to a window, right on top of an existing part of it.</summary>
    public CheckMark(AtkResNode* below, CheckMarkImages images, uint number)
    {
        node = IMemorySpace.GetUISpace()->Create<AtkImageNode>();
        node->Type = NodeType.Image;
        node->NodeId = FirstNodeId + number;
        node->NodeFlags = NodeFlags.AnchorTop | NodeFlags.AnchorLeft | NodeFlags.Enabled | NodeFlags.Visible;
        node->PartsList = images.PartsList;
        node->WrapMode = 1;
        node->SetScale(1, 1);
        node->MultiplyRed = node->MultiplyGreen = node->MultiplyBlue = 100; // normal colors
        UseColor(CheckMarkColor.Golden);
        Hide();

        LinkAbove(below);
    }

    public AtkResNode* Node => (AtkResNode*)node;

    /// <summary>Shows the check mark in the top right corner of an icon, for bags.</summary>
    public void ShowTopRight(float iconRight, float iconTop, CheckMarkColor color)
        => Show(iconRight + TopRightX, iconTop + TopRightY, color);

    /// <summary>Shows the check mark in the bottom right corner of an icon, for lists.</summary>
    public void ShowBottomRight(float iconRight, float iconBottom, CheckMarkColor color)
        => Show(iconRight + BottomRightX, iconBottom + BottomRightY, color);

    private void Show(float x, float y, CheckMarkColor color)
    {
        if (node->PartId != (ushort)color)
            UseColor(color);

        if (node->X != x || node->Y != y)
            node->SetPositionFloat(x, y);

        if (node->Color.A != 255)
            node->SetAlpha(255);

        node->IsDrawDisabled = false;
    }

    // The game doesn't keep the position of invisible parts up to date, so a check mark that
    // comes back could flash in its old place. That is why this makes it transparent instead.
    // That takes effect one frame later, so it is also not drawn from now on.
    public void Hide()
    {
        if (node->Color.A != 0)
            node->SetAlpha(0);

        node->IsDrawDisabled = true;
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

        // Components, such as the rows of a list, don't count their children.
        if ((ushort)Node->ParentNode->Type < 1000)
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

        if ((ushort)Node->ParentNode->Type < 1000)
            Node->ParentNode->ChildCount--;
    }

    /// <summary>Gives the memory back. Call <see cref="Unlink"/> first.</summary>
    public void Free()
    {
        node->PartsList = null; // shared with the other check marks, so it must survive
        node->Destroy(true);
    }
}
