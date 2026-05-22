using NdiChat.Core;
using Xunit;
using NdiChat.Core.Models;

namespace NdiChat.Core.Tests;

public class ChatMetadataSerializerTests
{
    private readonly ChatMetadataSerializer _serializer = new();

    [Fact]
    public void RoundTrip_preserves_message_fields()
    {
        var session = new ChatSessionMetadata
        {
            SessionId = "session_test",
            Scope = "point_to_point"
        };
        session.Messages.Add(new ChatMessage
        {
            MessageId = "msg_1",
            SenderId = "hub",
            Text = "Hello @client_A",
            To = "client_A",
            Priority = "high",
            InReplyTo = "msg_0",
            MessageType = "text"
        });

        var xml = _serializer.Serialize(session);
        var parsed = _serializer.Deserialize(xml);

        Assert.NotNull(parsed);
        Assert.Equal("session_test", parsed!.SessionId);
        Assert.Equal("point_to_point", parsed.Scope);
        var msg = Assert.Single(parsed.Messages);
        Assert.Equal("msg_1", msg.MessageId);
        Assert.Equal("client_A", msg.To);
        Assert.Equal("high", msg.Priority);
        Assert.Equal("msg_0", msg.InReplyTo);
    }

    [Fact]
    public void Deserialize_ignores_non_chat_metadata()
    {
        var result = _serializer.Deserialize("<ndi_metadata type=\"other\"/>");
        Assert.Null(result);
    }
}
