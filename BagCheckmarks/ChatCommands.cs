using System.Linq;

namespace BagCheckmarks;

/// <summary>A word that can follow a command, such as "green", with its short form and what it does.</summary>
internal sealed record CommandOption(string Name, string ShortName, bool IsOn, MarkColor? Color, TextColor[] TextColors);

/// <summary>
/// The words that the chat commands know. The commands, the reply to a wrong command and the help in the settings
/// window all use these lists, so they always match.
/// </summary>
internal static class ChatCommands
{
    public const string LongName = "/bagcheckmarks";
    public const string Name = "/bagc";

    /// <summary>For shops and the market board.</summary>
    public static readonly CommandOption[] OnOff =
    [
        new("on", "1", true, null, ColoredText.Red),
        new("off", "0", false, null, ColoredText.Gray),
    ];

    /// <summary>For the check mark and the border. Choosing a color also turns them on.</summary>
    public static readonly CommandOption[] OnOffAndColors =
    [
        .. OnOff,
        new("golden", "go", true, MarkColor.Golden, ColoredText.Golden),
        new("green", "g", true, MarkColor.Green, ColoredText.Green),
        new("rainbow", "r", true, MarkColor.Rainbow, ColoredText.Rainbow),
    ];

    /// <summary>What a setting becomes with the words after its command. Without a word it switches between on and off.</summary>
    /// <returns>The new state, or null if the words are wrong.</returns>
    public static (bool IsOn, MarkColor Color)? Choose(string[] words, CommandOption[] options, bool isOn, MarkColor color = default)
    {
        if (words.Length == 0)
            return (!isOn, color);

        var option = words.Length == 1 ? options.FirstOrDefault(o => o.Name == words[0] || o.ShortName == words[0]) : null;
        return option == null ? null : (option.IsOn, option.Color ?? color);
    }
}
