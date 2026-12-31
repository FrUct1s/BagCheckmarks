using System;
using Dalamud.Configuration;

namespace BagCheckmarks;

/// <summary>The colors for check marks and borders. The numbers are saved, so don't change them.</summary>
public enum MarkColor
{
    Golden = 0,
    Green = 1,
    Rainbow = 2,
}

/// <summary>What the player chose. Dalamud saves this as a file.</summary>
[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>Whether items that are already unlocked get a check mark.</summary>
    public bool ShowCheckMark { get; set; } = true;

    public MarkColor Color { get; set; } = MarkColor.Golden;

    /// <summary>Whether items that are not unlocked yet get a glowing border.</summary>
    public bool ShowGlow { get; set; } = true;

    public MarkColor GlowColor { get; set; } = MarkColor.Rainbow;

    /// <summary>Whether shop windows get check marks and borders too.</summary>
    public bool ShowInShops { get; set; } = true;

    /// <summary>Whether the market board gets marks too. The game has its own check marks for most items there.</summary>
    public bool ShowOnMarketBoard { get; set; } = true;

    /// <summary>Whether the server info bar shows a check mark and a border in the chosen colors.</summary>
    public bool ShowInServerInfoBar { get; set; }

    /// <summary>Whether that entry also counts the items in the bags that could still be unlocked.</summary>
    public bool ShowCountInServerInfoBar { get; set; } = true;

    /// <summary>Whether hovering over a coffer, treasure map, faded roll or exchange item shows what is still missing.</summary>
    public bool ShowMissingOnHover { get; set; } = true;

    /// <summary>
    /// Whether that list is part of the game's own tooltip. Otherwise, and as long as Dalamud can't do that,
    /// it is a window next to the tooltip, in the colors of the theme.
    /// </summary>
    public bool ShowMissingInGameTooltip { get; set; } = true;

    /// <summary>How the settings window looks.</summary>
    public WindowTheme Theme { get; set; } = WindowTheme.Dalamud;
}
