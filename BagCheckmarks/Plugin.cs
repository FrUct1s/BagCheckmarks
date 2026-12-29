// BagCheckmarks
// It only reads game data and draws on top of item icons. It never uses, moves, buys or changes an item.

using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Command;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel;
using Lumina.Text;

namespace BagCheckmarks;

/// <summary>
/// Entry point. Whenever the game is about to draw a bag, a shop or the market board, this updates
/// the check marks and borders in it. While no such window is open, nothing here runs.
/// </summary>
public sealed unsafe class Plugin : IDalamudPlugin
{
    private const string Command = "/bagcheckmarks";
    private const string ShortCommand = "/bagc";
    private const string CommandHelp = "border [on, off or a color], check [a color], shops [on or off], market [on or off]. Colors: golden, green, rainbow.";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IAddonLifecycle addonLifecycle;
    private readonly IClientState clientState;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly IDataManager dataManager;
    private readonly ITextureProvider textures;
    private readonly IChatGui chat;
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
        INotificationManager notifications,
        IPluginLog log,
        ITextureProvider textures,
        IChatGui chat,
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
        this.chat = chat;
        this.unlockState = unlockState;

        settings = pluginInterface.GetPluginConfig() as Settings ?? new Settings();
        unlocks = new Unlocks(dataManager, unlockState);

        settingsWindow = new SettingsWindow(settings, pluginInterface);
        windowSystem.AddWindow(settingsWindow);
        pluginInterface.UiBuilder.Draw += windowSystem.Draw;
        pluginInterface.UiBuilder.OpenConfigUi += settingsWindow.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += settingsWindow.Toggle;
        commands.AddHandler(Command, new CommandInfo(OnCommand) { HelpMessage = $"Open the settings, or change them here: {CommandHelp}", });
        commands.AddHandler(ShortCommand, new CommandInfo(OnCommand) { HelpMessage = "Short for /bagcheckmarks." });

        clientState.Logout += OnLogout;
        unlockState.Unlock += OnUnlock;
        addonLifecycle.RegisterListener(AddonEvent.PreDraw, BagLayouts.Names, OnDrawBag);
        addonLifecycle.RegisterListener(AddonEvent.PreFinalize, BagLayouts.Names, OnClose);
        addonLifecycle.RegisterListener(AddonEvent.PreDraw, ListWindow.ShopNames, OnDrawList);
        addonLifecycle.RegisterListener(AddonEvent.PreFinalize, ListWindow.ShopNames, OnClose);
        addonLifecycle.RegisterListener(AddonEvent.PreDraw, ListWindow.MarketBoardName, OnDrawList);
        addonLifecycle.RegisterListener(AddonEvent.PreFinalize, ListWindow.MarketBoardName, OnClose);
        if (pluginInterface.Reason == PluginLoadReason.Update) ShowChangelog(notifications); // Only true once: right after Dalamud installed a new version.
    }

    public void Dispose()
    {
        addonLifecycle.UnregisterListener(OnDrawBag, OnDrawList, OnClose);
        clientState.Logout -= OnLogout;
        unlockState.Unlock -= OnUnlock;
        commands.RemoveHandler(Command);
        commands.RemoveHandler(ShortCommand);
        pluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        pluginInterface.UiBuilder.OpenConfigUi -= settingsWindow.Toggle;
        pluginInterface.UiBuilder.OpenMainUi -= settingsWindow.Toggle;

        // The game's windows may only be changed on its main thread.
        framework.RunOnFrameworkThread(RemoveEverything).Wait();
    }

    /// <summary>Opens the settings, or changes one of them, for example with "border green".</summary>
    private void OnCommand(string command, string arguments)
    {
        var words = arguments.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);

        switch (words)
        {
            case []:
                settingsWindow.Toggle();
                return;

            case ["check", var name] when ToColor(name) is { } color:
                settings.Color = color;
                break;

            // Choosing a color for the border also turns it on.
            case ["border", var name] when ToColor(name) is { } color:
                settings.GlowColor = color;
                settings.ShowGlow = true;
                break;

            case ["border", .. var rest] when ToOnOff(rest, settings.ShowGlow) is { } on:
                settings.ShowGlow = on;
                break;

            case ["shops", .. var rest] when ToOnOff(rest, settings.ShowInShops) is { } on:
                settings.ShowInShops = on;
                break;

            case ["market", .. var rest] when ToOnOff(rest, settings.ShowOnMarketBoard) is { } on:
                settings.ShowOnMarketBoard = on;
                break;

            default:
                chat.Print($"I don't know \"{arguments}\". You can use: {CommandHelp}", "BagCheckmarks");
                return;
        }

        pluginInterface.SavePluginConfig(settings);

        var shops = settings.ShowInShops ? "on" : "off";
        var market = settings.ShowOnMarketBoard ? "on" : "off";
        var message = new SeStringBuilder();
        message.Append("Check mark: ");
        AppendName(message, settings.Color);
        message.Append(", border: ");
        if (settings.ShowGlow)
            AppendName(message, settings.GlowColor);
        else
            message.Append("off");
        message.Append($", shops: {shops}, market board: {market}");
        chat.Print(message.ToArray(), "BagCheckmarks");
    }
    /// <summary>Adds the name of a color to a chat message, written in that color.</summary>
    private static void AppendName(SeStringBuilder message, MarkColor color)
    {
        // Alpha, red, green, blue. The rainbow has one color for each of its seven letters.
        uint[] colors = color switch
        {
            MarkColor.Golden => [0xFFFFC240],
            MarkColor.Green => [0xFF66F259],
            _ => [0xFFFF6B6B, 0xFFFFA94D, 0xFFFFE066, 0xFF69DB7C, 0xFF4DD0E1, 0xFF74A9FF, 0xFFD08CFF],
        };

        var name = color.ToString();
        for (var i = 0; i < name.Length; i++)
            message.PushColorBgra(colors[i % colors.Length]).Append(name.Substring(i, 1)).PopColor();
    }

    /// <summary>The color with this name, or null if there is none.</summary>
    private static MarkColor? ToColor(string name)
        => Enum.TryParse<MarkColor>(name, ignoreCase: true, out var color) && Enum.IsDefined(color) ? color : null;

    /// <summary>What "on" or "off" means. Without a word, the opposite of now. Null for anything else.</summary>
    private static bool? ToOnOff(string[] words, bool now) => words switch
    {
        [] => !now,
        ["on"] => true,
        ["off"] => false,
        _ => null,
    };

    private void OnLogout(int type, int code) => unlocks.ForgetCharacter();

    private void OnUnlock(RowRef thing) => unlocks.ForgetNotUnlocked();
    /// <summary>Tells the player what is new. Dalamud decides where on the screen it appears.</summary>
    private void ShowChangelog(INotificationManager notifications)
    {
        var manifest = pluginInterface.Manifest;
        if (string.IsNullOrWhiteSpace(manifest.Changelog))
            return;

        notifications.AddNotification(new Notification
        {
            Title = $"BagCheckmarks {manifest.AssemblyVersion}",
            Content = manifest.Changelog,
            Type = NotificationType.Info,
            Minimized = false,
            InitialDuration = TimeSpan.FromSeconds(20),
        });
    }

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
