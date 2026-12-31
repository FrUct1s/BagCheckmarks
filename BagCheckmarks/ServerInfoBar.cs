using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.Dtr;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using SeStringBuilder = Lumina.Text.SeStringBuilder;

namespace BagCheckmarks;

/// <summary>
/// The optional entry in the server info bar, next to the clock: a check mark and a border in their colors.
/// If wanted, also how many items in the bags can still be unlocked. Left click goes to the next color, right click opens the settings.
/// </summary>
internal sealed unsafe class ServerInfoBar : IDisposable
{
    // A rainbow starts to move after this time with the mouse on it, and then changes this often. In milliseconds.
    private const long MoveAfter = 5000;
    private const long MoveEvery = 200;

    // How far the border is ahead of the check mark in the rainbow, so that they differ: red and blue.
    private const int BorderAhead = 5;

    private readonly Settings settings;
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly Action openSettings;
    private readonly Action<string, bool, MarkColor?> printState;
    private readonly BagCounter counter;
    private readonly IDtrBarEntry entry;

    // When the mouse came onto the entry. Null while it is somewhere else.
    private long? hoveredSince;

    // What the entry shows right now, to change the text only when something is different.
    private (bool, MarkColor, bool, MarkColor, bool, bool, int, int)? shown;

    public ServerInfoBar(IDtrBar bar, Settings settings, IDalamudPluginInterface pluginInterface, Action openSettings,
        Action<string, bool, MarkColor?> printState, BagCounter counter)
    {
        this.settings = settings;
        this.pluginInterface = pluginInterface;
        this.openSettings = openSettings;
        this.printState = printState;
        this.counter = counter;

        entry = bar.Get("BagCheckmarks");
        entry.Shown = false;
        entry.OnClick = OnClick;
        pluginInterface.UiBuilder.Draw += Update;
    }

    /// <summary>
    /// Whether the entry is switched on. Dalamud's own settings have a switch for it too, so both have to be on.
    /// </summary>
    public bool IsOn
    {
        get => settings.ShowInServerInfoBar && !entry.UserHidden;
        set
        {
            settings.ShowInServerInfoBar = value;
            if (value)
                entry.UserHidden = false;
        }
    }

    public void Dispose()
    {
        pluginInterface.UiBuilder.Draw -= Update;
        entry.Remove();
    }

    private void Update()
    {
        entry.Shown = settings.ShowInServerInfoBar;
        if (!IsOn)
            return;

        var step = GetStep();
        var count = settings.ShowCountInServerInfoBar ? counter.Count : 0;
        var now = (settings.ShowCheckMark, settings.Color, settings.ShowGlow, settings.GlowColor,
            settings.ShowInShops, settings.ShowOnMarketBoard, step, count);
        if (now == shown)
            return;

        shown = now;
        entry.Text = GetText(step, count);
        entry.Tooltip = GetTooltip(count);
    }

    /// <summary>How far the rainbow has moved. It stays at 0 until the mouse was on the entry for a while.</summary>
    private int GetStep()
    {
        var hasRainbow = (settings.ShowCheckMark && settings.Color == MarkColor.Rainbow)
            || (settings.ShowGlow && settings.GlowColor == MarkColor.Rainbow);

        if (!hasRainbow || !IsHovered())
        {
            hoveredSince = null;
            return 0;
        }

        hoveredSince ??= Environment.TickCount64;
        return GetStep(Environment.TickCount64 - hoveredSince.Value);
    }

    private static int GetStep(long hovered)
        => hovered < MoveAfter ? 0 : (int)(((hovered - MoveAfter) / MoveEvery) + 1) % ColoredText.Rainbow.Length;

    private bool IsHovered()
    {
        var (min, max) = entry.ScreenBounds;
        var mouse = ImGui.GetMousePos() - ImGui.GetMainViewport().Pos;
        return mouse.X >= min.X && mouse.X < max.X && mouse.Y >= min.Y && mouse.Y < max.Y;
    }

    private SeString GetText(int step, int count)
    {
        var text = new SeStringBuilder();

        // The bar's own golden outline would tint the colors.
        text.PushEdgeColorBgra(0xFF000000);
        text.AppendColored("✓", Move(ColoredText.Get(settings.ShowCheckMark, settings.Color), step));
        text.Append(" ");
        text.AppendColored(count > 0 ? $"□ {count}" : "□", Move(ColoredText.Get(settings.ShowGlow, settings.GlowColor), step + BorderAhead));
        text.PopEdgeColor();
        return SeString.Parse(text.ToArray());
    }

    /// <summary>The one color a symbol has after so many steps.</summary>
    private static TextColor[] Move(TextColor[] colors, int step) => [colors[step % colors.Length]];

    private SeString GetTooltip(int count)
    {
        var text = new SeStringBuilder().AppendStates(settings);
        if (count > 0)
            text.Append($"In your bags, still to unlock: {count}").AppendNewLine();

        return SeString.Parse(text.Append("Left click: next color, right click: settings").ToArray());
    }

    private void OnClick(DtrInteractionEvent click)
    {
        if (click.ClickType == MouseClickType.Right)
        {
            openSettings();
            return;
        }

        var before = GetStates();
        SetNextColor(settings);
        pluginInterface.SavePluginConfig(settings);
        PrintChange(before);
        Update();

        // Dalamud only sets the tooltip when the mouse comes onto the entry, so replace the open one.
        if (click.AtkEventSource is { } source)
            AtkStage.Instance()->TooltipManager.ShowTooltip(
                ((AtkUnitBase*)source.AddonPointer)->Id, (AtkResNode*)source.NodeTargetPointer, entry.Tooltip!.Encode());
    }

    /// <summary>The color of the check mark and of the border. Null means off.</summary>
    private (MarkColor? CheckMark, MarkColor? Border) GetStates()
        => (settings.ShowCheckMark ? settings.Color : null, settings.ShowGlow ? settings.GlowColor : null);

    /// <summary>Shows in the chat what a click changed. Both always get the same color, so one line is enough.</summary>
    private void PrintChange((MarkColor? CheckMark, MarkColor? Border) before)
    {
        var now = GetStates();
        var symbols = (now.CheckMark != before.CheckMark, now.Border != before.Border) switch
        {
            (true, true) => "✓ □",
            (true, false) => "✓",
            _ => "□",
        };
        printState(symbols, now.Border != null, now.Border);
    }

    /// <summary>Off, golden, green, rainbow and off again, for both. Starts with off if the two are different.</summary>
    private static void SetNextColor(Settings settings)
    {
        MarkColor? next = (settings.ShowCheckMark, settings.ShowGlow) switch
        {
            (false, false) => MarkColor.Golden,
            (true, true) when settings.Color == settings.GlowColor && settings.Color < MarkColor.Rainbow => settings.Color + 1,
            _ => null,
        };

        settings.ShowCheckMark = settings.ShowGlow = next != null;
        if (next is { } color)
            settings.Color = settings.GlowColor = color;
    }
}
