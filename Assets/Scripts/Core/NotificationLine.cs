using System;

// One notification as the toast shows it: a headline and an optional detail line ("\n" splits them).
public readonly struct NotificationLine : IEquatable<NotificationLine>
{
    // A single line longer than this reads better as body text than as a capitalised headline.
    public const int HeadlineMaxCharacters = 30;

    public NotificationLine(string title, string detail, NotificationKind kind)
    {
        Title = title ?? string.Empty;
        Detail = detail ?? string.Empty;
        Kind = kind;
    }

    public string Title { get; }
    public string Detail { get; }
    public NotificationKind Kind { get; }

    public bool HasDetail => Detail.Length > 0;
    public bool IsEmpty => Title.Length == 0 && Detail.Length == 0;
    public int Length => Title.Length + Detail.Length;
    public bool TitleIsHeadline => HasDetail || Title.Length <= HeadlineMaxCharacters;

    public static NotificationLine From(string message, NotificationKind kind)
    {
        string text = (message ?? string.Empty).Replace("\r", string.Empty).Trim();
        int split = text.IndexOf('\n');
        if (split < 0) return new NotificationLine(text, string.Empty, kind);
        return new NotificationLine(text.Substring(0, split).Trim(), text.Substring(split + 1).Trim(), kind);
    }

    public bool Equals(NotificationLine other) =>
        Kind == other.Kind && string.Equals(Title, other.Title, StringComparison.Ordinal) &&
        string.Equals(Detail, other.Detail, StringComparison.Ordinal);

    public override bool Equals(object obj) => obj is NotificationLine other && Equals(other);
    public override int GetHashCode() => (Title ?? string.Empty).GetHashCode() ^ (int)Kind;
}
