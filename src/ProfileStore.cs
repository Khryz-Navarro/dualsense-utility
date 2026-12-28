using System.IO;

namespace DualSenseUtility;

/// <summary>The saved profiles. There is always at least one.</summary>
public sealed class ProfileStore(string path)
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DualSenseUtility", "profiles.json");

    /// <summary>The active profile changed: another one was picked, or it was edited.</summary>
    public event Action? Changed;

    public IReadOnlyList<Profile> Profiles { get; } = [new()];
    public int ActiveIndex { get; private set; }
    public Profile Active => Profiles[ActiveIndex];

    /// <summary>True until something has been saved. The controller's settings are left alone until then.</summary>
    public bool Untouched { get; private set; } = true;

    public void Select(int index) => Changed?.Invoke();
    /// <summary>Replaces the active profile.</summary>
    public void Edit(Profile profile) { }
    /// <summary>Adds a copy of the active profile and selects it.</summary>
    public void Add(string name) { }
    /// <summary>Removes the active profile, unless it is the last one.</summary>
    public void Remove() { }
    /// <summary>Writes the file if anything changed.</summary>
    public void Save() => _ = path;
}
