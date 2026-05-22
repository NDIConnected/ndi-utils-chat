using System.Windows.Media;
using NdiChat.Core;
using NdiChat.Core.Models;

namespace NdiChatPoc.ViewModels;

public sealed class ChatLineViewModel
{
    private static readonly Brush[] SenderPalette =
    [
        BrushFromRgb(0x7E, 0xC8, 0xFF),
        BrushFromRgb(0x9B, 0xE7, 0xA8),
        BrushFromRgb(0xF5, 0xC2, 0x6B),
        BrushFromRgb(0xE8, 0x9F, 0xD4),
        BrushFromRgb(0xB0, 0xB8, 0xFF),
        BrushFromRgb(0xFF, 0xB3, 0x8A)
    ];

    public ChatLineViewModel(ChatMessage message, bool pending)
    {
        Message = message;
        MessageId = message.MessageId;
        DisplayText = ChatLineFormatter.Format(message, pending);
        IsPending = pending;
        Foreground = BrushForSender(message.SenderId);
        if (pending)
        {
            Foreground = Brushes.Gray;
        }
        else if (message.Priority is "high" or "critical")
        {
            Foreground = message.Priority == "critical"
                ? BrushFromRgb(0xFF, 0x6B, 0x6B)
                : BrushFromRgb(0xFF, 0xB8, 0x4D);
        }
    }

    public ChatMessage Message { get; }
    public string MessageId { get; }
    public string DisplayText { get; }
    public Brush Foreground { get; }
    public bool IsPending { get; }

    private static Brush BrushForSender(string senderId)
    {
        var hash = Math.Abs(senderId.GetHashCode(StringComparison.OrdinalIgnoreCase));
        return SenderPalette[hash % SenderPalette.Length];
    }

    private static SolidColorBrush BrushFromRgb(byte r, byte g, byte b) =>
        new(Color.FromRgb(r, g, b));
}
