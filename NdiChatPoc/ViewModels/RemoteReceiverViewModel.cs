namespace NdiChatPoc.ViewModels;

public sealed class RemoteReceiverViewModel
{
    public RemoteReceiverViewModel(string uuid, string name, string inputGroup, bool supportsConnect)
    {
        Uuid = uuid;
        Name = name;
        InputGroup = inputGroup;
        SupportsConnect = supportsConnect;
    }

    public string Uuid { get; }
    public string Name { get; }
    public string InputGroup { get; }
    public bool SupportsConnect { get; }

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Uuid : Name;
}
