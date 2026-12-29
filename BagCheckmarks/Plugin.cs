// BagCheckmarks
// It only reads game data and draws on top of item icons. It never uses, moves, buys or changes an item.

using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel;

namespace BagCheckmarks;

/// <summary>
/// Entry point. Whenever the game is about to draw a bag, a shop or the market board, this updates
/// the check marks and borders in it. While no such window is open, nothing here runs.
/// </summary>
public sealed unsafe class Plugin : IDalamudPlugin
{
    private const string Command = "/bagcheckmarks";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IAddonLifecycle addonLifecycle;
    private readonly IClientState clientState;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly IDataManager dataManager;
    private readonly ITextureProvider textures;
    private readonly IUnlockState unlockState;

    private readonly Settings settings;
    private readonly Unlocks unlocks;
    private readonly WindowSystem windowSystem = new("BagCheckmarks");
    private readonly SettingsWindow settingsWindow;

    // The game windows that have our marks. The key is the window's address in memory.
    private readonly Dictionary<nint, MarkedWindow> windows = [];

    // The images, shared by all windows. Loaded when the first window is drawn.
    private MarkImages? images;

    // Dalamud passes these services in.
    public Plugin(
        IDalamudPluginInterface pluginInterface,
        IAddonLifecycle addonLifecycle,
        IClientState clientState,
        ICommandManager commands,
        IDataManager dataManager,
        IFramework framework,
        IPluginLog log,
        ITextureProvider textures,
        IUnlockState unlockState)
    {
        this.pluginInterface = pluginInterface;
        this.addonLifecycle = addonLifecycle;
        this.clientState = clientState;
        this.commands = commands;
        this.framework = framework;
        this.log = log;
        this.dataManager = dataManager;
        this.textures = textures;
        this.unlockState = unlockState;

        settings = pluginInterface.GetPluginConfig() as Settings ?? new Settings();
        unlocks = new Unlocks(dataManager, unlockState);

        settingsWindow = new SettingsWindow(settings, pluginInterface);
        windowSystem.AddWindow(settingsWindow);
        pluginInterface.UiBuilder.Draw += windowSystem.Draw;
        pluginInterface.UiBuilder.OpenConfigUi += settingsWindow.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += settingsWindow.Toggle;
        commands.AddHandler(Command, new CommandInfo(OnCommand) { HelpMessage = "Open the BagCheckmarks settings." });

        clientState.Logout += OnLogout;
        unlockState.Unlock += OnUnlock;
        addonLifecycle.RegisterListener(AddonEvent.PreDraw, BagLayouts.Names, OnDrawBag);
        addonLifecycle.RegisterListener(AddonEvent.PreFinalize, BagLayouts.Names, OnClose);
        addonLifecycle.RegisterListener(AddonEvent.PreDraw, ListWindow.ShopNames, OnDrawList);
        addonLifecycle.RegisterListener(AddonEvent.PreFinalize, ListWindow.ShopNames, OnClose);
        addonLifecycle.RegisterListener(AddonEvent.PreDraw, ListWindow.MarketBoardName, OnDrawList);
        addonLifecycle.RegisterListener(AddonEvent.PreFinalize, ListWindow.MarketBoardName, OnClose);
    }

    public void Dispose()
    {
        addonLifecycle.UnregisterListener(OnDrawBag, OnDrawList, OnClose);
        clientState.Logout -= OnLogout;
        unlockState.Unlock -= OnUnlock;
        commands.RemoveHandler(Command);
        pluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        pluginInterface.UiBuilder.OpenConfigUi -= settingsWindow.Toggle;
        pluginInterface.UiBuilder.OpenMainUi -= settingsWindow.Toggle;

        // The game's windows may only be changed on its main thread.
        framework.RunOnFrameworkThread(RemoveEverything).Wait();
    }

    private void OnCommand(string command, string arguments) => settingsWindow.Toggle();

    private void OnLogout(int type, int code) => unlocks.ForgetCharacter();

    private void OnUnlock(RowRef thing) => unlocks.ForgetNotUnlocked();

    private void OnDrawBag(AddonEvent type, AddonArgs args)
        => Update(args, isBag: true);

    private void OnDrawList(AddonEvent type, AddonArgs args)
        => Update(args, isBag: false);

    /// <summary>Runs just before the game destroys a window. Our marks have to be gone by then.</summary>
    private void OnClose(AddonEvent type, AddonArgs args)
    {
        if (windows.Remove(args.Addon.Address, out var window))
            window.Remove();
    }

    /// <summary>Updates the marks in a window, and adds them first if the window is new.</summary>
    private void Update(AddonArgs args, bool isBag)
    {
        try
        {
            // The game keeps some windows, such as the inventory, while they are closed.
            var address = args.Addon.Address;
            var gameWindow = (AtkUnitBase*)address;
            if (!gameWindow->IsVisible)
                return;

            if (!windows.TryGetValue(address, out var window))
            {
                images ??= new MarkImages(dataManager, textures);
                window = isBag
                    ? new BagWindow(gameWindow, args.AddonName, images, unlocks, settings)
                    : new ListWindow(gameWindow, args.AddonName, images, unlocks, settings);
                windows.Add(address, window);
            }

            window.Update();
        }
        catch (Exception ex)
        {
            // Most likely a game patch changed something. Stop instead of failing on every frame.
            // Bags and lists are separate, so the other one keeps working.
            log.Error(ex, "Could not update {Window}. The marks there stop until the plugin is reloaded.", args.AddonName);
            addonLifecycle.UnregisterListener(isBag ? OnDrawBag : OnDrawList);
        }
    }

    private void RemoveEverything()
    {
        foreach (var window in windows.Values)
            window.Remove();

        windows.Clear();
        images?.Free();
        images = null;
    }
}
