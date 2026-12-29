using System;
using Lumina.Text;

namespace BagCheckmarks;

/// <summary>
/// A text color. Exact is alpha, red, green, blue, the game shows this one. GameColor is the closest row in the game's
/// own color table (UIColor), for plugins like Umbra that draw the server info bar themselves and only know those.
/// </summary>
internal readonly record struct TextColor(uint Exact, uint GameColor);

/// <summary>Colored text for the chat and the server info bar. One character can only have one color.</summary>
internal static class ColoredText
{
    // The game's own symbols for letters in a box: BAGC, SHOP and MB.
    public const string BoxedName = "\uE072\uE071\uE077\uE073";
    public const string BoxedShop = "\uE083\uE078\uE07F\uE080";
    public const string BoxedMarketBoard = "\uE07D\uE072";

    // The game colors are rows that look the same in every UI theme.
    public static readonly TextColor[] Golden = [new(0xFFFFC240, 71)];
    public static readonly TextColor[] Green = [new(0xFF66F259, 570)];
    public static readonly TextColor[] Red = [new(0xFFFF2020, 518)];
    public static readonly TextColor[] Gray = [new(0xFF909090, 758)];
    public static readonly TextColor[] Rainbow =
    [
        new(0xFFFF6B6B, 544), new(0xFFFFA94D, 706), new(0xFFFFE066, 710), new(0xFF69DB7C, 570),
        new(0xFF4DD0E1, 754), new(0xFF74A9FF, 764), new(0xFFD08CFF, 522),
    ];

    public static TextColor[] Get(MarkColor color) => color switch
    {
        MarkColor.Golden => Golden,
        MarkColor.Green => Green,
        _ => Rainbow,
    };

    /// <summary>The colors of something that can be switched off. Gray means off.</summary>
    public static TextColor[] Get(bool isOn, MarkColor color) => isOn ? Get(color) : Gray;

    /// <summary>The colors of something that is only on or off.</summary>
    public static TextColor[] Get(bool isOn) => isOn ? Red : Gray;

    /// <summary>Adds text and spreads the colors evenly over its characters.</summary>
    public static SeStringBuilder AppendColored(this SeStringBuilder message, string text, TextColor[] colors)
    {
        // A single color needs only one pair of color codes, which keeps long messages short.
        var parts = colors.Length == 1 ? 1 : text.Length;
        for (var i = 0; i < parts; i++)
        {
            // The exact color is inside the game color, so it wins wherever it is supported.
            var color = colors[i * colors.Length / parts];
            var part = parts == 1 ? text : text[i].ToString();
            message.PushColorType(color.GameColor).PushColorBgra(color.Exact).Append(part).PopColor().PopColorType();
        }

        return message;
    }

    /// <summary>
    /// Adds what can be typed after a command: ([on] | [off]), and with colors also each color name in its own color.
    /// Brackets and lines get no color, so they look like normal chat text.
    /// </summary>
    public static SeStringBuilder AppendOptions(this SeStringBuilder message, bool withColors)
    {
        message.Append("([").AppendColored("on", Red).Append("] | [").AppendColored("off", Gray).Append("]");
        if (withColors)
        {
            foreach (var color in Enum.GetValues<MarkColor>())
                message.Append(" | [").AppendColored(color.ToString().ToLowerInvariant(), Get(color)).Append("]");
        }

        return message.Append(")");
    }
}
