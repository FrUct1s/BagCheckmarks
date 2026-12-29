// BagCheckmarks
// It only reads game data and draws on top of item icons. It never uses, moves, buys or changes an item.

using System;
using System.Collections.Generic;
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
using Lumina.Text.ReadOnly;

namespace BagCheckmarks;

/// <summary>
/// Entry point. Whenever the game is about to draw a bag, a shop or the market board, this updates
/// the check marks and borders in it. While no such window is open, nothing here runs.
/// </summary>
public sealed unsafe class Plugin : IDalamudPlugin
{
    private const string Command = "/bagcheckmarks";
    private const string ShortCommand = "/bagc";
    private const string CommandHelp = "border [on, off or a color], check [on, off or a color], shops [on or off], market [on or off]. Colors: golden, green, rainbow.";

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
    private readonly ServerInfoBar serverInfoBar;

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
        settingsLink = chat.AddChatLinkHandler(0, (_, _) => OpenSettings());
        serverInfoBar = new ServerInfoBar(dtrBar, settings, pluginInterface, OpenSettings, PrintState);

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
        chat.RemoveChatLinkHandler();
        serverInfoBar.Dispose();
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

            // Choosing a color also turns the check mark or the border on.
            case ["check", var name] when ToColor(name) is { } color:
                settings.Color = color;
                settings.ShowCheckMark = true;
                break;

            case ["check", .. var rest] when ToOnOff(rest, settings.ShowCheckMark) is { } on:
                settings.ShowCheckMark = on;
                break;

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
                PrintHelp(arguments);
                return;
        }

        pluginInterface.SavePluginConfig(settings);

        // Every command changes one setting, so only that one is shown.
        switch (words[0])
        {
            case "check": PrintState("✓", settings.ShowCheckMark, settings.Color); break;
            case "border": PrintState("□", settings.ShowGlow, settings.GlowColor); break;
            case "shops": PrintState(ColoredText.BoxedShop, settings.ShowInShops); break;
            case "market": PrintState(ColoredText.BoxedMarketBoard, settings.ShowOnMarketBoard); break;
        }
    }

    /// <summary>Shows the new state of a setting in the chat, for example "✓ Golden" or "✓ Off".</summary>
    private void PrintState(string symbols, bool isOn, MarkColor? color = null)
    {
        var state = !isOn ? "Off" : color?.ToString() ?? "On";
        Print(new SeStringBuilder().AppendColored($"{symbols} {state}", isOn && color is { } c ? ColoredText.Get(c) : ColoredText.Get(isOn)));
    }

    /// <summary>Shows every command in its own line. The symbols in front have the colors that are set right now.</summary>
    private void PrintHelp(string arguments)
    {
        var text = new SeStringBuilder().Append($"Invalid Command \"{arguments}\". Try:");
        AppendCommand("✓", ColoredText.Get(settings.ShowCheckMark, settings.Color), "check", withColors: true);
        AppendCommand("□", ColoredText.Get(settings.ShowGlow, settings.GlowColor), "border", withColors: true);
        AppendCommand(ColoredText.BoxedShop, ColoredText.Get(settings.ShowInShops), "shops", withColors: false);
        AppendCommand(ColoredText.BoxedMarketBoard, ColoredText.Get(settings.ShowOnMarketBoard), "market", withColors: false);
        Print(text);

        void AppendCommand(string symbol, TextColor[] colors, string name, bool withColors)
            => text.AppendNewLine().AppendColored(symbol, colors).Append($": {ShortCommand} {name} ").AppendOptions(withColors);
    }

    /// <summary>Prints a chat message with our name in front. A click on it opens the settings.</summary>
    private void Print(SeStringBuilder text)
    {
        var message = new SeStringBuilder();
        message.Append((ReadOnlySeStringSpan)settingsLink.Encode()); // the link starts here
        message.Append("[").AppendColored(ColoredText.BoxedName, ColoredText.Rainbow).Append("] ");
        message.Append(text.ToReadOnlySeString());
        message.Append((ReadOnlySeStringSpan)RawPayload.LinkTerminator.Encode()); // and ends here
        chat.Print(message.ToArray());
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

    private void OpenSettings() => settingsWindow.IsOpen = true;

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
