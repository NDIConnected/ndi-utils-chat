namespace NdiChatPoc.Services;

public sealed class Ndi6Options
{
    public string? DiscoveryServerUrl { get; init; }
    public bool EnableSendAdvertiser { get; init; } = true;
    public bool EnableRecvAdvertiser { get; init; } = true;
    public bool EnableRecvListener { get; init; } = true;
    public bool AllowRemoteConnect { get; init; } = true;
    public string? ReceiverInputGroupName { get; init; }
}
