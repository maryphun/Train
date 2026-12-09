using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public static class SaveLoadVerification
{
    private const string RequestPath = "Library/SaveLoadVerification.request";
    private const string ResultPath = "Library/SaveLoadVerification-result.txt";

    // Also allows an automated Editor check: create the request file, then recompile.
    [InitializeOnLoadMethod]
    private static void RunWhenRequested()
    {
        if (!File.Exists(RequestPath))
            return;
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Tools/Save Load/Run Verification")]
    public static void Run()
    {
        if (File.Exists(RequestPath))
            File.Delete(RequestPath);
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.WriteAllText(ResultPath, "SKIPPED: Exit Play mode before running save/load verification.");
            Debug.LogWarning("Exit Play mode before running save/load verification.");
            return;
        }

        string originalDirectory = SaveLoad.SaveDirectory;
        PlayerProfileSaveData original = null;
        string testDirectory = Path.GetFullPath(Path.Combine("Library", "SaveLoadVerification", Guid.NewGuid().ToString("N")));
        try
        {
            original = PlayerProfile.CaptureSaveData();
            SaveLoad.SaveDirectory = testDirectory;
            Verify();
            string result = "PASS: round-trip, character stats, slot isolation, metadata, backups, edited JSON, missing-field defaults, "
                + "copy isolation, available bodies, education and massage options, tutorial compatibility, new-game reset, invalid slot, missing file, malformed JSON, future schema, "
                + "missing body sprite, and failed-write preservation. " + DateTime.UtcNow.ToString("O");
            File.WriteAllText(ResultPath, result);
            Debug.Log(result);
        }
        catch (Exception exception)
        {
            File.WriteAllText(ResultPath, "FAIL: " + exception);
            Debug.LogException(exception);
        }
        finally
        {
            SaveLoad.SaveDirectory = originalDirectory;
            if (original != null)
                PlayerProfile.ApplySaveData(original);
            // Only this run's freshly created directory is removed; real save slots are untouched.
            if (Directory.Exists(testDirectory))
                Directory.Delete(testDirectory, true);
        }
    }

    private static void Verify()
    {
        TokaBodyList bodies = Resources.Load<TokaBodyList>("TokaBodyList");
        Sprite testBody = PlayerProfile.TokaCurrentBody;
        if (bodies != null && bodies.spriteList != null)
            testBody = bodies.spriteList.Find(sprite => sprite != null && sprite != bodies.defaultSprite) ?? testBody;
        var profile = new PlayerProfileSaveData
        {
            CurrentDate = 7,
            CurrentClock = Clock.Night,
            Money = 1234,
            ResearchPoint = 56,
            BattlePoint = 78,
            Energy = 3,
            TokaBodySpriteName = testBody != null ? testBody.name : null,
            TokaAvailableBody = new System.Collections.Generic.List<int> { 3, 0 }
        };
        profile.TechUnlockStatus[0] = true;
        profile.IsTutorialTriggered[(int)Tutorials.MainMenu] = true;
        profile.AvailableBattlerData.Add(new AvailableBattlerRecord { BattlerID = "テスト怪人", BattlerCurrentLevel = 4 });
        PlayerProfile.ApplySaveData(profile);
        PlayerProfile.MonstrificationProgress = 11;
        PlayerProfile.Mental = 22;
        PlayerProfile.Physical = 33;
        PlayerProfile.Sexual = 44;
        Check(PlayerProfile.UnlockMassageOption("verify-massage") && !PlayerProfile.UnlockMassageOption("verify-massage")
            && !PlayerProfile.UnlockMassageOption(" "), "Massage unlocks did not reject duplicate or blank IDs.");
        string expectedProfile = Snapshot();

        // Neither capture nor apply may share mutable collections with the running profile.
        profile.AvailableBattlerData[0].BattlerCurrentLevel = 999;
        profile.TechUnlockStatus[0] = false;
        profile.IsTutorialTriggered[(int)Tutorials.MainMenu] = false;
        profile.TokaAvailableBody.Clear();
        PlayerProfileSaveData captured = PlayerProfile.CaptureSaveData();
        captured.AvailableBattlerData.Clear();
        captured.TechUnlockStatus[0] = false;
        captured.IsTutorialTriggered[(int)Tutorials.MainMenu] = false;
        captured.TokaAvailableBody.Clear();
        captured.UnlockedMassageOptionIds.Clear();
        Check(Snapshot() == expectedProfile, "Profile snapshots share mutable data.");

        Check(SaveLoad.Save(0), SaveLoad.LastError);
        Check(SaveLoad.Exists(0), "Slot 0 was not created.");
        Check(SaveLoad.TryRead(0, out SaveData saved, out string error), error);
        Check(saved.GameVersion == Application.version, "Game version was not recorded.");
        Check(saved.SchemaVersion == SaveData.CurrentSchemaVersion, "Schema version was not recorded.");
        Check(saved.PlayerProfile.Energy == 3, "Energy was not saved.");
        Check(saved.PlayerProfile.MonstrificationProgress == 11 && saved.PlayerProfile.Mental == 22
            && saved.PlayerProfile.Physical == 33 && saved.PlayerProfile.Sexual == 44,
            "Character stats were not saved to their respective fields.");
        Check(saved.PlayerProfile.IsTutorialTriggered[(int)Tutorials.MainMenu], "Tutorial flags were not saved.");
        Check(saved.PlayerProfile.UnlockedMassageOptionIds.Count == 1
            && saved.PlayerProfile.UnlockedMassageOptionIds[0] == "verify-massage", "Massage unlock ID was not saved.");
        Check(saved.PlayerProfile.TokaAvailableBody.Count == 2
            && saved.PlayerProfile.TokaAvailableBody[0] == 3 && saved.PlayerProfile.TokaAvailableBody[1] == 0,
            "Available body IDs or their order were not saved.");
        VerifyMetadata();
        Check(DateTime.TryParse(saved.SavedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime timestamp)
            && timestamp.Kind == DateTimeKind.Utc && Math.Abs((DateTime.UtcNow - timestamp).TotalMinutes) < 1,
            "Save timestamp was not recorded as current UTC.");
        int energyNotifications = 0;
        Action energyListener = () => energyNotifications++;
        PlayerProfile.EnergyChanged += energyListener;
        try
        {
            PlayerProfile.Initialization();
            CheckCharacterStats(0, 0, 0, 0, "New game retained character stats.");
            Check(!PlayerProfile.IsMassageOptionUnlocked("verify-massage"), "New game retained earned massage unlocks.");
            Check(PlayerProfile.BattlePoint == 0 && PlayerProfile.Energy == 4 && energyNotifications == 1,
                "New game retained battle points or Energy, or did not notify Energy subscribers.");
            Check(Array.TrueForAll(PlayerProfile.CaptureSaveData().IsTutorialTriggered, flag => !flag),
                "New game retained tutorial flags.");
            CheckAvailableBodies(new System.Collections.Generic.List<int> { 0, 2, 3 }, "New-game body defaults were not restored.");
            Check(SaveLoad.Load(0), SaveLoad.LastError);
            CheckCharacterStats(11, 22, 33, 44, "Character stats did not round-trip.");
            Check(PlayerProfile.IsMassageOptionUnlocked("verify-massage"), "Massage unlock did not round-trip.");
            Check(Snapshot() == expectedProfile && energyNotifications == 2,
                "Profile did not round-trip or loading did not notify Energy subscribers.");
        }
        finally
        {
            PlayerProfile.EnergyChanged -= energyListener;
        }

        PlayerProfile.Money = 2222;
        Check(SaveLoad.Save(1), SaveLoad.LastError);
        Check(SaveLoad.Load(0) && PlayerProfile.Money == 1234, "Saving slot 1 changed slot 0.");
        string slot = SaveLoad.GetSavePath(0);
        string previousJson = File.ReadAllText(slot);
        PlayerProfile.Money = 4321;
        Check(SaveLoad.Save(0), SaveLoad.LastError);
        Check(File.ReadAllText(slot + ".bak") == previousJson, "Overwrite did not preserve the previous slot.");
        PlayerProfile.Money = 9876;
        Check(SaveLoad.Save(0), SaveLoad.LastError);
        Check(JObject.Parse(File.ReadAllText(slot + ".bak"))["PlayerProfile"]["Money"].Value<int>() == 4321,
            "Second overwrite did not update the backup.");

        JObject edited = JObject.Parse(File.ReadAllText(slot));
        edited["GameVersion"] = "modded-build";
        edited["PlayerProfile"]["Money"] = -123;
        edited["PlayerProfile"]["ResearchPoint"] = 1000000;
        edited["PlayerProfile"]["Energy"] = -5;
        edited["PlayerProfile"]["Mental"] = 123;
        // Older saves still contain the retired field.
        edited["PlayerProfile"]["Technical"] = 123;
        File.WriteAllText(slot, edited.ToString());
        Check(SaveLoad.Load(0) && PlayerProfile.Money == -123 && PlayerProfile.ResearchPoint == 1000000
            && PlayerProfile.Energy == -5 && PlayerProfile.Mental == 123,
            "Hand-edited values were rejected or clamped.");
        Check(SaveLoad.Save(0), SaveLoad.LastError);
        Check(JObject.Parse(File.ReadAllText(slot))["PlayerProfile"]["Technical"] == null,
            "The retired Technical stat was written back to a new save.");

        // Simulates an older save missing fields added later.
        File.WriteAllText(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{\"Money\":42,\"TechUnlockStatus\":[true]}}");
        Check(SaveLoad.Load(0), SaveLoad.LastError);
        PlayerProfileSaveData defaults = PlayerProfile.CaptureSaveData();
        CheckCharacterStats(0, 0, 0, 0, "Older saves did not default missing character stats to zero.");
        Check(defaults.UnlockedMassageOptionIds.Count == 0, "Older saves inherited the previous profile's massage unlocks.");
        Check(defaults.Money == 42 && defaults.BattlePoint == 0 && defaults.ResearchPoint == 0
            && defaults.Energy == 0
            && defaults.IsTutorialTriggered.Length == (int)Tutorials.maxCount
            && Array.TrueForAll(defaults.IsTutorialTriggered, flag => !flag)
            && defaults.CurrentClock == Clock.Morning && defaults.AvailableBattlerData.Count == 0
            && defaults.TechUnlockStatus.Length == (int)TechType.maxCount && defaults.TechUnlockStatus[0],
            "Missing fields did not use defaults or the technology list did not expand.");
        CheckAvailableBodies(new System.Collections.Generic.List<int> { 0, 2, 3 }, "Older saves did not use default available bodies.");

        File.WriteAllText(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{\"TokaAvailableBody\":null}}");
        Check(SaveLoad.Load(0), SaveLoad.LastError);
        CheckAvailableBodies(new System.Collections.Generic.List<int> { 0, 2, 3 }, "Null available bodies did not use defaults.");
        File.WriteAllText(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{\"TokaAvailableBody\":[]}}");
        Check(SaveLoad.Load(0), SaveLoad.LastError);
        CheckAvailableBodies(new System.Collections.Generic.List<int>(), "An explicit empty available-body list was replaced.");

        VerifyTutorialCompatibility(slot);
        VerifyEducationOptions(slot);

        ExpectLoadFailure(slot, "{broken json");
        ExpectLoadFailure(slot, "{}");
        ExpectLoadFailure(slot, "{\"SchemaVersion\":999,\"PlayerProfile\":{}}");
        ExpectLoadFailure(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{\"CurrentClock\":\"UnknownClock\"}}");
        ExpectLoadFailure(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{\"AvailableBattlerData\":[null]}}");
        ExpectLoadFailure(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{\"TokaBodySpriteName\":\"missing-test-body\"}}");
        string beforeFailures = Snapshot();
        Check(!SaveLoad.Load(99) && Snapshot() == beforeFailures, "Missing slot changed the profile.");
        Check(!SaveLoad.Save(-1) && !SaveLoad.Load(-1) && Snapshot() == beforeFailures, "Invalid slot was accepted.");

        string validDirectory = SaveLoad.SaveDirectory;
        string blocker = Path.Combine(validDirectory, "not-a-directory");
        File.WriteAllText(blocker, "keep this file");
        SaveLoad.SaveDirectory = blocker;
        Check(!SaveLoad.Save(0) && File.ReadAllText(blocker) == "keep this file" && Snapshot() == beforeFailures,
            "Failed write damaged existing data.");
        SaveLoad.SaveDirectory = validDirectory;
    }

    private static void VerifyEducationOptions(string slot)
    {
        const string starters = "Anal_1,Boobs_1,Chinkobi_1,Depravity_1,Evil_1,Excretion_1,Immoral_1,Mazo_1,Mouth_1,Pussy_1,Rest,Sentouin_1,Shame_1,Vile_1";
        PlayerProfile.Initialization();
        Check(string.Join(",", PlayerProfile.CaptureSaveData().AvailableEducationOption) == starters,
            "New game did not restore the fixed 14 education options.");

        PlayerProfileSaveData profile = PlayerProfile.CaptureSaveData();
        profile.AvailableEducationOption = new System.Collections.Generic.List<string> { "Depravity_1", "Shame_1" };
        PlayerProfile.ApplySaveData(profile);
        profile.AvailableEducationOption.Clear();
        PlayerProfileSaveData captured = PlayerProfile.CaptureSaveData();
        captured.AvailableEducationOption.Clear();
        Check(string.Join(",", PlayerProfile.CaptureSaveData().AvailableEducationOption) == "Depravity_1,Shame_1",
            "Education option snapshots share a mutable list with the profile.");
        Check(SaveLoad.Save(0), SaveLoad.LastError);
        JToken names = JObject.Parse(File.ReadAllText(slot))["PlayerProfile"]["AvailableEducationOption"];
        Check(names is JArray array && array.Count == 2
            && names[0].Type == JTokenType.String && names[0].Value<string>() == "Depravity_1"
            && names[1].Value<string>() == "Shame_1", "Education options were not saved as ordered asset names.");
        PlayerProfile.Initialization();
        Check(SaveLoad.Load(0), SaveLoad.LastError);
        Check(string.Join(",", PlayerProfile.CaptureSaveData().AvailableEducationOption) == "Depravity_1,Shame_1",
            "Loading education options appended starters or changed the saved order.");

        foreach (string previousName in new[] { "Worship_1", "Depravity" })
        {
            string legacyJson = "{\"SchemaVersion\":1,\"PlayerProfile\":{\"Money\":321,\"AvailableEducationOption\":"
                + "[\"" + previousName + "\",\"Hip_1\",\"Loyal_1\",\"Multiple_1\",\"Bareness_1\"]}}";
            File.WriteAllText(slot, legacyJson);
            Check(SaveLoad.Load(0), SaveLoad.LastError);
            Check(PlayerProfile.Money == 321 && string.Join(",", PlayerProfile.CaptureSaveData().AvailableEducationOption)
                == "Depravity_1,Sentouin_1,Shame_1", "Legacy options failed to migrate without losing other profile fields.");
            Check(File.ReadAllText(slot) == legacyJson, "Loading rewrote the source save.");
            Check(SaveLoad.Save(0) && SaveLoad.Load(0), SaveLoad.LastError);
            Check(string.Join(",", PlayerProfile.CaptureSaveData().AvailableEducationOption) == "Depravity_1,Sentouin_1,Shame_1",
                "Migrated education options did not round-trip.");
        }

        foreach (string field in new[] { "", "\"AvailableEducationOption\":null", "\"AvailableEducationOption\":[]" })
        {
            File.WriteAllText(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{" + field + "}}");
            Check(SaveLoad.Load(0), SaveLoad.LastError);
            string expected = field.EndsWith("[]") ? "" : starters;
            Check(string.Join(",", PlayerProfile.CaptureSaveData().AvailableEducationOption) == expected,
                "Missing/null/empty education list compatibility failed.");
        }
        Check(SaveLoad.Save(0) && SaveLoad.Load(0), SaveLoad.LastError);
        Check(PlayerProfile.CaptureSaveData().AvailableEducationOption.Count == 0,
            "An explicitly empty education list did not round-trip.");

        foreach (string invalidNames in new[] { "[\"Bareness_1\",\"missing-test-option\"]", "[null]", "[\"\"]" })
        {
            ExpectLoadFailure(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{\"Money\":999,\"AvailableEducationOption\":"
                + invalidNames + "}}");
        }
    }

    private static void VerifyTutorialCompatibility(string slot)
    {
        // The first array simulates a save made before Battle (or later tutorials) existed.
        foreach (string flags in new[] { "[true]", "[]", "null", "[true,false,true]" })
        {
            PlayerProfile.SetTutorialTriggered(Tutorials.Battle, true);
            File.WriteAllText(slot, "{\"SchemaVersion\":1,\"PlayerProfile\":{\"IsTutorialTriggered\":" + flags + "}}");
            Check(SaveLoad.Load(0), SaveLoad.LastError);
            bool[] loaded = PlayerProfile.CaptureSaveData().IsTutorialTriggered;
            Check(loaded.Length == (int)Tutorials.maxCount, "Loaded tutorial array has the wrong length.");
            Check(PlayerProfile.GetTutorialTriggered(Tutorials.MainMenu) == flags.StartsWith("[true")
                && !PlayerProfile.GetTutorialTriggered(Tutorials.Battle),
                "Tutorial loading lost old flags or retained stale/new flags.");
        }

        PlayerProfile.SetTutorialTriggered(Tutorials.Battle, true);
        Check(PlayerProfile.GetTutorialTriggered(Tutorials.Battle), "Tutorial setter did not update the flag.");
        PlayerProfile.SetTutorialTriggered(Tutorials.Battle, false);
        Check(!PlayerProfile.GetTutorialTriggered(Tutorials.Battle), "Tutorial setter could not clear the flag.");
        foreach (Tutorials invalid in new[] { (Tutorials)(-1), Tutorials.maxCount, (Tutorials)int.MaxValue })
        {
            string before = Snapshot();
            bool getRejected = false;
            bool setRejected = false;
            try { PlayerProfile.GetTutorialTriggered(invalid); }
            catch (ArgumentOutOfRangeException) { getRejected = true; }
            try { PlayerProfile.SetTutorialTriggered(invalid, true); }
            catch (ArgumentOutOfRangeException) { setRejected = true; }
            Check(getRejected && setRejected && Snapshot() == before, "Invalid tutorial ID was accepted or changed the profile.");
        }
    }

    private static void VerifyMetadata()
    {
        string before = Snapshot();
        Check(SaveLoad.TryReadMetadata(0, out SaveSlotMetadata metadata, out string error), error);
        Check(metadata.SlotID == 0 && metadata.InGameDay == 7 && metadata.GameVersion == Application.version,
            "Preview values do not match the saved slot.");
        Check(Math.Abs((metadata.SavedAtUtc - DateTimeOffset.UtcNow).TotalMinutes) < 1
            && metadata.SavedAtLocal == metadata.SavedAtUtc, "Preview timestamp changed the saved instant.");

        string path = SaveLoad.GetSavePath(90);
        const string stamp = "2026-10-02T23:45:12.0000000Z";
        File.WriteAllText(path, "{\"SchemaVersion\":1,\"GameVersion\":\"old\",\"SavedAtUtc\":\"" + stamp
            + "\",\"PlayerProfile\":{\"CurrentDate\":31,\"TokaBodySpriteName\":\"missing-body\","
            + "\"AvailableBattlerData\":[null],\"Money\":\"not-an-integer\"}}");
        Check(SaveLoad.TryReadMetadata(90, out metadata, out error) && metadata.InGameDay == 31,
            "Preview tried to deserialize unrelated gameplay fields or resolve assets: " + error);
        Check(metadata.SavedAtUtc == new DateTimeOffset(2026, 10, 2, 23, 45, 12, TimeSpan.Zero),
            "Preview UTC parsing failed.");
        Check(metadata.SavedAtLocal == metadata.SavedAtUtc.ToLocalTime()
            && metadata.SavedAtLocal.Offset == TimeZoneInfo.Local.GetUtcOffset(metadata.SavedAtUtc),
            "Preview local time conversion failed.");
        Check(SaveLoad.Exists(90) && !SaveLoad.Exists(91) && !SaveLoad.Exists(-1), "Slot existence check failed.");
        Check(!SaveLoad.TryReadMetadata(91, out metadata, out error) && metadata == null && !string.IsNullOrEmpty(error),
            "Missing metadata slot should return an error.");
        Check(!SaveLoad.TryReadMetadata(-1, out metadata, out error), "Negative preview slot accepted.");
        foreach (string invalid in new[]
        {
            "{broken", "null", "[]", "{}",
            "{\"SchemaVersion\":999,\"PlayerProfile\":{}}",
            "{\"SchemaVersion\":1,\"PlayerProfile\":{}}",
            "{\"SchemaVersion\":1,\"SavedAtUtc\":\"invalid\",\"PlayerProfile\":{}}",
            "{\"SchemaVersion\":1,\"SavedAtUtc\":\"" + stamp + "\"}",
            "{\"SchemaVersion\":1,\"SavedAtUtc\":\"" + stamp + "\",\"PlayerProfile\":{}} trailing"
        })
        {
            File.WriteAllText(path, invalid);
            Check(SaveLoad.Exists(90), "Exists should test presence, not validity.");
            Check(!SaveLoad.TryReadMetadata(90, out metadata, out error) && metadata == null && !string.IsNullOrEmpty(error),
                "Invalid metadata accepted: " + invalid);
        }
        Check(Snapshot() == before, "Reading metadata changed the active profile.");
    }

    private static void ExpectLoadFailure(string path, string json)
    {
        string before = Snapshot();
        File.WriteAllText(path, json);
        Check(!SaveLoad.Load(0) && !string.IsNullOrEmpty(SaveLoad.LastError), "Invalid save was accepted.");
        Check(Snapshot() == before, "A failed load modified the profile.");
    }

    private static string Snapshot() => JsonConvert.SerializeObject(PlayerProfile.CaptureSaveData());

    private static void CheckCharacterStats(int monstrificationProgress, int mental, int physical, int sexual, string message)
    {
        Check(PlayerProfile.MonstrificationProgress == monstrificationProgress && PlayerProfile.Mental == mental
            && PlayerProfile.Physical == physical && PlayerProfile.Sexual == sexual, message);
    }

    private static void CheckAvailableBodies(System.Collections.Generic.List<int> expected, string message)
    {
        System.Collections.Generic.List<int> actual = PlayerProfile.CaptureSaveData().TokaAvailableBody;
        Check(actual.Count == expected.Count, message);
        for (int i = 0; i < expected.Count; i++)
            Check(actual[i] == expected[i], message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message ?? "Save/load verification failed.");
    }
}
