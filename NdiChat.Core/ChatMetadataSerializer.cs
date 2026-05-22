using System.Globalization;
using System.Xml.Linq;
using NdiChat.Core.Models;

namespace NdiChat.Core;

public class ChatMetadataSerializer
{
    private const string RootType = "chat";

    public string Serialize(ChatSessionMetadata sessionMeta)
    {
        ArgumentNullException.ThrowIfNull(sessionMeta);
        if (sessionMeta.Messages.Count == 0)
        {
            throw new ArgumentException("Session metadata must contain at least one message.", nameof(sessionMeta));
        }

        var sessionElement = new XElement("Session",
            new XAttribute("id", sessionMeta.SessionId),
            new XAttribute("scope", sessionMeta.Scope),
            sessionMeta.Messages.Select(BuildMessageElement));

        var root = new XElement("ndi_metadata",
            new XAttribute("type", RootType),
            new XAttribute("version", AppInfo.SpecVersion),
            sessionElement);

        return new XDocument(root).ToString(SaveOptions.DisableFormatting);
    }

    public ChatSessionMetadata? Deserialize(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        try
        {
            var doc = XDocument.Parse(xml);
            var root = doc.Root;
            if (root == null || root.Name != "ndi_metadata" || (string?)root.Attribute("type") != RootType)
            {
                return null;
            }

            var sessionElement = root.Element("Session");
            if (sessionElement == null)
            {
                return null;
            }

            var session = new ChatSessionMetadata
            {
                SessionId = (string?)sessionElement.Attribute("id") ?? string.Empty,
                Scope = (string?)sessionElement.Attribute("scope") ?? "group"
            };

            foreach (var messageElement in sessionElement.Elements("Message"))
            {
                session.Messages.Add(new ChatMessage
                {
                    MessageId = (string?)messageElement.Element("MessageId") ?? Guid.NewGuid().ToString("N"),
                    SenderId = (string?)messageElement.Element("SenderId") ?? string.Empty,
                    MessageType = (string?)messageElement.Element("MessageType") ?? "text",
                    Text = (string?)messageElement.Element("Text") ?? string.Empty,
                    Lang = (string?)messageElement.Element("Lang") ?? "en",
                    Format = (string?)messageElement.Element("Format") ?? "plain",
                    Priority = (string?)messageElement.Element("Priority") ?? "normal",
                    InReplyTo = (string?)messageElement.Element("InReplyTo"),
                    To = (string?)messageElement.Element("To"),
                    TimestampUtc = ParseTimestamp((string?)messageElement.Element("TimestampUtc"))
                });
            }

            return session;
        }
        catch
        {
            return null;
        }
    }

    private static XElement BuildMessageElement(ChatMessage message)
    {
        var element = new XElement("Message",
            new XElement("MessageId", message.MessageId),
            new XElement("SenderId", message.SenderId),
            new XElement("MessageType", message.MessageType),
            new XElement("Text", message.Text),
            new XElement("Lang", message.Lang),
            new XElement("Format", message.Format),
            new XElement("Priority", message.Priority),
            new XElement("TimestampUtc", message.TimestampUtc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture))
        );

        if (!string.IsNullOrWhiteSpace(message.InReplyTo))
        {
            element.Add(new XElement("InReplyTo", message.InReplyTo));
        }

        if (!string.IsNullOrWhiteSpace(message.To))
        {
            element.Add(new XElement("To", message.To));
        }

        return element;
    }

    private static DateTime ParseTimestamp(string? value)
    {
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var result))
        {
            return result.ToUniversalTime();
        }

        return DateTime.UtcNow;
    }
}
