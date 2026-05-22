using NdiChat.Core;
using Xunit;
using NdiChat.Core.Models;

namespace NdiChat.Core.Tests;

public class ChatMessageFilterTests
{
    [Fact]
    public void Broadcast_is_visible_to_everyone()
    {
        var msg = new ChatMessage { SenderId = "hub", Text = "hi" };
        Assert.True(ChatMessageFilter.ShouldDisplay(msg, "client_A"));
    }

    [Fact]
    public void Directed_message_only_for_recipient_and_sender()
    {
        var msg = new ChatMessage { SenderId = "hub", To = "client_A", Text = "hi" };
        Assert.True(ChatMessageFilter.ShouldDisplay(msg, "client_A"));
        Assert.True(ChatMessageFilter.ShouldDisplay(msg, "hub"));
        Assert.False(ChatMessageFilter.ShouldDisplay(msg, "client_B"));
    }
}
