using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Services;

namespace BagCheckmarks;

/// <summary>
/// What <see cref="MissingTooltip"/> and the settings need from GameTooltip, which isn't there in every build.
/// </summary>
internal interface IGameTooltip : IDisposable
{
    /// <summary>Whether the player switched our part of the tooltip off in Dalamud's own settings.</summary>
    bool IsHidden { get; set; }
}

/// <summary>
/// Shows next to the game's own tooltip what a coffer, treasure map or faded roll can give, but isn't unlocked yet.
/// Only used if the list isn't part of the game's tooltip, see GameTooltip.
/// </summary>
internal sealed class MissingTooltip(IGameGui gameGui, Unlocks unlocks, Settings settings, IGameTooltip? gameTooltip)
{
    // The game's internal name of its item tooltip.
    private const string GameTooltip = "ItemDetail";

    // A longer list would not fit on the screen.
    private const int MaxLines = 15;

    // What was found for the last item, so that it isn't looked up again for every frame.
    private uint itemId;
    private int changes = -1;
    private List<string> lines = [];

    /// <summary>Whether this version of Dalamud can add to the game's tooltip.</summary>
    public bool CanUseGameTooltip => gameTooltip != null;

    /// <summary>Whether the list is part of the game's tooltip instead of a window next to it.</summary>
    public bool IsInGameTooltip
    {
        get => settings.ShowMissingInGameTooltip && gameTooltip is { IsHidden: false };
        set
        {
            settings.ShowMissingInGameTooltip = value;
            if (value && gameTooltip != null)
                gameTooltip.IsHidden = false;
        }
    }

    public void Draw()
    {
        // 0 while the mouse isn't on an item. High quality items have higher numbers, but coffers never are.
        if (!settings.ShowMissingOnHover || IsInGameTooltip || gameGui.HoveredItem is 0 or > 500_000 || !unlocks.KnowsNames)
            return;

        var hovered = (uint)gameGui.HoveredItem;
        if (hovered != itemId || changes != unlocks.Changes)
        {
            itemId = hovered;
            changes = unlocks.Changes;
            var (names, total) = unlocks.GetMissing(hovered);
            lines = CreateLines(names, total);
        }

        if (lines.Count == 0)
            return;

        var tooltip = gameGui.GetAddonByName(GameTooltip);
        if (tooltip.IsVisible)
            DrawLines(lines, Theme.Get(settings.Theme), ImGuiHelpers.MainViewport.Pos + tooltip.Position, tooltip.ScaledSize);
    }

    /// <summary>The first line is the title. No lines if nothing is missing.</summary>
    internal static List<string> CreateLines(List<string> names, int total)
    {
        if (names.Count == 0)
            return [];

        // "and 1 more" would need as much space as the name itself.
        var shown = names.Count <= MaxLines + 1 ? names.Count : MaxLines;
        List<string> result = [$"Still missing: {names.Count} of {total}", .. names[..shown]];
        if (shown < names.Count)
            result.Add($"and {names.Count - shown} more");

        return result;
    }

    /// <summary>Draws the list to the right of the game's tooltip, or to the left if there is no space.</summary>
    internal static void DrawLines(List<string> lines, Theme theme, Vector2 position, Vector2 tooltipSize)
    {
        var colors = theme.Push();
        var style = ImGui.GetStyle();
        var width = 0f;
        foreach (var line in lines)
            width = MathF.Max(width, ImGui.CalcTextSize(line).X);

        var size = new Vector2(width, (lines.Count * ImGui.GetTextLineHeightWithSpacing()) - style.ItemSpacing.Y) + (2 * style.WindowPadding);
        var screen = ImGuiHelpers.MainViewport;
        var x = position.X + tooltipSize.X;
        if (x + size.X > screen.Pos.X + screen.Size.X)
            x = position.X - size.X;

        var y = MathF.Max(screen.Pos.Y, MathF.Min(position.Y, screen.Pos.Y + screen.Size.Y - size.Y));
        ImGui.SetNextWindowPos(new Vector2(x, y));
        ImGui.SetNextWindowSize(size);

        // It never reacts to the mouse, so the game's windows below it still do.
        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoDocking;
        if (ImGui.Begin("###BagCheckmarksMissing", Flags))
        {
            var draw = ImGui.GetWindowDrawList();
            if (theme.HasEdge)
            {
                // Usually only the space inside the padding can be drawn on.
                var window = ImGui.GetWindowPos();
                ImGui.PushClipRect(window, window + size, false);
                Theme.Outline(draw, window, window + size, theme.Accent, style.WindowRounding, MathF.Max(1, 1.5f * ImGuiHelpers.GlobalScale));
                ImGui.PopClipRect();
            }

            Theme.Text(draw, ImGui.GetCursorScreenPos(), lines[0], theme.HasEdge ? theme.Accent : [Vector4.One]);
            ImGui.Dummy(new Vector2(width, ImGui.GetTextLineHeight()));
            for (var i = 1; i < lines.Count; i++)
                ImGui.TextColored(theme.Dim, lines[i]);
        }

        ImGui.End();
        Theme.Pop(colors);
    }
}
