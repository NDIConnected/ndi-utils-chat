using System.IO;
using System.Text.Json;

namespace NdiChatPoc.Services;

public sealed class AppSettings
{
    public string? ParticipantId { get; set; }
    public string? NdiSourceName { get; set; }
    public string? SessionId { get; set; }
    public string? SelectedSourceName { get; set; }
    public string? SelectedSourceUrl { get; set; }

    private static string GetSettingsPath(string profile) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NdiChatPoc", $"settings_{profile}.json");

    public static AppSettings Load(string profile)
    {
        try
        {
            var path = GetSettingsPath(profile);
            if (!File.Exists(path))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(string profile)
    {
        try
        {
            var path = GetSettingsPath(profile);
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch
        {
            // best effort
        }
    }
}

public sealed class GlobalAppSettings
{
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public bool EnableDebugLogging { get; set; }
    public string? NdiDiscoveryServerUrl { get; set; }
    public bool EnableNdi6Discovery { get; set; } = true;
    public bool AllowNdi6RemoteConnect { get; set; } = true;

    private static string SettingsFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NdiChatPoc", "global.json");

    public static GlobalAppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
            {
                return new GlobalAppSettings();
            }

            return JsonSerializer.Deserialize<GlobalAppSettings>(File.ReadAllText(SettingsFilePath)) ?? new GlobalAppSettings();
        }
        catch
        {
            return new GlobalAppSettings();
        }
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(SettingsFilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // best effort
        }
    }
}
