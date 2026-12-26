// Written by Claude, Anthropic's AI model. See README.md.

using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>One of the game's windows that we add check marks to.</summary>
internal abstract unsafe class MarkedWindow(AtkUnitBase* window)
{
    protected readonly AtkUnitBase* window = window;

    /// <summary>Shows and hides the check marks. Runs each time the game is about to draw the window.</summary>
    public abstract void Update();

    /// <summary>Takes our check marks out of the window and frees them.</summary>
    public abstract void Remove();
}
