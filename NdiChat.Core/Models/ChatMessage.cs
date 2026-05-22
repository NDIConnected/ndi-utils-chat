namespace NdiChat.Core.Models;

public class ChatMessage
{
    public string MessageId { get; set; } = Guid.NewGuid().ToString("N");
    public string SenderId { get; set; } = string.Empty;
    public string MessageType { get; set; } = "text";
    public string Text { get; set; } = string.Empty;
    public string Lang { get; set; } = "en";
    public string Format { get; set; } = "plain";
    public string Priority { get; set; } = "normal";
    public string? InReplyTo { get; set; }
    public string? To { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
