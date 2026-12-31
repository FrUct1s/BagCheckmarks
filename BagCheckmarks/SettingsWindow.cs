using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;

namespace BagCheckmarks;

/// <summary>The settings window. Opens with /bagcheckmarks or from the plugin installer.</summary>
internal sealed class SettingsWindow : Window
{
    private const string Title = "BagCheckmarks";
    private const string LongestLabel = "Glowing border around items you don't have yet";

    // How long a switch takes to slide to the other side, in seconds.
    private const float SlideTime = 0.12f;

    private readonly Settings settings;
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ServerInfoBar serverInfoBar;
    private readonly MissingTooltip missingTooltip;

    // Where the round part of each switch is: 0 is off, 1 is on, in between it slides.
    private readonly Dictionary<string, float> slides = [];

    private Theme theme = Theme.Get(WindowTheme.Dalamud);
    private int pushedColors;

    // The inner width of a group of settings.
    private float width;

    // The name after ### isn't shown. We draw the title ourselves, in the colors of the theme.
    public SettingsWindow(Settings settings, IDalamudPluginInterface pluginInterface, ServerInfoBar serverInfoBar, MissingTooltip missingTooltip)
        : base("###BagCheckmarksSettings")
    {
        this.settings = settings;
        this.pluginInterface = pluginInterface;
        this.serverInfoBar = serverInfoBar;
        this.missingTooltip = missingTooltip;
        Flags = ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse;
    }

    public override void PreDraw()
    {
        theme = Theme.Get(settings.Theme);
        pushedColors = theme.Push();
    }

    public override void PostDraw() => Theme.Pop(pushedColors);

    public override void Draw()
    {
        width = ImGui.CalcTextSize(LongestLabel).X + (7 * ImGui.GetFontSize());
        DrawTitleBar();

        DrawCard(() =>
        {
            // Everything in a group counts as one item, so the help appears on the switch and on its colors.
            ImGui.BeginGroup();
            if (Switch("Check mark on items you already have", settings.ShowCheckMark, symbol: (draw, position, size) =>
                Theme.CheckMark(draw, position, size, SymbolColors(settings.ShowCheckMark, settings.Color))))
                Change(() => settings.ShowCheckMark = !settings.ShowCheckMark);

            if (settings.ShowCheckMark && ChooseColor("check mark", settings.Color) is { } color)
                Change(() => settings.Color = color);
            ImGui.EndGroup();
            ShowCommandsOnHover("check", "c", ChatCommands.OnOffAndColors);

            ImGui.BeginGroup();
            if (Switch(LongestLabel, settings.ShowGlow, symbol: (draw, position, size) =>
                Theme.Outline(draw, position, position + new Vector2(size), SymbolColors(settings.ShowGlow, settings.GlowColor), size * 0.2f, size * 0.14f)))
                Change(() => settings.ShowGlow = !settings.ShowGlow);

            if (settings.ShowGlow && ChooseColor("glow", settings.GlowColor) is { } glowColor)
                Change(() => settings.GlowColor = glowColor);
            ImGui.EndGroup();
            ShowCommandsOnHover("border", "b", ChatCommands.OnOffAndColors);
        });

        DrawCard(() =>
        {
            ImGui.TextColored(theme.Dim, "Besides your bags, also show them");

            if (Switch("In shops", settings.ShowInShops))
                Change(() => settings.ShowInShops = !settings.ShowInShops);
            ShowCommandsOnHover("shops", "s", ChatCommands.OnOff);

            if (Switch("On the market board", settings.ShowOnMarketBoard, "Border, and check marks where the game has none"))
                Change(() => settings.ShowOnMarketBoard = !settings.ShowOnMarketBoard);
            ShowCommandsOnHover("market", "m", ChatCommands.OnOff);

            if (Switch("Server Info Bar", serverInfoBar.IsOn, "Left click: next color, right click: settings"))
                Change(() => serverInfoBar.IsOn = !serverInfoBar.IsOn);

            if (serverInfoBar.IsOn
                && Switch("Count in the Server Info Bar", settings.ShowCountInServerInfoBar, "Items in your bags that you can still unlock"))
                Change(() => settings.ShowCountInServerInfoBar = !settings.ShowCountInServerInfoBar);
        });

        DrawCard(() =>
        {
            if (Switch("List what's missing", settings.ShowMissingOnHover, "When you hover over coffers, maps, vouchers and so on"))
                Change(() => settings.ShowMissingOnHover = !settings.ShowMissingOnHover);

            // While Dalamud can't do it, a click would change nothing that the player can see.
            if (settings.ShowMissingOnHover
                && Switch("Inside the game's tooltip", missingTooltip.IsInGameTooltip,
                    missingTooltip.CanUseGameTooltip ? "Off: a window next to it, in the colors of the theme" : "Needs a newer version of Dalamud")
                && missingTooltip.CanUseGameTooltip)
                Change(() => missingTooltip.IsInGameTooltip = !missingTooltip.IsInGameTooltip);
        });
    }

    /// <summary>The title and the round theme buttons. The button that closes the window comes from Dalamud.</summary>
    private void DrawTitleBar()
    {
        var draw = ImGui.GetWindowDrawList();
        var style = ImGui.GetStyle();
        var size = ImGui.GetFontSize();
        var window = ImGui.GetWindowPos();
        var windowSize = ImGui.GetWindowSize();
        var cursor = ImGui.GetCursorScreenPos();

        // Usually only the space below the title bar can be drawn on.
        ImGui.PushClipRect(window, window + windowSize, false);

        if (theme.HasEdge)
            Theme.Outline(draw, window, window + windowSize, theme.Accent, style.WindowRounding, MathF.Max(1, 1.5f * ImGuiHelpers.GlobalScale));

        Theme.Text(draw, window + style.FramePadding + new Vector2(style.ItemInnerSpacing.X, 0), Title,
            theme.HasEdge ? theme.Accent : [Vector4.One]);

        // On the right are Dalamud's close button and its menu, both as large as the text.
        var themes = Enum.GetValues<WindowTheme>();
        var step = size + style.ItemInnerSpacing.X;
        var x = window.X + windowSize.X - ((themes.Length + 2) * step);
        foreach (var choice in themes)
        {
            var position = new Vector2(x, window.Y + style.FramePadding.Y);
            x += step;

            ImGui.SetCursorScreenPos(position);
            if (ImGui.InvisibleButton($"theme {choice}", new Vector2(size)))
                Change(() => settings.Theme = choice);

            var hovered = ImGui.IsItemHovered();
            var middle = position + new Vector2(size / 2);
            var radius = new Vector2(size * 0.35f);
            Theme.Fill(draw, middle - radius, middle + radius, Theme.ButtonColors(choice), radius.X);

            if (choice == settings.Theme || hovered)
                draw.AddCircle(middle, size * 0.48f, ImGui.GetColorU32(Vector4.One with { W = choice == settings.Theme ? 1 : 0.5f }), 24, size * 0.09f);

            if (hovered)
                ImGui.SetTooltip($"{choice} theme");
        }

        ImGui.PopClipRect();
        ImGui.SetCursorScreenPos(cursor);
    }

    /// <summary>A group of settings on its own background.</summary>
    private void DrawCard(Action drawContent)
    {
        var draw = ImGui.GetWindowDrawList();
        var padding = new Vector2(ImGui.GetFontSize() * 0.7f, ImGui.GetFontSize() * 0.45f);
        var start = ImGui.GetCursorScreenPos();

        // The background needs the height of the content, so it is drawn later, but on a layer below.
        draw.ChannelsSplit(2);
        draw.ChannelsSetCurrent(1);
        ImGui.SetCursorScreenPos(start + padding);
        ImGui.BeginGroup();
        drawContent();
        ImGui.EndGroup();

        var end = new Vector2(start.X + width + (2 * padding.X), ImGui.GetItemRectMax().Y + padding.Y);
        draw.ChannelsSetCurrent(0);
        draw.AddRectFilled(start, end, ImGui.GetColorU32(theme.Card), ImGui.GetFontSize() * 0.35f);
        draw.ChannelsMerge();

        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(end - start + new Vector2(0, ImGui.GetStyle().ItemSpacing.Y / 2));
    }

    /// <summary>One line with a text on the left and a switch on the right: 1 is on, 0 is off.</summary>
    /// <param name="note">A second, less important line.</param>
    /// <param name="symbol">Draws something in front of the text, at a position and in a size.</param>
    /// <returns>Whether it was clicked, on the switch or on its text.</returns>
    private bool Switch(string label, bool isOn, string? note = null, Action<ImDrawListPtr, Vector2, float>? symbol = null)
    {
        var draw = ImGui.GetWindowDrawList();
        var font = ImGui.GetFontSize();
        var start = ImGui.GetCursorScreenPos();
        var height = font * (note == null ? 1.6f : 2.5f);
        var clicked = ImGui.InvisibleButton(label, new Vector2(width, height));
        var hovered = ImGui.IsItemHovered();

        var text = start + new Vector2(0, (height - (note == null ? font : 2.1f * font)) / 2);
        if (symbol != null)
        {
            symbol(draw, text + new Vector2(font * 0.05f), font * 0.9f);
            text.X += font * 1.5f;
        }

        draw.AddText(text, ImGui.GetColorU32(ImGuiCol.Text), label);
        if (note != null)
            draw.AddText(text + new Vector2(0, font * 1.1f), ImGui.GetColorU32(theme.Dim), note);

        // The round part moves a bit closer to where it belongs each time the window is drawn.
        var goal = isOn ? 1f : 0f;
        var slide = slides.GetValueOrDefault(label, goal);
        slide += Math.Clamp(goal - slide, -ImGui.GetIO().DeltaTime / SlideTime, ImGui.GetIO().DeltaTime / SlideTime);
        slides[label] = slide;

        var size = new Vector2(font * 2.4f, font * 1.2f);
        var min = start + new Vector2(width - size.X, (height - size.Y) / 2);
        var max = min + size;
        if (isOn)
            Theme.Fill(draw, min, max, theme.Accent, size.Y / 2);
        else
            draw.AddRectFilled(min, max, ImGui.GetColorU32(new Vector4(0, 0, 0, 0.35f)), size.Y / 2);

        if (!isOn || hovered)
            Theme.Outline(draw, min, max, [hovered ? Vector4.One with { W = 0.6f } : theme.Line], size.Y / 2, MathF.Max(1, font * 0.07f));

        var color = ImGui.GetColorU32(isOn ? theme.Knob : theme.Dim);
        draw.AddCircleFilled(new Vector2(float.Lerp(min.X + (size.Y / 2), max.X - (size.Y / 2), slide), min.Y + (size.Y / 2)), size.Y * 0.36f, color, 24);

        // The number is on the side where the round part is not.
        var number = isOn ? "1" : "0";
        var numberSize = ImGui.CalcTextSize(number);
        var numberMiddle = isOn ? min.X + (size.X * 0.29f) : max.X - (size.X * 0.29f);
        draw.AddText(new Vector2(numberMiddle - (numberSize.X / 2), min.Y + ((size.Y - numberSize.Y) / 2)), color, number);

        return clicked;
    }

    /// <summary>One line with all colors. The chosen one has a border in its color.</summary>
    /// <returns>The color that was clicked, if any.</returns>
    private MarkColor? ChooseColor(string id, MarkColor current)
    {
        MarkColor? clicked = null;
        var draw = ImGui.GetWindowDrawList();
        var font = ImGui.GetFontSize();

        foreach (var color in Enum.GetValues<MarkColor>())
        {
            if (color != MarkColor.Golden)
                ImGui.SameLine(0, font * 0.4f);

            var name = color.ToString();
            var size = new Vector2(ImGui.CalcTextSize(name).X + (font * 2.2f), font * 1.6f);
            var min = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton($"{name} {id}", size))
                clicked = color;

            var isCurrent = color == current;
            var colors = Theme.Colors(color);
            if (isCurrent || ImGui.IsItemHovered())
                draw.AddRectFilled(min, min + size, ImGui.GetColorU32(Vector4.One with { W = 0.1f }), size.Y / 2);

            Theme.Outline(draw, min, min + size, isCurrent ? colors : [theme.Line], size.Y / 2, MathF.Max(1, font * (isCurrent ? 0.12f : 0.07f)));

            var dot = min + new Vector2(font * 0.55f, (size.Y - (font * 0.7f)) / 2);
            Theme.Fill(draw, dot, dot + new Vector2(font * 0.7f), colors, font * 0.35f);
            draw.AddText(min + new Vector2(font * 1.6f, (size.Y - font) / 2), ImGui.GetColorU32(ImGuiCol.Text), name);
        }

        return clicked;
    }

    /// <summary>The symbol in front of a setting has the chosen color, or is gray while it is off.</summary>
    private static Vector4[] SymbolColors(bool isOn, MarkColor color)
        => ColoredText.Get(isOn, color).Select(c => c.ToVector()).ToArray();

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
