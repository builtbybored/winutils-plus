using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinUtilsPlus.Core;

public enum ThemeChoice
{
    System,
    Light,
    Dark,
}

public enum SaveChoice
{
    Original,
    Folder,
    Ask,
}

/// <summary>What the person chose in Settings. The values here are the defaults.</summary>
public sealed record AppSettings
{
    public ThemeChoice Theme { get; init; }

    public SaveChoice SaveTo { get; init; }

    /// <summary>Used when <see cref="SaveTo"/> is <see cref="SaveChoice.Folder"/>.</summary>
    public string? SaveFolder { get; init; }

    public bool GroupResults { get; init; } = true;

    public bool OpenWhenDone { get; init; } = true;

    public bool ShowInRightClickMenu { get; init; } = true;
}

/// <summary>Keeps the settings in a small file on this PC.</summary>
public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    /// <summary>Returns the defaults when there is no file yet or it can't be read.</summary>
    public AppSettings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new AppSettings();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Options));
        File.Move(temporary, path, overwrite: true);
    }
}
