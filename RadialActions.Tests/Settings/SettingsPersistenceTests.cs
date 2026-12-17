using RadialActions.Properties;

namespace RadialActions.Tests;

public class SettingsPersistenceTests : IDisposable
{
    private readonly string _directory;
    private readonly string _filePath;

    public SettingsPersistenceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "RadialActionsTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _filePath = Path.Combine(_directory, "Test.settings");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch
        {
            // Leftover temp directories are harmless.
        }
    }

    private static Settings CreateSettings(string hotkey)
    {
        var settings = Settings.DeserializeFromJson("{}");
        settings.ActivationHotkey = hotkey;
        return settings;
    }

    private string BackupPath => _filePath + ".bak";

    private string[] CorruptCopies => Directory.GetFiles(_directory, "*.corrupt-*");

    [Fact]
    public async Task SaveToFile_KeepsPreviousVersionAsBackup()
    {
        Assert.True(await CreateSettings("Ctrl+1").SaveToFileAsync(_filePath));
        Assert.True(await CreateSettings("Ctrl+2").SaveToFileAsync(_filePath));

        var current = Settings.LoadFromFile(_filePath, out var canBeSaved);
        Assert.True(canBeSaved);
        Assert.Equal("Ctrl+2", current.ActivationHotkey);

        var backup = Settings.DeserializeFromJson(File.ReadAllText(BackupPath));
        Assert.Equal("Ctrl+1", backup.ActivationHotkey);

        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public async Task QueuedSavesCaptureEditsAndPreserveOrder()
    {
        var settings = CreateSettings("Ctrl+1");
        settings.Actions[0].Name = "First";
        var first = settings.SaveToFileAsync(_filePath);
        settings.Actions[0].Name = "Second";
        settings.ActivationHotkey = "Ctrl+2";
        var second = settings.SaveToFileAsync(_filePath);
        settings.Actions.Clear();

        Assert.True(await second);
        Assert.True(await first);
        var current = Settings.DeserializeFromJson(File.ReadAllText(_filePath));
        var previous = Settings.DeserializeFromJson(File.ReadAllText(BackupPath));
        Assert.Equal("Second", current.Actions[0].Name);
        Assert.Equal("Ctrl+2", current.ActivationHotkey);
        Assert.Equal("First", previous.Actions[0].Name);
        Assert.Equal("Ctrl+1", previous.ActivationHotkey);
    }

    [Fact]
    public async Task FailedSaveDoesNotPreventTheNextWrite()
    {
        var settings = CreateSettings("Ctrl+1");
        Directory.CreateDirectory(_filePath + ".tmp");
        Assert.False(await settings.SaveToFileAsync(_filePath));
        Directory.Delete(_filePath + ".tmp");

        Assert.True(await settings.SaveToFileAsync(_filePath));
        Assert.True(File.Exists(_filePath));
    }

    [Fact]
    public void LoadFromFile_MissingFile_ReturnsDefaults()
    {
        var settings = Settings.LoadFromFile(_filePath, out var canBeSaved);

        Assert.True(canBeSaved);
        Assert.Equal(Settings.DefaultActivationHotkey, settings.ActivationHotkey);
        Assert.Empty(CorruptCopies);
    }

    [Fact]
    public async Task LoadFromFile_EmptyFile_RestoresFromBackup()
    {
        File.WriteAllText(_filePath, string.Empty);
        Assert.True(await CreateSettings("Ctrl+9").SaveToFileAsync(BackupPath));
        File.Delete(BackupPath + ".bak");

        var settings = Settings.LoadFromFile(_filePath, out var canBeSaved);

        Assert.True(canBeSaved);
        Assert.Equal("Ctrl+9", settings.ActivationHotkey);
        Assert.Single(CorruptCopies);
    }

    [Fact]
    public async Task LoadFromFile_CorruptFile_RestoresFromBackup()
    {
        const string garbage = "!!!not json!!!";
        File.WriteAllText(_filePath, garbage);
        Assert.True(await CreateSettings("Ctrl+9").SaveToFileAsync(BackupPath));
        File.Delete(BackupPath + ".bak");

        var settings = Settings.LoadFromFile(_filePath, out var canBeSaved);

        Assert.True(canBeSaved);
        Assert.Equal("Ctrl+9", settings.ActivationHotkey);
        Assert.Equal(garbage, File.ReadAllText(Assert.Single(CorruptCopies)));
        Assert.Equal(garbage, File.ReadAllText(_filePath));
    }

    [Fact]
    public void LoadFromFile_CorruptFile_WithoutBackup_ReturnsDefaults()
    {
        File.WriteAllText(_filePath, "{\"ActivationHotkey\":");

        var settings = Settings.LoadFromFile(_filePath, out var canBeSaved);

        Assert.True(canBeSaved);
        Assert.Equal(Settings.DefaultActivationHotkey, settings.ActivationHotkey);
        Assert.Single(CorruptCopies);
    }

    [Fact]
    public void LoadFromFile_UnreadableFile_DisablesSaving()
    {
        File.WriteAllText(_filePath, "{}");
        using var exclusiveLock = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.None);

        var settings = Settings.LoadFromFile(_filePath, out var canBeSaved);

        Assert.False(canBeSaved);
        Assert.Equal(Settings.DefaultActivationHotkey, settings.ActivationHotkey);
        Assert.Empty(CorruptCopies);
    }
}
