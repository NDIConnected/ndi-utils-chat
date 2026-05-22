namespace NdiChat.Core;

public sealed class MessageDeduplicator
{
    private readonly Queue<(string Id, DateTime SeenAt)> _order = new();
    private readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _maxEntries;
    private readonly TimeSpan _maxAge;

    public MessageDeduplicator(int maxEntries = 2000, TimeSpan? maxAge = null)
    {
        _maxEntries = maxEntries;
        _maxAge = maxAge ?? TimeSpan.FromHours(2);
    }

    public bool TryAccept(string? messageId)
    {
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return true;
        }

        Prune();
        if (!_ids.Add(messageId))
        {
            return false;
        }

        _order.Enqueue((messageId, DateTime.UtcNow));
        while (_order.Count > _maxEntries)
        {
            var old = _order.Dequeue();
            _ids.Remove(old.Id);
        }

        return true;
    }

    public void Clear()
    {
        _order.Clear();
        _ids.Clear();
    }

    private void Prune()
    {
        var cutoff = DateTime.UtcNow - _maxAge;
        while (_order.Count > 0 && _order.Peek().SeenAt < cutoff)
        {
            var old = _order.Dequeue();
            _ids.Remove(old.Id);
        }
    }
}
