namespace NdiChat.Core.Models;

public class ChatSessionMetadata
{
    public string SessionId { get; set; } = "session_poc_1";
    public string Scope { get; set; } = "group";
    public List<ChatMessage> Messages { get; } = new();
}
