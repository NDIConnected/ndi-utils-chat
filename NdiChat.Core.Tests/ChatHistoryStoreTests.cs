using NdiChat.Core;
using NdiChat.Core.Models;
using Xunit;

namespace NdiChat.Core.Tests;

public class ChatHistoryStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ndichat-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Clear_RemovesOnlyThatSession()
    {
        var store = new ChatHistoryStore(_dir);
        store.Append("001", new ChatMessage { SenderId = "hub", Text = "one" });
        store.Append("002", new ChatMessage { SenderId = "hub", Text = "two" });

        Assert.True(store.Clear("001"));

        Assert.Empty(store.Load("001"));
        Assert.Single(store.Load("002"));
    }

    [Fact]
    public void Clear_MissingSession_Succeeds()
    {
        var store = new ChatHistoryStore(_dir);
        Assert.True(store.Clear("does-not-exist"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
