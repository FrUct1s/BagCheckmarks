// AI declaration: Copilot. Claude (Anthropic) writes, FrUct1s plans, reviews and tests. See README.md.

using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;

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

    /// <summary>The color of the check mark on items that are already unlocked.</summary>
    public MarkColor Color { get; set; } = MarkColor.Golden;

    /// <summary>Whether items that are not unlocked yet get a glowing border.</summary>
    public bool ShowGlow { get; set; } = true;

    public MarkColor GlowColor { get; set; } = MarkColor.Rainbow;

    /// <summary>Whether shop windows get check marks and borders too.</summary>
    public bool ShowInShops { get; set; } = true;

    /// <summary>Whether the market board gets borders too. The game has its own check marks there.</summary>
    public bool ShowOnMarketBoard { get; set; } = true;
}

/// <summary>The settings window. Opens with /bagcheckmarks or from the plugin installer.</summary>
internal sealed class SettingsWindow : Window
{
    private readonly Settings settings;
    private readonly IDalamudPluginInterface pluginInterface;

    public SettingsWindow(Settings settings, IDalamudPluginInterface pluginInterface) : base("BagCheckmarks")
    {
        this.settings = settings;
        this.pluginInterface = pluginInterface;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 230) };
    }

    public override void Draw()
    {
        ImGui.Text("Check mark on items you already have");
        if (ChooseColor("check mark", settings.Color) is { } color)
            Change(() => settings.Color = color);

        ImGui.Separator();

        var showGlow = settings.ShowGlow;
        if (ImGui.Checkbox("Glowing border around items you don't have yet", ref showGlow))
            Change(() => settings.ShowGlow = showGlow);

        if (showGlow && ChooseColor("glow", settings.GlowColor) is { } glowColor)
            Change(() => settings.GlowColor = glowColor);

        ImGui.Separator();
        ImGui.Text("Besides your bags, also show them");

        var showInShops = settings.ShowInShops;
        if (ImGui.Checkbox("in shops", ref showInShops))
            Change(() => settings.ShowInShops = showInShops);

        var showOnMarketBoard = settings.ShowOnMarketBoard;
        if (ImGui.Checkbox("on the market board (border only, the game has its own check marks)", ref showOnMarketBoard))
            Change(() => settings.ShowOnMarketBoard = showOnMarketBoard);
    }

    /// <summary>One line with all colors.</summary>
    /// <returns>The color that was clicked, if any.</returns>
    private static MarkColor? ChooseColor(string id, MarkColor current)
    {
        MarkColor? clicked = null;

        foreach (var color in Enum.GetValues<MarkColor>())
        {
            if (color != MarkColor.Golden)
                ImGui.SameLine();

            // The part after ## isn't shown. It tells the two lines apart.
            if (ImGui.RadioButton($"{color}##{id}", color == current))
                clicked = color;
        }

        return clicked;
    }

    // Changes apply right away, because the plugin reads the settings whenever a window is drawn.
    private void Change(Action change)
    {
        change();
        pluginInterface.SavePluginConfig(settings);
    }
}
