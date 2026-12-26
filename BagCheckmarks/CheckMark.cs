// Written by Claude, Anthropic's AI model. See README.md.

using FFXIVClientStructs.FFXIV.Client.System.Memory;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>
/// The golden check mark from the game's own files. It is the one the game shows on the
/// item icon in tooltips, so it also follows texture mods.
/// </summary>
internal sealed unsafe class CheckMarkImage
{
    // Where the check mark is in the game's texture. The game loads the sharper
    // "_hr1" version by itself when high resolution UI is on; the numbers stay the same.
    private const string TexturePath = "ui/uld/RecipeNoteBook.tex";
    private const ushort Left = 60;
    private const ushort Top = 28;
    public const ushort Width = 28;
    public const ushort Height = 24;

    /// <summary>The image in the form the game's windows expect: a list with a single part.</summary>
    public AtkUldPartsList* PartsList { get; private set; }

    public CheckMarkImage()
    {
        // The game reads this memory, so it has to come from the game's own allocator.
        var asset = Allocate<AtkUldAsset>();
        asset->AtkTexture.Ctor();
        asset->AtkTexture.LoadTextureWithDefaultVersion(TexturePath);

        var part = Allocate<AtkUldPart>();
        part->UldAsset = asset;
        part->U = Left;
        part->V = Top;
        part->Width = Width;
        part->Height = Height;

        PartsList = Allocate<AtkUldPartsList>();
        PartsList->PartCount = 1;
        PartsList->Parts = part;
    }

    /// <summary>Gives the memory back. Only call this once no check mark uses the image any more.</summary>
    public void Free()
    {
        var part = PartsList->Parts;
        part->UldAsset->AtkTexture.ReleaseTexture();

        IMemorySpace.Free(part->UldAsset, (ulong)sizeof(AtkUldAsset));
        IMemorySpace.Free(part, (ulong)sizeof(AtkUldPart));
        IMemorySpace.Free(PartsList, (ulong)sizeof(AtkUldPartsList));
        PartsList = null;
    }

    private static T* Allocate<T>() where T : unmanaged
    {
        var memory = (T*)IMemorySpace.GetUISpace()->Malloc((ulong)sizeof(T), 8);
        IMemorySpace.Memset(memory, 0, (ulong)sizeof(T));
        return memory;
    }
}

/// <summary>
/// One check mark on one bag slot. It is a real part of the game's window, not an overlay,
/// so tooltips and other windows cover it as they should.
/// </summary>
internal sealed unsafe class CheckMark
{
    // The image has a soft glow around the check mark. Moving it by a few pixels
    // puts the mark itself, not the glow, into the corner of the icon.
    private const float OffsetX = 4;
    private const float OffsetY = -2;

    // Ids for our parts, far away from the ones the game uses.
    private const uint FirstNodeId = 0x42430000;

    private readonly AtkComponentDragDrop* slot;
    private readonly AtkImageNode* node;

    public CheckMark(AtkResNode* slotNode, AtkComponentDragDrop* slot, CheckMarkImage image, uint number)
    {
        this.slot = slot;

        node = IMemorySpace.GetUISpace()->Create<AtkImageNode>();
        node->Type = NodeType.Image;
        node->NodeId = FirstNodeId + number;
        node->NodeFlags = NodeFlags.AnchorTop | NodeFlags.AnchorLeft | NodeFlags.Enabled; // hidden at first
        node->PartsList = image.PartsList;
        node->PartId = 0;
        node->WrapMode = 1;
        node->SetWidth(CheckMarkImage.Width);
        node->SetHeight(CheckMarkImage.Height);
        node->SetScale(1, 1);
        node->SetAlpha(255);
        node->MultiplyRed = node->MultiplyGreen = node->MultiplyBlue = 100; // normal colours

        // Top right corner of the item icon.
        var icon = (AtkResNode*)slot->AtkComponentIcon->OwnerNode;
        node->SetPositionFloat(
            slotNode->X + icon->X + icon->Width - CheckMarkImage.Width + OffsetX,
            slotNode->Y + icon->Y + OffsetY);

        LinkAbove(slotNode);
    }

    /// <summary>The icon the slot shows right now, or 0 if it is empty or being dragged.</summary>
    public uint ShownIconId
    {
        get
        {
            var icon = slot->AtkComponentIcon;
            return icon->OwnerNode->IsVisible() ? icon->IconId : 0;
        }
    }

    public void SetVisible(bool visible)
    {
        if (node->IsVisible() != visible)
            node->ToggleVisibility(visible);
    }

    // The parts of a window form a linked list. "Previous" means drawn later, so on top.
    private void LinkAbove(AtkResNode* target)
    {
        var self = (AtkResNode*)node;
        self->ParentNode = target->ParentNode;
        self->NextSiblingNode = target;
        self->PrevSiblingNode = target->PrevSiblingNode;

        if (target->PrevSiblingNode != null)
            target->PrevSiblingNode->NextSiblingNode = self;

        target->PrevSiblingNode = self;
        self->ParentNode->ChildCount++;
    }

    /// <summary>Takes the check mark out of the window again.</summary>
    public void Unlink()
    {
        var self = (AtkResNode*)node;

        if (self->PrevSiblingNode != null)
            self->PrevSiblingNode->NextSiblingNode = self->NextSiblingNode;

        if (self->NextSiblingNode != null)
            self->NextSiblingNode->PrevSiblingNode = self->PrevSiblingNode;

        if (self->ParentNode->ChildNode == self)
            self->ParentNode->ChildNode = self->PrevSiblingNode;

        self->ParentNode->ChildCount--;
    }

    /// <summary>Gives the memory back. Call <see cref="Unlink"/> first.</summary>
    public void Free()
    {
        node->PartsList = null; // shared with the other check marks, so it must survive
        node->Destroy(true);
    }
}
