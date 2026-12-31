using System;
using Dalamud.Game.Tooltip.Classes;
using Dalamud.Game.Tooltip.TooltipArgTypes;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SeStringBuilder = Lumina.Text.SeStringBuilder;

namespace BagCheckmarks;

/// <summary>
/// Adds the list of what is still missing to the game's own item tooltip. Dalamud puts it there and moves it along.
/// Older versions of Dalamud don't have ITooltip, so only use this class through <see cref="TryCreate"/>.
/// </summary>
internal sealed class GameTooltip : IGameTooltip
{
    private readonly ITooltip tooltip;
    private readonly Unlocks unlocks;
    private readonly Settings settings;

    // Public, because Dalamud calls it and passes the tooltip service in.
    public GameTooltip(ITooltip tooltip, Unlocks unlocks, Settings settings)
    {
        this.tooltip = tooltip;
        this.unlocks = unlocks;
        this.settings = settings;
        tooltip.RegisterListener(TooltipType.Item, OnTooltip);
    }

    /// <summary>Null if this version of Dalamud can't add to the game's tooltip yet.</summary>
    public static IGameTooltip? TryCreate(IDalamudPluginInterface pluginInterface, Unlocks unlocks, Settings settings)
        => typeof(IDalamudPluginInterface).Assembly.GetType("Dalamud.Plugin.Services.ITooltip") == null
            ? null
            : pluginInterface.Create<GameTooltip>(unlocks, settings);

    public void Dispose() => tooltip.UnregisterListener(OnTooltip);

    /// <inheritdoc/>
    public bool IsHidden
    {
        get => tooltip.UserHidden;
        set => tooltip.UserHidden = value;
    }

    /// <summary>Runs each time the game is about to fill its tooltip, so not for every frame.</summary>
    private void OnTooltip(TooltipType type, TooltipArgs args)
    {
        if (!settings.ShowMissingOnHover || !settings.ShowMissingInGameTooltip || !unlocks.KnowsNames)
            return;

        if (args is not ItemTooltipArgs { IsItem: true } item)
            return;

        var (names, total) = unlocks.GetMissing(item.ItemBaseId);
        var lines = MissingTooltip.CreateLines(names, total);
        if (lines.Count == 0)
            return;

        // The title has the colors of the theme. The Dalamud theme has none, so there it looks like the rest.
        args.AddText(settings.Theme == WindowTheme.Dalamud
            ? lines[0]
            : new SeStringBuilder().AppendColored(lines[0], ColoredText.Get((MarkColor)settings.Theme)).ToReadOnlySeString());

        for (var i = 1; i < lines.Count; i++)
            args.AddText(lines[i]);
    }
}
