// BagCheckmarks
// It only reads game data and draws on top of item icons. It never uses, moves, buys or changes an item.

using System;
using System.Collections.Generic;
using System.Threading;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Command;
using Dalamud.Game.Text.SeStringHandling.Payloads;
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
    private const string CommandHelp = "check [on, off or a color], border [on, off or a color], shops [on or off], market [on or off], status. Colors: golden, green, rainbow.";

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
    private readonly DalamudLinkPayload settingsLink;

    // The links in the reply to a wrong command. The key is what a click runs, for example "border green".
    private readonly Dictionary<string, DalamudLinkPayload> commandLinks = [];
    private readonly BagCounter bagCounter;
    private readonly MissingTooltip missingTooltip;
    private readonly IGameTooltip? gameTooltip;
    private readonly ServerInfoBar serverInfoBar;

    // Stops the download of the list when the plugin is turned off.
    private readonly CancellationTokenSource stopping = new();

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
        IDtrBar dtrBar,
        IFramework framework,
        IGameGui gameGui,
        IGameInventory inventory,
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

        bagCounter = new BagCounter(inventory, clientState, unlocks);
        serverInfoBar = new ServerInfoBar(dtrBar, settings, pluginInterface, OpenSettings, PrintState, bagCounter);
#if GAME_TOOLTIP
        gameTooltip = GameTooltip.TryCreate(pluginInterface, unlocks, settings);
#else
        gameTooltip = null;
#endif
        missingTooltip = new MissingTooltip(gameGui, unlocks, settings, gameTooltip);

        settingsWindow = new SettingsWindow(settings, pluginInterface, serverInfoBar, missingTooltip);
        windowSystem.AddWindow(settingsWindow);
        pluginInterface.UiBuilder.Draw += windowSystem.Draw;
        pluginInterface.UiBuilder.Draw += missingTooltip.Draw;
        pluginInterface.UiBuilder.OpenConfigUi += settingsWindow.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += settingsWindow.Toggle;
        commands.AddHandler(ChatCommands.LongName, new CommandInfo(OnCommand) { HelpMessage = $"Open the settings, or change them here: {CommandHelp}", });
        commands.AddHandler(ChatCommands.Name, new CommandInfo(OnCommand) { HelpMessage = "Short for /bagcheckmarks. The settings window shows even shorter commands when you hover over a setting." });
        settingsLink = chat.AddChatLinkHandler(0, (_, _) => OpenSettings());
        AddCommandLinks("check", ChatCommands.OnOffAndColors);
        AddCommandLinks("border", ChatCommands.OnOffAndColors);
        AddCommandLinks("shops", ChatCommands.OnOff);
        AddCommandLinks("market", ChatCommands.OnOff);

        _ = unlocks.LoadNewerListAsync(framework, log, stopping.Token);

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
        stopping.Cancel();
        addonLifecycle.UnregisterListener(OnDrawBag, OnDrawList, OnClose);
        clientState.Logout -= OnLogout;
        unlockState.Unlock -= OnUnlock;
        commands.RemoveHandler(ChatCommands.LongName);
        commands.RemoveHandler(ChatCommands.Name);
        chat.RemoveChatLinkHandler();
        gameTooltip?.Dispose();
        serverInfoBar.Dispose();
        bagCounter.Dispose();
        pluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        pluginInterface.UiBuilder.Draw -= missingTooltip.Draw;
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

            case ["status" or "st"]:
                PrintStatus();
                return;

            case ["check" or "c", .. var rest] when ChatCommands.Choose(rest, ChatCommands.OnOffAndColors, settings.ShowCheckMark, settings.Color) is { } check:
                (settings.ShowCheckMark, settings.Color) = check;
                PrintState("✓", settings.ShowCheckMark, settings.Color);
                break;

            case ["border" or "b", .. var rest] when ChatCommands.Choose(rest, ChatCommands.OnOffAndColors, settings.ShowGlow, settings.GlowColor) is { } border:
                (settings.ShowGlow, settings.GlowColor) = border;
                PrintState("□", settings.ShowGlow, settings.GlowColor);
                break;

            case ["shops" or "s", .. var rest] when ChatCommands.Choose(rest, ChatCommands.OnOff, settings.ShowInShops) is { } shops:
                settings.ShowInShops = shops.IsOn;
                PrintState(ColoredText.BoxedShop, settings.ShowInShops);
                break;

            case ["market" or "m", .. var rest] when ChatCommands.Choose(rest, ChatCommands.OnOff, settings.ShowOnMarketBoard) is { } market:
                settings.ShowOnMarketBoard = market.IsOn;
                PrintState(ColoredText.BoxedMarketBoard, settings.ShowOnMarketBoard);
                break;

            default:
                PrintHelp(arguments);
                return;
        }

        pluginInterface.SavePluginConfig(settings);
    }

    /// <summary>Shows the new state of a setting in the chat, for example "✓ Golden" or "✓ Off".</summary>
    private void PrintState(string symbols, bool isOn, MarkColor? color = null)
    {
        var state = !isOn ? "Off" : color?.ToString() ?? "On";
        Print(new SeStringBuilder().AppendColored($"{symbols} {state}", isOn && color is { } c ? ColoredText.Get(c) : ColoredText.Get(isOn)));
    }

    /// <summary>Shows all settings in the chat, each in its own line.</summary>
    private void PrintStatus()
        => Print(new SeStringBuilder()
            .Append("Status:").AppendNewLine()
            .AppendStates(settings)
            .Append("Server Info Bar: ")
            .AppendColored(serverInfoBar.IsOn ? "On" : "Off", ColoredText.Get(serverInfoBar.IsOn)));

    /// <summary>Shows every command in its own line. The names of the settings have the colors that are set right now.</summary>
    private void PrintHelp(string arguments)
    {
        var text = new SeStringBuilder().Append($"Invalid Command \"{arguments}\". Try:");
        AppendCommand("check", ColoredText.Get(settings.ShowCheckMark, settings.Color), ChatCommands.OnOffAndColors);
        AppendCommand("border", ColoredText.Get(settings.ShowGlow, settings.GlowColor), ChatCommands.OnOffAndColors);
        AppendCommand("shops", ColoredText.Get(settings.ShowInShops), ChatCommands.OnOff);
        AppendCommand("market", ColoredText.Get(settings.ShowOnMarketBoard), ChatCommands.OnOff);
        text.AppendNewLine().Append($"{ChatCommands.Name} status");
        Print(text);

        // For example: /bagc shops ([on] | [off]). A click on an option runs that command.
        void AppendCommand(string name, TextColor[] colors, CommandOption[] options)
        {
            text.AppendNewLine().Append($"{ChatCommands.Name} ").AppendColored(name, colors);
            for (var i = 0; i < options.Length; i++)
                text.Append(i == 0 ? " (" : " | ").AppendLink(commandLinks[$"{name} {options[i].Name}"], options[i].Name, options[i].TextColors);

            text.Append(")");
        }
    }

    /// <summary>Tells Dalamud what a click on each option of a setting does: the same as typing that command.</summary>
    private void AddCommandLinks(string name, CommandOption[] options)
    {
        foreach (var option in options)
        {
            // Every link needs its own number. 0 is the link that opens the settings.
            var arguments = $"{name} {option.Name}";
            commandLinks.Add(arguments, chat.AddChatLinkHandler((uint)commandLinks.Count + 1, (_, _) => OnCommand(ChatCommands.Name, arguments)));
        }
    }

    /// <summary>Prints a chat message with our name in front. A click on the name opens the settings.</summary>
    private void Print(SeStringBuilder text)
    {
        var message = new SeStringBuilder()
            .AppendLink(settingsLink, ColoredText.BoxedName, ColoredText.Rainbow)
            .Append(" ")
            .Append(text.ToReadOnlySeString());
        chat.Print(message.ToArray());
    }

    private void OpenSettings() => settingsWindow.IsOpen = true;

    private void OnLogout(int type, int code)
    {
        unlocks.ForgetCharacter();
    }

    private void OnUnlock(RowRef thing)
    {
        unlocks.ForgetNotUnlocked();
    }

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
