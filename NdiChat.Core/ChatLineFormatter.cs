using NdiChat.Core.Models;

namespace NdiChat.Core;

public static class ChatLineFormatter
{
    public static string Format(ChatMessage message, bool pending = false)
    {
        var ts = message.TimestampUtc.ToLocalTime().ToString("HH:mm:ss");
        var toDisplay = string.IsNullOrWhiteSpace(message.To) ? string.Empty : $" → {message.To}";
        var priority = message.Priority is "normal" or "" ? string.Empty : $" [{message.Priority.ToUpperInvariant()}]";
        var type = message.MessageType is "text" or "" ? string.Empty : $" <{message.MessageType}>";
        var pendingMark = pending ? " (pending)" : string.Empty;
        var reply = string.IsNullOrWhiteSpace(message.InReplyTo) ? string.Empty : $" ↩ {message.InReplyTo}";
        return $"[{ts}]{priority}{type} {message.SenderId}{toDisplay}{reply}: {message.Text}{pendingMark}";
    }
}
