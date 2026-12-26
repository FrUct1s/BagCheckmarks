// BagCheckmarks
// This plugin was written by Claude, Anthropic's AI model, at the request of FrUct1s.
// It only reads game data and draws on top of item icons. It never uses, moves or changes an item.

using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;

namespace BagCheckmarks;

/// <summary>
/// Entry point. Whenever the game is about to draw a bag window, this shows or hides
/// one check mark per slot. While no bag is open, nothing here runs.
/// </summary>
public sealed unsafe class Plugin : IDalamudPlugin
{
    // Dalamud fills these in before the constructor runs.
    [PluginService] private static IAddonLifecycle AddonLifecycle { get; set; } = null!;
    [PluginService] private static IDataManager DataManager { get; set; } = null!;
    [PluginService] private static IFramework Framework { get; set; } = null!;
    [PluginService] private static IPluginLog Log { get; set; } = null!;
    [PluginService] private static IUnlockState UnlockState { get; set; } = null!;

    // The check marks we added, per open window. The key is the window's address in memory.
    private readonly Dictionary<nint, CheckMark?[]> windows = [];

    // The check mark image, shared by all slots. Loaded when the first bag is drawn.
    private CheckMarkImage? image;

    public Plugin()
    {
        AddonLifecycle.RegisterListener(AddonEvent.PreDraw, BagWindows.Names, OnDraw);
        AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, BagWindows.Names, OnClose);
    }

    public void Dispose()
    {
        AddonLifecycle.UnregisterListener(OnDraw, OnClose);

        // The game's windows may only be changed on its main thread.
        Framework.RunOnFrameworkThread(RemoveEverything).Wait();
    }

    /// <summary>Runs just before the game draws one of the bag windows.</summary>
    private void OnDraw(AddonEvent type, AddonArgs args)
    {
        try
        {
            UpdateWindow((AtkUnitBase*)args.Addon.Address, args.AddonName);
        }
        catch (Exception ex)
        {
            // Most likely a game patch changed something. Stop instead of failing on every frame.
            Log.Error(ex, "Could not update {Window}. Check marks are off until the plugin is reloaded.", args.AddonName);
            AddonLifecycle.UnregisterListener(AddonEvent.PreDraw, BagWindows.Names, OnDraw);
        }
    }

    /// <summary>Runs just before the game destroys a window. Our check marks have to be gone by then.</summary>
    private void OnClose(AddonEvent type, AddonArgs args)
    {
        if (windows.Remove(args.Addon.Address, out var marks))
            RemoveMarks((AtkUnitBase*)args.Addon.Address, marks);
    }

    private void UpdateWindow(AtkUnitBase* window, string name)
    {
        if (!windows.TryGetValue((nint)window, out var marks))
        {
            marks = AddMarks(window, name);
            windows.Add((nint)window, marks);
        }

        // Which part of which bag this window shows right now. Null if it can't be determined.
        var page = BagWindows.GetVisiblePage(window, name);

        for (var slot = 0; slot < marks.Length; slot++)
        {
            if (marks[slot] is { } mark)
                mark.SetVisible(page is { } p && IsAlreadyUnlocked(p.GetItemId(slot), mark.ShownIconId));
        }
    }

    /// <summary>Whether this item unlocks something that the current character already has.</summary>
    /// <param name="itemId">The item in the slot, or 0 for an empty slot.</param>
    /// <param name="shownIconId">The icon the slot shows on screen, or 0 for none.</param>
    private static bool IsAlreadyUnlocked(uint itemId, uint shownIconId)
    {
        if (itemId == 0 || shownIconId == 0 || !DataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var item))
            return false;

        // Safety net: if the slot shows another icon than the item we looked up, we have the
        // wrong item (for example while a bag is being sorted). No check mark beats a wrong one.
        if (item.Icon != shownIconId)
            return false;

        // Dalamud answers this from the game's own unlock data. It returns false for items
        // that can't be unlocked at all, such as potions or gear.
        return UnlockState.IsItemUnlocked(item);
    }

    /// <summary>Adds one hidden check mark to every slot of a window.</summary>
    private CheckMark?[] AddMarks(AtkUnitBase* window, string name)
    {
        image ??= new CheckMarkImage();

        var slotNodeIds = BagWindows.GetSlotNodeIds(name);
        var marks = new CheckMark?[slotNodeIds.Length];

        for (var slot = 0; slot < marks.Length; slot++)
        {
            var node = window->GetNodeById(slotNodeIds[slot]);
            var slotComponent = node == null ? null : node->GetAsAtkComponentDragDrop();

            if (slotComponent != null && slotComponent->AtkComponentIcon != null)
                marks[slot] = new CheckMark(node, slotComponent, image, (uint)slot);
        }

        // Tell the window that it has new parts to draw.
        window->UldManager.UpdateDrawNodeList();
        return marks;
    }

    private static void RemoveMarks(AtkUnitBase* window, CheckMark?[] marks)
    {
        // Take the check marks out of the window first, and free them only once it no longer lists them.
        foreach (var mark in marks)
            mark?.Unlink();

        window->UldManager.UpdateDrawNodeList();

        foreach (var mark in marks)
            mark?.Free();
    }

    private void RemoveEverything()
    {
        foreach (var (window, marks) in windows)
            RemoveMarks((AtkUnitBase*)window, marks);

        windows.Clear();
        image?.Free();
        image = null;
    }
}
