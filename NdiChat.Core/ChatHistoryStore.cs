using System.Text.Json;
using NdiChat.Core.Models;

namespace NdiChat.Core;

public sealed class ChatHistoryStore
{
    private readonly string _directory;
    private readonly int _maxLines;
    private readonly Action<string> _deleteFile;

    /// <param name="deleteFile">
    /// How <see cref="Clear"/> removes a history file. Defaults to a permanent delete;
    /// the desktop app passes a Recycle Bin delete so a cleared chat can be restored.
    /// </param>
    public ChatHistoryStore(string? directory = null, int maxLines = 200, Action<string>? deleteFile = null)
    {
        _directory = directory ?? Path.Combine(AppDataPaths.Root, "history");
        _maxLines = maxLines;
        _deleteFile = deleteFile ?? File.Delete;
    }

    public void Append(string sessionId, ChatMessage message)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            var path = GetPath(sessionId);
            var lines = File.Exists(path)
                ? File.ReadAllLines(path).ToList()
                : new List<string>();

            lines.Add(JsonSerializer.Serialize(message));
            if (lines.Count > _maxLines)
            {
                lines = lines.Skip(lines.Count - _maxLines).ToList();
            }

            File.WriteAllLines(path, lines);
        }
        catch
        {
            // best effort
        }
    }

    public IReadOnlyList<ChatMessage> Load(string sessionId)
    {
        try
        {
            var path = GetPath(sessionId);
            if (!File.Exists(path))
            {
                return Array.Empty<ChatMessage>();
            }

            var result = new List<ChatMessage>();
            foreach (var line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                var msg = JsonSerializer.Deserialize<ChatMessage>(line);
                if (msg != null)
                {
                    result.Add(msg);
                }
            }

            return result;
        }
        catch
        {
            return Array.Empty<ChatMessage>();
        }
    }

    /// <summary>Deletes the stored history for a session. Returns false if the file could not be removed.</summary>
    public bool Clear(string sessionId)
    {
        try
        {
            var path = GetPath(sessionId);
            if (File.Exists(path))
            {
                _deleteFile(path);
            }

            return !File.Exists(path);
        }
        catch
        {
            return false;
        }
    }

    private string GetPath(string sessionId)
    {
        var safe = string.Join("_", sessionId.Split(Path.GetInvalidFileNameChars()));
        return Path.Combine(_directory, $"{safe}.jsonl");
    }
}
