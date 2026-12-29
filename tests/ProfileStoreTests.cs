using System.IO;

namespace DualSenseUtility.Tests;

[TestClass]
public class ProfileStoreTests
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), "DualSenseUtility-" + Path.GetRandomFileName());
    string FilePath => Path.Combine(_folder, "profiles.json");
    string[] FilesInFolder => [.. Directory.GetFiles(_folder).Select(Path.GetFileName).Order()!];

    [TestInitialize] public void MakeFolder() => Directory.CreateDirectory(_folder);
    [TestCleanup] public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    ProfileStore Load() => new(FilePath);
    ProfileStore Load(string json)
    {
        File.WriteAllText(FilePath, json);
        return Load();
    }

    [TestMethod]
    public void First_run_has_one_default_profile_and_writes_nothing()
    {
        var store = new ProfileStore(Path.Combine(_folder, "not there yet", "profiles.json"));

        Assert.AreEqual(new Profile(), store.Profiles.Single());
        Assert.IsTrue(store.Untouched);
        Assert.IsNull(store.Problem);

        store.Save();
        Assert.IsEmpty(Directory.GetFileSystemEntries(_folder));

        store.Edit(store.Active with { R = 1 });
        store.Save();
        Assert.IsNull(store.Problem);
        Assert.IsTrue(File.Exists(Path.Combine(_folder, "not there yet", "profiles.json")));
    }

    [TestMethod]
    public void Everything_comes_back_after_saving()
    {
        var store = Load();
        store.Edit(new Profile
        {
            Name = "Zoë's 車 🏎", R = 255, G = 1, B = 0, PlayerLights = 0b10101, VibrationStrength = 3,
            L2 = new() { Mode = TriggerMode.Vibration, Start = 0, Strength = 8, Frequency = 60 },
            R2 = new() { Mode = TriggerMode.Click, Start = 7, End = 8, Strength = 1 },
        });
        store.Add("Second");
        store.Add("Third");
        store.Select(1);
        store.Save();

        var again = Load();
        Assert.IsNull(again.Problem);
        Assert.IsFalse(again.Untouched);
        Assert.AreEqual(1, again.ActiveIndex);
        CollectionAssert.AreEqual(store.Profiles.ToArray(), again.Profiles.ToArray());
        CollectionAssert.AreEqual(new[] { "profiles.json" }, FilesInFolder, "the temporary file is gone");

        var text = File.ReadAllText(FilePath);
        Assert.Contains("\"Mode\": \"Click\"", text);
        Assert.Contains("Zoë's 車", text);
        Assert.IsGreaterThan(20, text.Split('\n').Length, "one value per line");
    }

    [TestMethod]
    public void Confirming_the_first_profile_counts_as_a_change()
    {
        var store = new ProfileStore(FilePath);
        var changes = 0;
        store.Changed += () => changes++;
        store.Confirm();
        store.Confirm();
        store.Save();
        Assert.AreEqual((1, false, true), (changes, store.Untouched, File.Exists(FilePath)));
    }

    [TestMethod]
    public void Saving_writes_only_after_a_change()
    {
        var store = Load();
        store.Edit(store.Active with { R = 1 });
        store.Save();
        File.Delete(FilePath);

        store.Save();
        store.Edit(store.Active);
        store.Save();
        Assert.IsFalse(File.Exists(FilePath));
    }

    [TestMethod]
    public void Untouched_ends_with_the_first_real_change()
    {
        var store = Load();
        store.Select(0);
        store.Select(5);
        store.Select(-1);
        store.Remove();
        store.Edit(store.Active);
        store.Edit(store.Active with { Name = "  Default " });
        store.Edit(store.Active with { Name = " " });
        store.Save();
        Assert.IsTrue(store.Untouched);
        Assert.IsEmpty(FilesInFolder);

        store.Edit(store.Active with { PlayerLights = 1 });
        Assert.IsFalse(store.Untouched);

        var other = Load();
        other.Add("Other");
        Assert.IsFalse(other.Untouched);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("{ \"Active\": 0, \"Profiles\": [ { \"Name\": \"Half a fi")]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("{}")]
    [DataRow("""{ "Active": 0, "Profiles": [] }""")]
    [DataRow("""{ "Active": 0, "Profiles": [ null, null ] }""")]
    [DataRow("""{ "Active": 0, "Profiles": [ { "R": 300 } ] }""")]
    [DataRow("""{ "Active": 0, "Profiles": [ { "L2": { "Mode": "Banana" } } ] }""")]
    [DataRow("""{ "Active": 0, "Profiles": [ { "L2": { "Mode": 99 } } ] }""")]
    [DataRow("""{ "Active": 0, "Profiles": [ { "Name": "\uD800" } ] }""")]
    [DataRow("""{ "Active": 99999999999, "Profiles": [ {} ] }""")]
    public void A_damaged_file_is_kept_under_another_name(string json)
    {
        File.WriteAllText(FilePath, json);
        var bytes = File.ReadAllBytes(FilePath);

        var store = Load();
        Assert.AreEqual(new Profile(), store.Profiles.Single());
        Assert.IsTrue(store.Untouched);

        var kept = Directory.GetFiles(_folder).Single();
        Assert.MatchesRegex(@"^profiles\.damaged-\d{8}-\d{6}\.json$", Path.GetFileName(kept));
        Assert.Contains(kept, store.Problem!);

        store.Edit(store.Active with { R = 9 });
        store.Save();
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(kept));
        Assert.Contains(kept, store.Problem!, "the message stays until the app is closed");
        Assert.AreEqual(9, Load().Active.R);
    }

    [TestMethod]
    public void A_locked_file_is_left_alone_for_the_whole_run()
    {
        var first = Load();
        first.Edit(first.Active with { Name = "Mine" });
        first.Save();
        var bytes = File.ReadAllBytes(FilePath);

        ProfileStore store;
        using (File.Open(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) store = Load();
        Assert.Contains(FilePath, store.Problem!);
        Assert.IsTrue(store.Untouched);

        store.Edit(store.Active with { Name = "Other" });
        store.Save();
        Assert.AreEqual("Other", store.Active.Name);
        Assert.IsNotNull(store.Problem);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(FilePath));
        CollectionAssert.AreEqual(new[] { "profiles.json" }, FilesInFolder);
    }

    [TestMethod]
    public void A_damaged_file_that_can_not_be_renamed_is_left_alone()
    {
        File.WriteAllText(FilePath, "not a profile");
        ProfileStore store;
        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)) store = Load();
        Assert.Contains(FilePath, store.Problem!);

        store.Edit(store.Active with { R = 1 });
        store.Save();
        Assert.AreEqual("not a profile", File.ReadAllText(FilePath));
        CollectionAssert.AreEqual(new[] { "profiles.json" }, FilesInFolder);
    }

    [TestMethod]
    public void Not_being_allowed_to_read_the_file_is_no_first_run()
    {
        Directory.CreateDirectory(FilePath); // reading a folder as a file is refused the same way as a file without permission

        var store = Load();
        Assert.Contains(FilePath, store.Problem!);
        store.Edit(store.Active with { R = 1 });
        store.Save();
        Assert.IsTrue(Directory.Exists(FilePath));
        Assert.IsEmpty(FilesInFolder);
    }

    [TestMethod]
    public void A_failed_save_is_tried_again()
    {
        var store = Load();
        store.Edit(store.Active with { R = 1 });
        store.Save();
        store.Edit(store.Active with { R = 2 });

        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)) store.Save();
        Assert.Contains(FilePath, store.Problem!);
        Assert.AreEqual(1, Load().Active.R, "the old file is still whole");

        store.Save();
        Assert.IsNull(store.Problem);
        Assert.AreEqual(2, Load().Active.R);
    }

    [TestMethod]
    public void A_file_edited_by_hand_is_brought_within_the_limits()
    {
        var store = Load("""
            {
              "Active": 7,
              "Profiles": [
                null,
                { "Name": null, "L2": null, "PlayerLights": -1, "VibrationStrength": 0 },
                { "Name": "default", "R2": { "Mode": "Click", "Start": 9, "End": -5, "Strength": 99, "Frequency": 1000 } }
              ]
            }
            """);

        Assert.IsNull(store.Problem);
        Assert.HasCount(2, store.Profiles);
        Assert.AreEqual(1, store.ActiveIndex);
        Assert.AreEqual(new Profile { PlayerLights = 31, VibrationStrength = 1 }, store.Profiles[0]);
        Assert.AreEqual("default 2", store.Active.Name);
        Assert.AreEqual(new TriggerSetting { Mode = TriggerMode.Click, Start = 7, End = 8, Strength = 8, Frequency = 60 }, store.Active.R2);
        Assert.AreEqual(0, Load("""{ "Active": -3, "Profiles": [ {}, {} ] }""").ActiveIndex);
    }

    [TestMethod]
    public void Nulls_inside_a_profile_become_defaults_and_the_rest_is_kept()
    {
        var store = Load("""
            {
              "Active": 0,
              "Profiles": [
                { "Name": null, "R": 10, "G": 20, "B": 30, "PlayerLights": 5, "VibrationStrength": 2, "L2": null, "R2": null },
                { "Name": "Racing", "L2": null, "R2": { "Mode": "Resistance", "Start": 1 } }
              ]
            }
            """);

        Assert.IsNull(store.Problem);
        Assert.AreEqual(new Profile { Name = "Default", R = 10, G = 20, B = 30, PlayerLights = 5, VibrationStrength = 2 }, store.Profiles[0]);
        Assert.AreEqual(new Profile { Name = "Racing", R2 = new() { Mode = TriggerMode.Resistance, Start = 1 } }, store.Profiles[1]);
    }

    [TestMethod]
    public void Names_are_trimmed_short_and_unique()
    {
        var store = Load();
        store.Add("  Racing ");
        store.Add("racing");
        store.Add("Racing");
        store.Add("");
        CollectionAssert.AreEqual(new[] { "Default", "Racing", "racing 2", "Racing 3", "Racing 3 2" }, store.Profiles.Select(p => p.Name).ToArray());

        store.Edit(store.Active with { Name = "DEFAULT" });
        Assert.AreEqual("DEFAULT 2", store.Active.Name);
        store.Edit(store.Active with { Name = "default 2" });
        Assert.AreEqual("default 2", store.Active.Name, "its own old name does not count as taken");
        store.Edit(store.Active with { Name = "   " });
        Assert.AreEqual("default 2", store.Active.Name);

        store.Add(new string('x', 50));
        Assert.AreEqual(new string('x', 40), store.Active.Name);
        store.Add(new string('x', 50));
        Assert.AreEqual(new string('x', 38) + " 2", store.Active.Name);
    }

    [TestMethod]
    public void Removing_keeps_at_least_one_profile()
    {
        var store = Load();
        store.Add("B");
        store.Add("C");
        store.Select(1);

        store.Remove();
        Assert.AreEqual("C", store.Active.Name);
        store.Remove();
        Assert.AreEqual("Default", store.Active.Name);
        store.Remove();
        Assert.AreEqual("Default", store.Profiles.Single().Name);
    }

    [TestMethod]
    public void Changed_is_raised_only_when_the_active_profile_changes()
    {
        var store = Load();
        var raised = 0;
        store.Changed += () => raised++;
        void Raises(int times, Action action)
        {
            raised = 0;
            action();
            Assert.AreEqual(times, raised);
        }

        Raises(0, () => store.Edit(new Profile()));
        Raises(0, () => store.Select(0));
        Raises(0, store.Remove);
        Raises(1, () => store.Edit(store.Active with { L2 = new() { Mode = TriggerMode.Click } }));
        Raises(0, () => store.Edit(store.Active with { L2 = new() { Mode = TriggerMode.Click } }));
        Raises(1, () => store.Add("Other"));
        Raises(1, () => store.Select(0));
        Raises(0, () => store.Select(2));
        Raises(1, store.Remove);
        Raises(0, store.Save);
    }
}
