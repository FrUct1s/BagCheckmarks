using System.Numerics;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Lumina.Text;
using Lumina.Text.ReadOnly;

namespace BagCheckmarks;

/// <summary>
/// A text color. Exact is alpha, red, green, blue, the game shows this one. GameColor is the closest row in the game's
/// own color table (UIColor), for plugins like Umbra that draw the server info bar themselves and only know those.
/// </summary>
internal readonly record struct TextColor(uint Exact, uint GameColor)
{
    /// <summary>The exact color as red, green, blue and alpha from 0 to 1, for our own windows.</summary>
    public Vector4 ToVector() => new Vector4((Exact >> 16) & 255, (Exact >> 8) & 255, Exact & 255, Exact >> 24) / 255;
}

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
    /// Adds text in brackets that can be clicked. What a click does was given to Dalamud together with the link.
    /// The brackets get no color, so they look like normal chat text.
    /// </summary>
    public static SeStringBuilder AppendLink(this SeStringBuilder message, DalamudLinkPayload link, string text, TextColor[] colors)
        => message
            .Append((ReadOnlySeStringSpan)link.Encode()) // the link starts here
            .Append("[").AppendColored(text, colors).Append("]")
            .Append((ReadOnlySeStringSpan)RawPayload.LinkTerminator.Encode()); // and ends here

    /// <summary>Adds one line for each setting, with its symbol and state in the current color.</summary>
    public static SeStringBuilder AppendStates(this SeStringBuilder message, Settings settings)
    {
        AppendLine("✓", "Check mark", settings.ShowCheckMark ? settings.Color.ToString() : "Off", Get(settings.ShowCheckMark, settings.Color));
        AppendLine("□", "Border", settings.ShowGlow ? settings.GlowColor.ToString() : "Off", Get(settings.ShowGlow, settings.GlowColor));
        AppendLine(BoxedShop, "Shops", settings.ShowInShops ? "On" : "Off", Get(settings.ShowInShops));
        AppendLine(BoxedMarketBoard, "Market board", settings.ShowOnMarketBoard ? "On" : "Off", Get(settings.ShowOnMarketBoard));
        return message;

        void AppendLine(string symbol, string name, string state, TextColor[] colors)
            => message.AppendColored(symbol, colors).Append($" {name}: ").AppendColored(state, colors).AppendNewLine();
    }
}
