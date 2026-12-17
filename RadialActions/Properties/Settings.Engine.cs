using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RadialActions.Properties;

public sealed partial class Settings : ObservableObject
{
    private static readonly Lazy<Settings> _default = new(LoadAndProbeWritability);
    private Task<bool> _pendingSave = Task.FromResult(true);

    private static readonly JsonSerializerSettings _jsonSerializerSettings = new()
    {
        // Make it easier to read by a human.
        Formatting = Formatting.Indented,

        // Replace collections instead of appending to them.
        ObjectCreationHandling = ObjectCreationHandling.Replace,

        // Prevent a single error from taking down the whole file.
        Error = (_, e) =>
        {
            Log.Error(e.ErrorContext.Error, "Serializer error");
            e.ErrorContext.Handled = true;
        },
    };

    static Settings()
    {
        // Settings file path from the same directory as the executable (not working directory).
        var settingsFileName = Path.GetFileNameWithoutExtension(App.MainFileInfo.FullName) + ".settings";
        FilePath = Path.Combine(App.MainFileInfo.DirectoryName, settingsFileName);
    }

    // Private constructor to enforce singleton pattern.
    private Settings() { }

    /// <summary>
    /// The singleton instance of the local settings file.
    /// </summary>
    public static Settings Default => _default.Value;

    /// <summary>
    /// The full path to the settings file.
    /// </summary>
    public static string FilePath { get; private set; }

    /// <summary>
    /// Indicates if the settings file can be saved to.
    /// </summary>
    /// <remarks>
    /// <c>false</c> could indicate the file is in a folder that requires administrator permissions among other constraints.
    /// </remarks>
    public static bool CanBeSaved { get; private set; }

    /// <summary>
    /// Checks if the settings file exists on the disk.
    /// </summary>
    public static bool Exists => File.Exists(FilePath);

    /// <summary>
    /// Saves to the default path in JSON format.
    /// </summary>
    public Task<bool> SaveAsync() => SaveToFileAsync(FilePath);

    internal static void FlushPendingSave()
    {
        if (_default.IsValueCreated)
        {
            Default._pendingSave.GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// Saves to the given path in JSON format, keeping the previous version as a backup.
    /// </summary>
    internal Task<bool> SaveToFileAsync(string filePath)
    {
        // Capture on the UI thread so serialization never races edits to the live actions.
        var snapshot = (Settings)MemberwiseClone();
#pragma warning disable MVVMTK0034 // The generated setter would notify subscribers copied from the live settings.
        snapshot._actions = Actions == null ? null : new(Actions.Select(action => action?.SnapshotForSave()));
#pragma warning restore MVVMTK0034

        // The temporary file and backup are shared. Write snapshots in request order.
        var previous = _pendingSave;
        _pendingSave = Task.Run(async () =>
        {
            await previous.ConfigureAwait(false);
            return await snapshot.WriteSnapshotAsync(filePath).ConfigureAwait(false);
        });
        return _pendingSave;
    }

    private async Task<bool> WriteSnapshotAsync(string filePath)
    {
        string json;
        try
        {
            json = SerializeToJson();
        }
        catch (JsonException ex)
        {
            Log.Error(ex, "Failed to save settings");
            return false;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                WriteAllTextAtomically(filePath, json);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == 4 || ex is UnauthorizedAccessException)
                {
                    Log.Warning(ex, "Failed to save settings to {FilePath}", filePath);
                    return false;
                }

                await Task.Delay(250).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Writes through a temporary file and replaces the destination atomically so a crash mid-write can't truncate it.
    /// The previous version is kept next to the file as a last-known-good backup.
    /// </summary>
    private static void WriteAllTextAtomically(string filePath, string contents)
    {
        var tempFilePath = filePath + ".tmp";

        try
        {
            File.WriteAllText(tempFilePath, contents);

            if (File.Exists(filePath))
            {
                File.Replace(tempFilePath, filePath, BackupPath(filePath));
            }
            else
            {
                File.Move(tempFilePath, filePath);
            }
        }
        finally
        {
            try
            {
                File.Delete(tempFilePath);
            }
            catch
            {
                // A leftover temp file is harmless; it gets overwritten by the next save.
            }
        }
    }

    /// <summary>
    /// The path of the last-known-good backup kept alongside a settings file.
    /// </summary>
    private static string BackupPath(string filePath) => filePath + ".bak";

    public string SerializeToJson()
    {
        return JsonConvert.SerializeObject(this, _jsonSerializerSettings);
    }

    public static Settings DeserializeFromJson(string json)
    {
        var settings = new Settings();
        if (!string.IsNullOrWhiteSpace(json))
        {
            // Reject malformed documents up front so corrupt files trigger recovery;
            // the serializer's error handler would otherwise swallow syntax errors and quietly load defaults.
            JToken.Parse(json);

            JsonConvert.PopulateObject(json, settings, _jsonSerializerSettings);
        }

        settings.NormalizeAfterLoad();
        return settings;
    }

    /// <summary>
    /// Reads settings from the given path.
    /// </summary>
    private static string ReadJsonFromFile(string filePath)
    {
        using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var streamReader = new StreamReader(fileStream);
        return streamReader.ReadToEnd();
    }

    /// <summary>
    /// Loads a single settings file, treating an existing but empty file as corrupt.
    /// </summary>
    private static Settings LoadSettingsFile(string filePath)
    {
        var json = ReadJsonFromFile(filePath);

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException($"Settings file is empty: {filePath}");
        }

        return DeserializeFromJson(json);
    }

    /// <summary>
    /// Loads from the given path in JSON format, recovering from an unreadable file instead of silently resetting.
    /// </summary>
    /// <param name="canBeSaved">
    /// <c>false</c> when the file is unreadable and couldn't be copied aside, so saving would destroy it.
    /// </param>
    internal static Settings LoadFromFile(string filePath, out bool canBeSaved)
    {
        canBeSaved = true;

        if (!File.Exists(filePath))
        {
            Log.Information("No settings file; Creating new settings");
            return CreateDefault();
        }

        try
        {
            return LoadSettingsFile(filePath);
        }
        catch (Exception ex)
        {
            Log.Error(ex, $"Failed to load {filePath}");
        }

        // Keep the unreadable file for manual recovery; never save over it if that fails.
        canBeSaved = TryPreserveCorruptFile(filePath);

        var backupPath = BackupPath(filePath);
        if (File.Exists(backupPath))
        {
            try
            {
                var settings = LoadSettingsFile(backupPath);
                Log.Warning($"Restored settings from backup {backupPath}");
                return settings;
            }
            catch (Exception ex)
            {
                Log.Error(ex, $"Failed to load backup {backupPath}");
            }
        }

        Log.Information("Creating new settings");
        return CreateDefault();
    }

    private static Settings CreateDefault()
    {
        var settings = new Settings();
        settings.NormalizeAfterLoad();
        return settings;
    }

    /// <summary>
    /// Copies an unreadable settings file to a timestamped path so it can be recovered manually.
    /// </summary>
    private static bool TryPreserveCorruptFile(string filePath)
    {
        var corruptPath = $"{filePath}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}";

        try
        {
            File.Copy(filePath, corruptPath, overwrite: true);
            Log.Warning($"Preserved unreadable settings file at {corruptPath}");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, $"Failed to preserve unreadable settings file {filePath}");
            return false;
        }
    }

    /// <summary>
    /// Loads from the default path in JSON format then probes whether the file could be saved later.
    /// </summary>
    private static Settings LoadAndProbeWritability()
    {
        var settings = LoadFromFile(FilePath, out var canBeSaved);

        CanBeSaved = canBeSaved && ProbeCanWrite(FilePath);
        Log.Debug($"Settings can be saved: {CanBeSaved}");

        return settings;
    }

    /// <summary>
    /// Checks that the settings folder is writable without touching the settings file itself.
    /// </summary>
    private static bool ProbeCanWrite(string filePath)
    {
        var probePath = filePath + ".probe.tmp";

        try
        {
            File.WriteAllText(probePath, string.Empty);
            File.Delete(probePath);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Settings folder is not writable");
            return false;
        }
    }

}
