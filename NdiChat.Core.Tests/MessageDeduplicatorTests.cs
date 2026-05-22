using NdiChat.Core;
using Xunit;

namespace NdiChat.Core.Tests;

public class MessageDeduplicatorTests
{
    [Fact]
    public void Rejects_duplicate_ids()
    {
        var dedup = new MessageDeduplicator();
        Assert.True(dedup.TryAccept("a"));
        Assert.False(dedup.TryAccept("a"));
        Assert.True(dedup.TryAccept("b"));
    }
}
