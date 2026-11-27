using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EskizShot.Core.Settings;

public enum SettingsLoadStatus
{
    /// <summary>File existed and was read.</summary>
    Loaded,

    /// <summary>File did not exist; defaults were written.</summary>
    CreatedDefaults,

    /// <summary>File was unreadable; it was moved to the backup path and defaults were written.</summary>
    RecoveredFromCorrupt,
}

public sealed record SettingsLoadResult(AppSettings Settings, SettingsLoadStatus Status);

/// <summary>Loads and saves <see cref="AppSettings"/> as JSON. Writes are atomic (temp file + replace).</summary>
public sealed class SettingsStore(string filePath)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        // The file is hand-edited by the user and never embedded in HTML: keep '+' etc. readable.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string FilePath { get; } = filePath;

    public string BackupPath => Path.ChangeExtension(FilePath, ".bad.json");

    public SettingsLoadResult Load()
    {
        if (!File.Exists(FilePath))
        {
            var defaults = new AppSettings();
            Save(defaults);
            return new SettingsLoadResult(defaults, SettingsLoadStatus.CreatedDefaults);
        }

        try
        {
            var json = File.ReadAllText(FilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions)
                ?? throw new JsonException("Settings file contains null.");
            return new SettingsLoadResult(settings, SettingsLoadStatus.Loaded);
        }
        catch (JsonException)
        {
            File.Copy(FilePath, BackupPath, overwrite: true);
            var defaults = new AppSettings();
            Save(defaults);
            return new SettingsLoadResult(defaults, SettingsLoadStatus.RecoveredFromCorrupt);
        }
    }

    public void Save(AppSettings settings)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(FilePath));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(tempPath, FilePath, overwrite: true);
    }
}
