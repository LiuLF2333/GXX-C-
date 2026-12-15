namespace GameOfGeeM2.CSharp.Launcher.RecoveredSlices;

/// <summary>Pure settings rules shared by the launcher forms.</summary>
public static class LauncherSettingsPolicy
{
    public const int DefaultScreenIndex = 1;
    public const int DefaultVersionIndex = 3;
    public const int DefaultPort = 7000;
    public const int DefaultMaxClient = 3;

    public static int ClampIndex(int value, int itemCount, int fallback)
    {
        if (itemCount <= 0) throw new ArgumentOutOfRangeException(nameof(itemCount));
        return value >= 0 && value < itemCount ? value : fallback;
    }

    public static int ParsePort(string? text, int fallback = DefaultPort) =>
        int.TryParse(text, out var value) ? value : fallback;

    public static int ValidatePort(string? text, int fallback = DefaultPort)
    {
        var port = ParsePort(text, fallback);
        return port is > 0 and <= ushort.MaxValue ? port : throw new ArgumentOutOfRangeException(nameof(text));
    }

    public static int ClampMaxClient(string? text, int fallback = DefaultMaxClient)
    {
        var value = int.TryParse(text, out var parsed) ? parsed : fallback;
        return Math.Clamp(value, 1, 30);
    }

    public static (ushort Width, ushort Height) ParseScreen(string? text)
    {
        if (text is not null)
        {
            var parts = text.Split('x');
            if (parts.Length == 2 && ushort.TryParse(parts[0], out var width) && ushort.TryParse(parts[1], out var height))
                return (width, height);
        }
        return (1024, 768);
    }

    public static string GetClientDirectory(string? clientPath, string applicationDirectory)
    {
        var directory = Path.GetDirectoryName((clientPath ?? string.Empty).Trim());
        return string.IsNullOrEmpty(directory) ? applicationDirectory : directory;
    }
}
