namespace AdbTerminal.Models;

public enum ChatColor
{
    Green,
    DarkGreen,
    Yellow,
    Cyan,
    DarkCyan,
    Red,
    DarkRed,
    Magenta,
    Gray,
    DarkGray,
    White
}

public sealed record ChatSegment(string Text, ChatColor Color = ChatColor.White);

public sealed class ChatLine
{
    public List<ChatSegment> Segments { get; } = new();

    public static ChatLine Single(string text, ChatColor color = ChatColor.White)
    {
        var line = new ChatLine();
        line.Segments.Add(new ChatSegment(text, color));
        return line;
    }

    public static ChatLine Of(params ChatSegment[] segments)
    {
        var line = new ChatLine();
        line.Segments.AddRange(segments);
        return line;
    }
}

public sealed class SuggestionItem
{
    public string Insert { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Tip { get; init; } = string.Empty;
}

public sealed class SuggestionResult
{
    public List<SuggestionItem> Items { get; init; } = new();
    public string GhostHint { get; init; } = string.Empty;
    public int TokenStart { get; init; }
    public int TokenLength { get; init; }
}

public sealed class CommandHelpEntry
{
    public required string Command { get; init; }
    public required string Category { get; init; }
    public required string Usage { get; init; }
    public required string Desc { get; init; }
    public string[] Aliases { get; init; } = Array.Empty<string>();
    public List<KeyValuePair<string, string>> Subs { get; init; } = new();
    public string[] Examples { get; init; } = Array.Empty<string>();
}
