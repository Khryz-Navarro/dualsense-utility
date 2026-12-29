using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DualSenseUtility;

/// <summary>The saved profiles. There is always at least one.</summary>
public sealed class ProfileStore
{
    const int NameLength = 40;

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keeps names such as "Zoë's" readable in the file
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    sealed record SavedFile(int Active, IReadOnlyList<Profile?>? Profiles);

    readonly string _path;
    readonly List<Profile> _profiles = [];
    readonly bool _memoryOnly;
    readonly string? _loadProblem;
    string? _saveProblem;
    bool _unsaved;

    public ProfileStore(string path)
    {
        _path = path;
        try
        {
            var json = File.ReadAllText(path);
            try { Load(json); }
            catch (JsonException)
            {
                var old = Path.ChangeExtension(path, $"damaged-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.json");
                File.Move(path, old);
                _loadProblem = $"Your saved profiles could not be read, so you are starting with a new one; the old file is kept as {old}.";
            }
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { } // the first run
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _memoryOnly = true;
            _loadProblem = $"Your saved profiles could not be opened, so changes last only until you close this app. Close any program that uses {path}, then start this app again.";
        }
        if (_profiles.Count == 0) _profiles.Add(new());
    }

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DualSenseUtility", "profiles.json");

    /// <summary>The active profile changed: another one was picked, or it was edited.</summary>
    public event Action? Changed;

    public IReadOnlyList<Profile> Profiles => _profiles;
    public int ActiveIndex { get; private set; }
    public Profile Active => _profiles[ActiveIndex];

    /// <summary>True on a first run, until something really changes. The controller's settings are left alone until then.</summary>
    public bool Untouched { get; private set; } = true;

    /// <summary>What went wrong with the file, to show to the user, or null.</summary>
    public string? Problem => _saveProblem ?? _loadProblem;

    public void Select(int index)
    {
        if (index == ActiveIndex || index < 0 || index >= _profiles.Count) return;
        ActiveIndex = index;
        OnChanged();
    }

    /// <summary>Replaces the active profile.</summary>
    public void Edit(Profile profile)
    {
        profile = Clean(profile) with { Name = GoodName(profile.Name, Active.Name, ActiveIndex) };
        if (profile == Active) return;
        _profiles[ActiveIndex] = profile;
        OnChanged();
    }

    /// <summary>The user wants the active profile as it is, even on a first run, when nothing was changed yet.</summary>
    public void Confirm()
    {
        if (Untouched) OnChanged();
    }

    /// <summary>Adds a copy of the active profile and selects it.</summary>
    public void Add(string name)
    {
        _profiles.Add(Active with { Name = GoodName(name, Active.Name) });
        ActiveIndex = _profiles.Count - 1;
        OnChanged();
    }

    /// <summary>Removes the active profile, unless it is the last one.</summary>
    public void Remove()
    {
        if (_profiles.Count == 1) return;
        _profiles.RemoveAt(ActiveIndex);
        ActiveIndex = Math.Min(ActiveIndex, _profiles.Count - 1);
        OnChanged();
    }

    /// <summary>Writes the file if anything changed.</summary>
    public void Save()
    {
        if (!_unsaved || _memoryOnly) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temporary = _path + ".tmp";
            using (var file = File.Create(temporary))
            {
                JsonSerializer.Serialize(file, new SavedFile(ActiveIndex, _profiles), Json);
                file.Flush(flushToDisk: true); // or a power cut right after the move could leave an empty file
            }
            File.Move(temporary, _path, overwrite: true);
            _unsaved = false;
            _saveProblem = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _saveProblem = $"Your last changes are not saved, because Windows did not allow writing to {_path}. Check that no other program uses it and that the disk is not full, then change something to try again.";
        }
    }

    void OnChanged()
    {
        Untouched = false;
        _unsaved = true;
        Changed?.Invoke();
    }

    void Load(string json)
    {
        var file = JsonSerializer.Deserialize<SavedFile>(json, Json);
        foreach (var profile in file?.Profiles ?? [])
            if (profile != null) _profiles.Add(Clean(profile) with { Name = GoodName(profile.Name, new Profile().Name) });
        if (_profiles.Count == 0) throw new JsonException("There is no profile in the file.");
        ActiveIndex = Math.Clamp(file!.Active, 0, _profiles.Count - 1);
        Untouched = false;
    }

    /// <summary>The file can be edited by hand, so every number is brought within the limits in Contracts.cs.</summary>
    static Profile Clean(Profile profile) => profile with
    {
        PlayerLights = profile.PlayerLights & 0b11111,
        VibrationStrength = Math.Clamp(profile.VibrationStrength, 1, 8),
        L2 = Clean(profile.L2 ?? new()),
        R2 = Clean(profile.R2 ?? new()),
    };

    static TriggerSetting Clean(TriggerSetting trigger)
    {
        var click = trigger.Mode == TriggerMode.Click;
        var start = Math.Clamp(trigger.Start, click ? 2 : 0, click ? 7 : 9);
        return trigger with
        {
            Start = start,
            End = click ? Math.Clamp(trigger.End, start + 1, 8) : trigger.End,
            Strength = Math.Clamp(trigger.Strength, 1, 8),
            Frequency = Math.Clamp(trigger.Frequency, 5, 60),
        };
    }

    /// <summary>Trimmed, not too long, never empty, and numbered if another profile already has it.</summary>
    string GoodName(string? name, string fallback, int self = -1)
    {
        name = Fit(string.IsNullOrWhiteSpace(name) ? fallback : name.Trim(), "");
        var good = name;
        for (var number = 2; _profiles.Where((_, i) => i != self).Any(p => p.Name.Equals(good, StringComparison.OrdinalIgnoreCase)); number++)
            good = Fit(name, $" {number}");
        return good;

        static string Fit(string name, string ending) => name[..Math.Min(name.Length, NameLength - ending.Length)].TrimEnd() + ending;
    }
}
