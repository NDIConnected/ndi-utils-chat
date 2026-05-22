using NdiChat.Core.Models;

namespace NdiChat.Core;

public static class ChatMessageFilter
{
    public static bool ShouldDisplay(ChatMessage message, string participantId)
    {
        if (string.IsNullOrWhiteSpace(message.To))
        {
            return true;
        }

        var targets = message.To.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return targets.Any(target => string.Equals(target, participantId, StringComparison.OrdinalIgnoreCase))
               || string.Equals(message.SenderId, participantId, StringComparison.OrdinalIgnoreCase);
    }
}
