using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace BagCheckmarks;

/// <summary>How the settings window looks. The numbers are saved, so don't change them.</summary>
public enum WindowTheme
{
    Golden = 0,
    Green = 1,
    Rainbow = 2,
    Dalamud = 3,
}

/// <summary>The colors of a theme and the shapes that are drawn with them.</summary>
/// <param name="Accent">For the title, the window's edge and switches that are on. Several colors run from left to right.</param>
/// <param name="Card">Behind each group of settings.</param>
/// <param name="Line">Around things that are off or not chosen.</param>
/// <param name="Dim">For less important text.</param>
/// <param name="Knob">The round part of a switch that is on.</param>
internal sealed record Theme(Vector4[] Accent, Vector4 Card, Vector4 Line, Vector4 Dim, Vector4 Knob)
{
    // The window behind the settings and its title bar. Null for Dalamud, which keeps the player's own style.
    private (Vector4 Window, Vector4 TitleBar)? background;

    private static readonly Theme Golden = Create(MarkColor.Golden, 0x14100A, 0x211A0E, 0x54421F, 0xC8B48A, 0x100C07);
    private static readonly Theme Green = Create(MarkColor.Green, 0x0A130C, 0x112015, 0x27492E, 0x9FC3A5, 0x070E08);
    private static readonly Theme Rainbow = Create(MarkColor.Rainbow, 0x0C1019, 0x131B28, 0x33415A, 0xAAB4CC, 0x0A0E16);

    /// <summary>The colors of a check mark or border, for our own windows. Gray if it is off.</summary>
    public static Vector4[] Colors(MarkColor color, bool isOn = true) => Array.ConvertAll(ColoredText.Get(isOn, color), c => c.ToVector());

    /// <summary>The colors of the round button that chooses a theme.</summary>
    public static Vector4[] ButtonColors(WindowTheme theme) => theme switch
    {
        WindowTheme.Golden => Golden.Accent,
        WindowTheme.Green => Green.Accent,
        WindowTheme.Rainbow => Rainbow.Accent,
        _ => [Rgb(0xB03A3A)], // the red of Dalamud's own windows
    };

    public static Theme Get(WindowTheme theme) => theme switch
    {
        WindowTheme.Golden => Golden,
        WindowTheme.Green => Green,
        WindowTheme.Rainbow => Rainbow,
        _ => FromDalamud(),
    };

    /// <summary>Call this before the window is drawn, and <see cref="Pop"/> with the result after it.</summary>
    /// <returns>How many colors were set.</returns>
    public int Push()
    {
        if (background is not { } b)
            return 0;

        ImGui.PushStyleColor(ImGuiCol.WindowBg, b.Window with { W = 0.95f });
        ImGui.PushStyleColor(ImGuiCol.TitleBg, b.TitleBar);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, b.TitleBar);
        ImGui.PushStyleColor(ImGuiCol.PopupBg, b.TitleBar with { W = 0.97f });
        ImGui.PushStyleColor(ImGuiCol.Text, Vector4.One);
        ImGui.PushStyleColor(ImGuiCol.Border, Line);
        ImGui.PushStyleColor(ImGuiCol.Separator, Line);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Line);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Line);
        return 9;
    }

    public static void Pop(int colors) => ImGui.PopStyleColor(colors);

    /// <summary>Whether the window gets an edge in the accent colors.</summary>
    public bool HasEdge => background != null;

    /// <summary>A filled shape. A rounding of half the height makes it a circle or a pill.</summary>
    public static void Fill(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4[] colors, float rounding)
    {
        if (colors.Length == 1)
        {
            draw.AddRectFilled(min, max, ImGui.GetColorU32(colors[0]), rounding);
            return;
        }

        // The same shape once for each color step, with only its own part visible.
        var steps = Math.Clamp((int)((max.X - min.X) / 2), colors.Length, 3 * colors.Length);
        var width = (max.X - min.X) / steps;
        for (var i = 0; i < steps; i++)
        {
            var left = min.X + (i * width);
            draw.PushClipRect(new Vector2(left, min.Y), new Vector2(left + width, max.Y), true);
            draw.AddRectFilled(min, max, ImGui.GetColorU32(Blend(colors, (i + 0.5f) / steps)), rounding);
            draw.PopClipRect();
        }
    }

    /// <summary>A line around a shape.</summary>
    public static void Outline(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4[] colors, float rounding, float thickness)
    {
        // Lines are drawn around their middle, so go inwards by half a line to stay inside.
        min += new Vector2(thickness / 2);
        max -= new Vector2(thickness / 2);
        rounding = MathF.Min(rounding, (max.Y - min.Y) / 2);

        var first = draw.VtxBuffer.Size;
        AddSide(min.X + rounding, max.Y - rounding, min.Y + rounding, 1);
        AddStraight(min.Y, forward: true);
        AddSide(max.X - rounding, min.Y + rounding, max.Y - rounding, 3);
        AddStraight(max.Y, forward: false);
        draw.PathStroke(uint.MaxValue, ImDrawFlags.Closed, thickness);
        Color(draw, first, min.X, max.X, colors);

        // Two corners, or a half circle if they touch: the same point twice would leave a dent in the line.
        void AddSide(float x, float firstY, float secondY, int quarter)
        {
            var start = quarter * MathF.PI / 2;
            if (MathF.Abs(firstY - secondY) < 0.5f)
            {
                draw.PathArcTo(new Vector2(x, (firstY + secondY) / 2), rounding, start, start + MathF.PI, 16);
                return;
            }

            draw.PathArcTo(new Vector2(x, firstY), rounding, start, start + (MathF.PI / 2), 8);
            draw.PathArcTo(new Vector2(x, secondY), rounding, start + (MathF.PI / 2), start + MathF.PI, 8);
        }

        // Colors change only from point to point, so a long line needs some points on its way.
        void AddStraight(float y, bool forward)
        {
            var steps = colors.Length == 1 ? 0 : 2 * colors.Length;
            for (var i = 1; i < steps; i++)
            {
                var part = (float)(forward ? i : steps - i) / steps;
                draw.PathLineTo(new Vector2(float.Lerp(min.X + rounding, max.X - rounding, part), y));
            }
        }
    }

    /// <summary>A check mark that fits into a square.</summary>
    public static void CheckMark(ImDrawListPtr draw, Vector2 position, float size, Vector4[] colors)
    {
        var first = draw.VtxBuffer.Size;
        Vector2 start = new(0.08f, 0.55f), bottom = new(0.37f, 0.84f), end = new(0.92f, 0.18f);
        draw.PathLineTo(position + (start * size));
        draw.PathLineTo(position + (bottom * size));
        for (var i = 1; i <= 4; i++)
            draw.PathLineTo(position + (Vector2.Lerp(bottom, end, i / 4f) * size));

        draw.PathStroke(uint.MaxValue, ImDrawFlags.None, size * 0.17f);
        Color(draw, first, position.X, position.X + size, colors);
    }

    /// <summary>Text in one or several colors.</summary>
    public static void Text(ImDrawListPtr draw, Vector2 position, string text, Vector4[] colors)
    {
        var first = draw.VtxBuffer.Size;
        draw.AddText(position, uint.MaxValue, text);
        Color(draw, first, position.X, position.X + ImGui.CalcTextSize(text).X, colors);
    }

    /// <summary>Gives everything that was drawn in white since the given corner point its colors, from left to right.</summary>
    private static unsafe void Color(ImDrawListPtr draw, int first, float left, float right, Vector4[] colors)
    {
        var points = draw.VtxBuffer;
        for (var i = first; i < points.Size; i++)
        {
            ref var point = ref points.Data[i];

            // The alpha stays, because it makes the edges smooth.
            var color = Blend(colors, (point.Pos.X - left) / (right - left));
            color.W *= (point.Col >> 24) / 255f;
            point.Col = ImGui.GetColorU32(color);
        }
    }

    /// <summary>The color at a place between 0 (left) and 1 (right).</summary>
    private static Vector4 Blend(Vector4[] colors, float place)
    {
        var position = Math.Clamp(place, 0, 1) * (colors.Length - 1);
        var index = Math.Min((int)position, Math.Max(colors.Length - 2, 0));
        return colors.Length == 1 ? colors[0] : Vector4.Lerp(colors[index], colors[index + 1], position - index);
    }

    private static Theme Create(MarkColor accent, uint window, uint card, uint line, uint dim, uint titleBar)
        => new(Colors(accent), Rgb(card), Rgb(line), Rgb(dim), Rgb(titleBar)) { background = (Rgb(window), Rgb(titleBar)) };

    /// <summary>The style the player has set for all Dalamud windows.</summary>
    private static unsafe Theme FromDalamud()
    {
        var card = *ImGui.GetStyleColorVec4(ImGuiCol.FrameBg);
        return new Theme(
            [*ImGui.GetStyleColorVec4(ImGuiCol.TabActive) with { W = 1 }],
            card with { W = card.W * 0.5f },
            *ImGui.GetStyleColorVec4(ImGuiCol.Border),
            Vector4.Lerp(*ImGui.GetStyleColorVec4(ImGuiCol.TextDisabled), *ImGui.GetStyleColorVec4(ImGuiCol.Text), 0.35f),
            *ImGui.GetStyleColorVec4(ImGuiCol.Text));
    }

    private static Vector4 Rgb(uint color) => new TextColor(0xFF000000 | color, 0).ToVector();
}
