// Written by Claude, Anthropic's AI model. See README.md.

using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;

namespace BagCheckmarks;

/// <summary>The two check marks from the game's own files. The numbers are saved, so don't change them.</summary>
public enum CheckMarkColor
{
    Golden = 0,
    Green = 1,
}

/// <summary>What the player chose. Dalamud saves this as a file.</summary>
[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public CheckMarkColor Color { get; set; } = CheckMarkColor.Golden;

    /// <summary>Whether shop windows get check marks too.</summary>
    public bool ShowInShops { get; set; } = true;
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
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(380, 160) };
    }

    public override void Draw()
    {
        ImGui.Text("Check mark color");

        if (ImGui.RadioButton("Golden, as in item tooltips", settings.Color == CheckMarkColor.Golden))
            Change(() => settings.Color = CheckMarkColor.Golden);

        if (ImGui.RadioButton("Green, as in game lists", settings.Color == CheckMarkColor.Green))
            Change(() => settings.Color = CheckMarkColor.Green);

        ImGui.Separator();

        var showInShops = settings.ShowInShops;
        if (ImGui.Checkbox("Also show check marks in shops", ref showInShops))
            Change(() => settings.ShowInShops = showInShops);

        ImGui.TextDisabled("The market board has the game's own check marks.");
    }

    // Changes apply right away, because the plugin reads the settings whenever a window is drawn.
    private void Change(Action change)
    {
        change();
        pluginInterface.SavePluginConfig(settings);
    }
}
