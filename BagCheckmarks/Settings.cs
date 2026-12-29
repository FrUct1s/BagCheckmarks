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

    /// <summary>Whether items that are already unlocked get a check mark.</summary>
    public bool ShowCheckMark { get; set; } = true;

    public MarkColor Color { get; set; } = MarkColor.Golden;

    /// <summary>Whether items that are not unlocked yet get a glowing border.</summary>
    public bool ShowGlow { get; set; } = true;

    public MarkColor GlowColor { get; set; } = MarkColor.Rainbow;

    /// <summary>Whether shop windows get check marks and borders too.</summary>
    public bool ShowInShops { get; set; } = true;

    /// <summary>Whether the market board gets borders too. The game has its own check marks there.</summary>
    public bool ShowOnMarketBoard { get; set; } = true;

    /// <summary>Whether the server info bar shows a check mark and a border in the chosen colors.</summary>
    public bool ShowInServerInfoBar { get; set; }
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
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 280) };
    }

    public override void Draw()
    {
        // Everything in a group counts as one item, so the help appears on the checkbox and on its colors.
        ImGui.BeginGroup();
        var showCheckMark = settings.ShowCheckMark;
        if (ImGui.Checkbox("Check mark on items you already have", ref showCheckMark))
            Change(() => settings.ShowCheckMark = showCheckMark);

        if (showCheckMark && ChooseColor("check mark", settings.Color) is { } color)
            Change(() => settings.Color = color);
        ImGui.EndGroup();
        ShowCommandsOnHover("check", "c", ChatCommands.OnOffAndColors);

        ImGui.Separator();

        ImGui.BeginGroup();
        var showGlow = settings.ShowGlow;
        if (ImGui.Checkbox("Glowing border around items you don't have yet", ref showGlow))
            Change(() => settings.ShowGlow = showGlow);

        if (showGlow && ChooseColor("glow", settings.GlowColor) is { } glowColor)
            Change(() => settings.GlowColor = glowColor);
        ImGui.EndGroup();
        ShowCommandsOnHover("border", "b", ChatCommands.OnOffAndColors);

        ImGui.Separator();
        ImGui.Text("Besides your bags, also show them");

        var showInShops = settings.ShowInShops;
        if (ImGui.Checkbox("in shops", ref showInShops))
            Change(() => settings.ShowInShops = showInShops);
        ShowCommandsOnHover("shops", "s", ChatCommands.OnOff);

        var showOnMarketBoard = settings.ShowOnMarketBoard;
        if (ImGui.Checkbox("on the market board (border only, the game has its own check marks)", ref showOnMarketBoard))
            Change(() => settings.ShowOnMarketBoard = showOnMarketBoard);
        ShowCommandsOnHover("market", "m", ChatCommands.OnOff);

        ImGui.Separator();

        var showInServerInfoBar = settings.ShowInServerInfoBar;
        if (ImGui.Checkbox("Server Info Bar (left click: next color, right click: settings)", ref showInServerInfoBar))
            Change(() => settings.ShowInServerInfoBar = showInServerInfoBar);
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

    /// <summary>Shows the chat commands of a setting while the mouse is on the item that was drawn last.</summary>
    private static void ShowCommandsOnHover(string name, string shortName, CommandOption[] options)
    {
        if (!ImGui.IsItemHovered())
            return;

        // The second column starts after the longest command, whatever the font size is.
        var column = ImGui.CalcTextSize($"{ChatCommands.Name} {name} rainbow").X + (ImGui.GetFontSize() * 2);

        ImGui.BeginTooltip();
        ImGui.Text("Chat commands");
        ImGui.SameLine(column);
        ImGui.Text("Short");
        ImGui.Separator();

        foreach (var option in options)
        {
            DrawCommand($"{ChatCommands.Name} {name} ", option.Name, option.TextColors);
            ImGui.SameLine(column);
            DrawCommand($"{ChatCommands.Name} {shortName} ", option.ShortName, option.TextColors);
        }

        ImGui.Text($"{ChatCommands.Name} {name}");
        ImGui.SameLine(column);
        ImGui.Text($"{ChatCommands.Name} {shortName}");
        ImGui.SameLine();
        ImGui.Text("(switches on or off)");
        ImGui.EndTooltip();
    }

    /// <summary>One command. The last word has its color, which changes per character for the rainbow.</summary>
    private static void DrawCommand(string start, string word, TextColor[] colors)
    {
        ImGui.Text(start);
        for (var i = 0; i < word.Length; i++)
        {
            ImGui.SameLine(0, 0);
            ImGui.TextColored(colors[i * colors.Length / word.Length].ToVector(), word[i].ToString());
        }
    }

    // Changes apply right away, because the plugin reads the settings whenever a window is drawn.
    private void Change(Action change)
    {
        change();
        pluginInterface.SavePluginConfig(settings);
    }
}
