using System;
using Lumina.Text;

namespace BagCheckmarks;

/// <summary>Colored text for the chat and the server info bar. One character can only have one color.</summary>
internal static class ColoredText
{
    // The game's own symbols for letters in a box: BAGC, SHOP and MB.
    public const string BoxedName = "\uE072\uE071\uE077\uE073";
    public const string BoxedShop = "\uE083\uE078\uE07F\uE080";
    public const string BoxedMarketBoard = "\uE07D\uE072";

    // Alpha, red, green, blue.
    public static readonly uint[] Golden = [0xFFFFC240];
    public static readonly uint[] Green = [0xFF66F259];
    public static readonly uint[] Gray = [0xFF909090];
    public static readonly uint[] Rainbow = [0xFFFF6B6B, 0xFFFFA94D, 0xFFFFE066, 0xFF69DB7C, 0xFF4DD0E1, 0xFF74A9FF, 0xFFD08CFF];

    public static uint[] Get(MarkColor color) => color switch
    {
        MarkColor.Golden => Golden,
        MarkColor.Green => Green,
        _ => Rainbow,
    };

    /// <summary>The colors of something that can be switched off. Gray means off.</summary>
    public static uint[] Get(bool isOn, MarkColor color) => isOn ? Get(color) : Gray;

    /// <summary>Adds text and spreads the colors evenly over its characters.</summary>
    public static SeStringBuilder AppendColored(this SeStringBuilder message, string text, uint[] colors)
    {
        for (var i = 0; i < text.Length; i++)
            message.PushColorBgra(colors[i * colors.Length / text.Length]).Append(text[i].ToString()).PopColor();

        return message;
    }

    /// <summary>Adds the names of all colors, each in its own color.</summary>
    public static SeStringBuilder AppendColorNames(this SeStringBuilder message)
    {
        foreach (var color in Enum.GetValues<MarkColor>())
            message.AppendColored($" {color.ToString().ToLowerInvariant()}", Get(color));

        return message;
    }

    public static SeStringBuilder AppendOnOff(this SeStringBuilder message)
        => message.AppendColored(" on", Green).AppendColored(" off", Gray);
}
