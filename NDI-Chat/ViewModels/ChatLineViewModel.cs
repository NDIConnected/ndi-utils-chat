using System.Globalization;
using System.Windows.Media;
using NdiChat.Core;
using NdiChat.Core.Models;

namespace NdiChat.ViewModels;

public sealed class ChatLineViewModel
{
    private static readonly TimeSpan GroupingWindow = TimeSpan.FromMinutes(2);

    private static readonly Brush[] SenderPalette =
    [
        Frozen(0x7E, 0xC8, 0xFF),
        Frozen(0x9B, 0xE7, 0xA8),
        Frozen(0xF5, 0xC2, 0x6B),
        Frozen(0xE8, 0x9F, 0xD4),
        Frozen(0xB0, 0xB8, 0xFF),
        Frozen(0xFF, 0xB3, 0x8A)
    ];

    private static readonly Brush CriticalBrush = Frozen(0xFF, 0x6B, 0x6B);
    private static readonly Brush HighBrush = Frozen(0xFF, 0xB8, 0x4D);
    private static readonly Brush LowBrush = Frozen(0x8B, 0x8C, 0x96);

    public ChatLineViewModel(ChatMessage message, bool pending, bool isOwn, ChatLineViewModel? previous)
    {
        Message = message;
        MessageId = message.MessageId;
        IsPending = pending;
        IsOwn = isOwn;
        DisplayText = ChatLineFormatter.Format(message, pending);
        SenderBrush = BrushForSender(message.SenderId);

        var local = message.TimestampUtc.ToLocalTime();
        LocalTime = local;
        TimeText = local.ToString("HH:mm", CultureInfo.CurrentCulture);
        FullTimestamp = local.ToString("F", CultureInfo.CurrentCulture);

        ToText = string.IsNullOrWhiteSpace(message.To)
            ? null
            : "→ " + string.Join(", ", message.To.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(t => "@" + t));

        TypeLabel = message.MessageType is "text" or "" ? null : message.MessageType;

        (PriorityLabel, PriorityBrush) = message.Priority switch
        {
            "critical" => ("CRITICAL", CriticalBrush),
            "high" => ("HIGH", HighBrush),
            "low" => ("low", LowBrush),
            _ => ((string?)null, (Brush?)null)
        };

        IsHighlighted = message.Priority is "critical" or "high";

        DateHeader = previous is null || previous.LocalTime.Date != local.Date
            ? FormatDateHeader(local)
            : null;

        IsContinuation = DateHeader is null
                         && previous is not null
                         && previous.IsOwn == isOwn
                         && string.Equals(previous.Message.SenderId, message.SenderId, StringComparison.OrdinalIgnoreCase)
                         && !previous.IsHighlighted
                         && !IsHighlighted
                         && local - previous.LocalTime < GroupingWindow
                         && string.Equals(previous.Message.To, message.To, StringComparison.OrdinalIgnoreCase);
    }

    public ChatMessage Message { get; }
    public string MessageId { get; }
    public string DisplayText { get; }
    public bool IsPending { get; }
    public bool IsOwn { get; }
    public string SenderId => Message.SenderId;
    public string Text => Message.Text;
    public Brush SenderBrush { get; }
    public DateTime LocalTime { get; }
    public string TimeText { get; }
    public string FullTimestamp { get; }
    public string? ToText { get; }
    public string? TypeLabel { get; }
    public string? PriorityLabel { get; }
    public Brush? PriorityBrush { get; }
    public bool IsHighlighted { get; }
    public string? DateHeader { get; }
    public bool IsContinuation { get; }
    public bool ShowMeta => !IsContinuation;

    /// <summary>Creates a confirmed copy of a pending line, keeping its position-dependent layout.</summary>
    public ChatLineViewModel AsConfirmed(ChatMessage message, ChatLineViewModel? previous) =>
        new(message, pending: false, IsOwn, previous);

    private static string FormatDateHeader(DateTime local)
    {
        var today = DateTime.Today;
        if (local.Date == today)
        {
            return "Today";
        }

        if (local.Date == today.AddDays(-1))
        {
            return "Yesterday";
        }

        return local.ToString("dddd d MMMM yyyy", CultureInfo.CurrentCulture);
    }

    private static Brush BrushForSender(string senderId)
    {
        // Stable across runs (string.GetHashCode is randomized per process).
        var hash = 0;
        foreach (var c in senderId.ToLowerInvariant())
        {
            hash = unchecked(hash * 31 + c);
        }

        return SenderPalette[(hash & 0x7FFFFFFF) % SenderPalette.Length];
    }

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
