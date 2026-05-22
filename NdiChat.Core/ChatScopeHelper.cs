namespace NdiChat.Core;

public static class ChatScopeHelper
{
    public static string ResolveScope(bool hasDirectedRecipient, bool isSenderHub) =>
        isSenderHub ? "group" : hasDirectedRecipient ? "point_to_point" : "group";
}
