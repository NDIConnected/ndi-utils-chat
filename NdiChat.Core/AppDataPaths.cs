namespace NdiChat.Core;

public static class AppDataPaths
{
    private const string LegacyFolderName = "NdiChatPoc";

    public static string Root
    {
        get
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var current = Path.Combine(appData, AppInfo.AppDataFolderName);
            var legacy = Path.Combine(appData, LegacyFolderName);

            if (!Directory.Exists(current) && Directory.Exists(legacy))
            {
                try
                {
                    Directory.Move(legacy, current);
                }
                catch
                {
                    // Fall back to the new folder; settings will start fresh.
                }
            }

            return current;
        }
    }
}
