namespace AdbTerminal.Models;

public enum ChatColor : byte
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

public sealed record ChatSegment(string Text, ChatColor Color = ChatColor.White)
{
    public static readonly ChatSegment Empty = new(string.Empty, ChatColor.White);
}

public sealed class ChatLine
{
    public List<ChatSegment> Segments { get; }

    public ChatLine()
    {
        Segments = new List<ChatSegment>();
    }

    private ChatLine(int capacity)
    {
        Segments = new List<ChatSegment>(capacity);
    }

    public static ChatLine Single(string text, ChatColor color = ChatColor.White)
    {
        var line = new ChatLine(1);
        var segment = text.Length == 0 && color == ChatColor.White
            ? ChatSegment.Empty
            : new ChatSegment(text, color);
        line.Segments.Add(segment);
        return line;
    }

    public static ChatLine Of(params ChatSegment[] segments)
    {
        if (segments.Length == 0) return new ChatLine(0);

        var line = new ChatLine(segments.Length);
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
    public string GhostHint { get; set; } = string.Empty;
    public int TokenStart { get; set; }
    public int TokenLength { get; set; }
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
