namespace NdiChat.Core.Models;

public class ChatSessionMetadata
{
    public string SessionId { get; set; } = "session_demo_1";
    public string Scope { get; set; } = "group";
    public List<ChatMessage> Messages { get; } = new();
}
