// Written by Claude, Anthropic's AI model. See README.md.

using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace BagCheckmarks;

/// <summary>One of the game's windows that we added check marks to.</summary>
internal abstract unsafe class MarkedWindow(AtkUnitBase* window)
{
    protected readonly AtkUnitBase* window = window;
    protected readonly List<CheckMark> marks = [];

    /// <summary>Shows and hides the check marks. Runs each time the game is about to draw the window.</summary>
    public abstract void Update();

    /// <summary>Takes our check marks out of the window and frees them.</summary>
    public void Remove()
    {
        // Free the check marks only once the window no longer lists them.
        foreach (var mark in marks)
            mark.Unlink();

        window->UldManager.UpdateDrawNodeList();

        foreach (var mark in marks)
            mark.Free();

        marks.Clear();
    }
}
