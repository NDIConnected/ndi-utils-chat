namespace NdiChat.Core;

public static class RecipientParser
{
    public static (string CleanText, string? To) ExtractTextAndTo(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (string.Empty, null);
        }

        var tokens = text.Split([' ', '\t', '\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var recipients = tokens
            .Where(t => t.StartsWith("@", StringComparison.Ordinal) && t.Length > 1)
            .Select(t => t.TrimStart('@').TrimEnd(',', '.', ';', ':', '!', '?'))
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var cleanedWords = text.Split(' ')
            .Where(w => !w.StartsWith("@", StringComparison.Ordinal))
            .ToArray();
        var cleanText = string.Join(' ', cleanedWords).Trim();

        return (cleanText, recipients.Length == 0 ? null : string.Join(',', recipients));
    }
}
