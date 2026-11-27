using EskizShot.Core.Settings;

namespace EskizShot.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "EskizShotTests", Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "sub", "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Load_missing_file_creates_defaults()
    {
        var store = new SettingsStore(FilePath);

        var result = store.Load();

        Assert.Equal(SettingsLoadStatus.CreatedDefaults, result.Status);
        Assert.Equal(new AppSettings(), result.Settings);
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void Save_then_load_round_trips()
    {
        var store = new SettingsStore(FilePath);
        var settings = new AppSettings { Hotkey = "Ctrl+Alt+Q" };

        store.Save(settings);
        var result = store.Load();

        Assert.Equal(SettingsLoadStatus.Loaded, result.Status);
        Assert.Equal(settings, result.Settings);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Saved_json_uses_camel_case()
    {
        var store = new SettingsStore(FilePath);
        store.Save(new AppSettings());

        var json = File.ReadAllText(FilePath);

        Assert.Contains("\"version\": 1", json);
        Assert.Contains("\"hotkey\": \"Ctrl+Shift+W\"", json);
    }

    [Fact]
    public void Load_tolerates_comments_trailing_commas_and_missing_fields()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """
            {
              // user comment
              "hotkey": "Ctrl+Alt+E",
            }
            """);

        var result = new SettingsStore(FilePath).Load();

        Assert.Equal(SettingsLoadStatus.Loaded, result.Status);
        Assert.Equal("Ctrl+Alt+E", result.Settings.Hotkey);
        Assert.Equal(AppSettings.CurrentVersion, result.Settings.Version);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("{ \"hotkey\": 5 }")]
    public void Load_corrupt_file_backs_it_up_and_uses_defaults(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        var store = new SettingsStore(FilePath);

        var result = store.Load();

        Assert.Equal(SettingsLoadStatus.RecoveredFromCorrupt, result.Status);
        Assert.Equal(new AppSettings(), result.Settings);
        Assert.Equal(content, File.ReadAllText(store.BackupPath));
        Assert.Equal(SettingsLoadStatus.Loaded, store.Load().Status);
    }

    [Fact]
    public void BackupPath_is_next_to_settings_file()
    {
        var store = new SettingsStore(FilePath);
        Assert.Equal(Path.Combine(_dir, "sub", "settings.bad.json"), store.BackupPath);
    }
}
