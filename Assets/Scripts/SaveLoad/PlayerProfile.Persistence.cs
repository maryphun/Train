using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static partial class PlayerProfile
{
    /// <summary>Creates an independent snapshot for saving or inspecting the profile.</summary>
    public static PlayerProfileSaveData CaptureSaveData()
    {
        Sprite body = TokaCurrentBody;
        string bodyName = body != null ? body.name : null;
        if (body != null && ResolveBodySprite(bodyName) != body)
            throw new InvalidDataException("The current body sprite must be registered in Resources/TokaBodyList.");

        return new PlayerProfileSaveData
        {
            CurrentDate = currentDate,
            CurrentClock = currentClock,
            TechUnlockStatus = (bool[])techUnlockStatus.Clone(),
            IsTutorialTriggered = (bool[])isTutorialTriggered.Clone(),
            Money = money,
            ResearchPoint = researchPoint,
            BattlePoint = battlePoint,
            Energy = energy,
            MonstrificationProgress = MonstrificationProgress,
            Mental = Mental,
            Physical = Physical,
            Sexual = Sexual,
            TokaBodySpriteName = bodyName,
            TokaAvailableBody = new List<int>(tokaAvailableBody),
            AvailableEducationOption = CaptureEducationOptionNames(),
            UnlockedMassageOptionIds = new List<string>(unlockedMassageOptionIds),
            AvailableBattlerData = CopyBattlers(AvailableBattlerData)
        };
    }

    /// <summary>Resolves and prepares all values before replacing the current profile.</summary>
    public static void ApplySaveData(PlayerProfileSaveData data)
    {
        if (data == null)
            throw new InvalidDataException("The save file has no PlayerProfile data.");
        if (!Enum.IsDefined(typeof(Clock), data.CurrentClock))
            throw new InvalidDataException($"Unknown clock value: {data.CurrentClock}.");

        Sprite body = ResolveBodySprite(data.TokaBodySpriteName);
        var technologies = new bool[(int)TechType.maxCount];
        if (data.TechUnlockStatus != null)
            Array.Copy(data.TechUnlockStatus, technologies, Math.Min(data.TechUnlockStatus.Length, technologies.Length));
        // Older saves can have no flags or fewer entries; new tutorials remain false.
        var tutorials = new bool[(int)Tutorials.maxCount];
        if (data.IsTutorialTriggered != null)
            Array.Copy(data.IsTutorialTriggered, tutorials, Math.Min(data.IsTutorialTriggered.Length, tutorials.Length));
        List<AvailableBattlerRecord> battlers = CopyBattlers(data.AvailableBattlerData);
        List<int> availableBodies = data.TokaAvailableBody != null
            ? new List<int>(data.TokaAvailableBody)
            : CreateDefaultAvailableBodies();
        List<EducateOptionData> educationOptions = ResolveEducationOptions(data.AvailableEducationOption);
        List<string> massageUnlocks = data.UnlockedMassageOptionIds == null
            ? new List<string>()
            : new List<string>(data.UnlockedMassageOptionIds);

        // No gameplay limits are applied: edited resources and levels are preserved.
        // Restoring a snapshot does not generate live stat change notices.
        monstrificationProgress = data.MonstrificationProgress;
        mental = data.Mental;
        physical = data.Physical;
        sexual = data.Sexual;
        unlockedMassageOptionIds = massageUnlocks;

        // Use the public setters so UI subscribers see values restored from a save.
        CurrentDate = data.CurrentDate;
        CurrentClock = data.CurrentClock;
        techUnlockStatus = technologies;
        isTutorialTriggered = tutorials;
        Money = data.Money;
        ResearchPoint = data.ResearchPoint;
        BattlePoint = data.BattlePoint;
        Energy = data.Energy;
        tokaAvailableBody = availableBodies;
        availableEducationOption = educationOptions;
        AvailableBattlerData.Clear();
        AvailableBattlerData.AddRange(battlers);
        TokaCurrentBody = body;
        CharacterStatsUpdated?.Invoke();
        MassageOptionsChanged?.Invoke();
    }

    private static List<string> CaptureEducationOptionNames()
    {
        var names = new List<string>();
        foreach (EducateOptionData option in availableEducationOption)
        {
            if (option == null)
                throw new InvalidDataException("AvailableEducationOption contains a null asset.");
            if (ResolveEducationOption(option.name) != option)
                throw new InvalidDataException($"Education option '{option.name}' must be the asset in Resources/EducateOptionData with that name.");
            names.Add(option.name);
        }
        return names;
    }

    private static List<EducateOptionData> ResolveEducationOptions(List<string> names)
    {
        var options = new List<EducateOptionData>();
        foreach (string name in names ?? CreateDefaultAvailableEducateOptionNames())
        {
            // Only these known retired entries are skipped. Other missing assets still fail validation.
            switch (name)
            {
                case "Worship_1":
                case "Depravity":
                    options.Add(ResolveEducationOption("Depravity_1"));
                    break;
                case "Bareness_1":
                    options.Add(ResolveEducationOption("Shame_1"));
                    break;
                case "Loyal_1":
                    options.Add(ResolveEducationOption("Sentouin_1"));
                    break;
                case "Hip_1":
                case "Multiple_1":
                    break;
                default:
                    options.Add(ResolveEducationOption(name));
                    break;
            }
        }
        return options;
    }

    private static EducateOptionData ResolveEducationOption(string optionName)
    {
        if (string.IsNullOrWhiteSpace(optionName))
            throw new InvalidDataException("AvailableEducationOption contains an empty asset name.");
        EducateOptionData option = Resources.Load<EducateOptionData>("EducateOptionData/" + optionName);
        if (option == null || option.name != optionName)
            throw new InvalidDataException($"Education option '{optionName}' is missing from Resources/EducateOptionData.");
        return option;
    }

    private static List<AvailableBattlerRecord> CopyBattlers(List<AvailableBattlerRecord> source)
    {
        var copy = new List<AvailableBattlerRecord>();
        if (source == null)
            return copy;

        foreach (AvailableBattlerRecord battler in source)
        {
            if (battler == null)
                throw new InvalidDataException("AvailableBattlerData contains a null record.");
            copy.Add(new AvailableBattlerRecord
            {
                BattlerID = battler.BattlerID,
                BattlerCurrentLevel = battler.BattlerCurrentLevel
            });
        }
        return copy;
    }

    private static Sprite ResolveBodySprite(string spriteName)
    {
        EnsureTokaBodyList();
        if (string.IsNullOrEmpty(spriteName))
            return tokabodylist != null ? tokabodylist.defaultSprite : null;

        Sprite match = null;
        if (tokabodylist != null)
        {
            if (tokabodylist.defaultSprite != null && tokabodylist.defaultSprite.name == spriteName)
                match = tokabodylist.defaultSprite;

            if (tokabodylist.spriteList != null)
            {
                foreach (Sprite sprite in tokabodylist.spriteList)
                {
                    if (sprite == null || sprite.name != spriteName)
                        continue;
                    if (match != null && match != sprite)
                        throw new InvalidDataException($"More than one body sprite is named '{spriteName}'. Give each body sprite a unique name.");
                    match = sprite;
                }
            }
        }

        if (match == null)
            throw new InvalidDataException($"Body sprite '{spriteName}' is missing from Resources/TokaBodyList.");
        return match;
    }
}
