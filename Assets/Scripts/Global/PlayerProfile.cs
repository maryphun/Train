using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public sealed class AvailableBattlerRecord
{
    public string BattlerID;
    public int BattlerCurrentLevel;
}

public static partial class PlayerProfile
{
    public const int DailyMaxEnergy = 4;

    public static event System.Action<int> BattlePointChanged;
    public static event System.Action MoneyChanged;
    public static event System.Action ResearchPointChanged;
    public static event System.Action EnergyChanged;
    public static event System.Action DateChanged;
    public static event System.Action ClockChanged;
    public static event System.Action TokaBodyChanged;
    public static event System.Action MassageOptionsChanged;
    public static event System.Action<string, long> CharacterStatChanged;
    /// <summary>Refreshes totals after a live stat change, profile load, or new game.</summary>
    public static event System.Action CharacterStatsUpdated;

    // Data that need to be saved
    static int currentDate;
    static Clock currentClock;
    static bool[] techUnlockStatus = new bool[(int)TechType.maxCount];
    static int money;
    static int researchPoint;
    static int battlePoint;
    static int energy;
    static int monstrificationProgress;
    static int mental;
    static int physical;
    static int sexual;
    static Sprite tokaCurrentBody;
    static List<int> tokaAvailableBody = new List<int>();
    static List<EducateOptionData> availableEducationOption = new List<EducateOptionData>();
    static List<string> unlockedMassageOptionIds = new List<string>();
    static public List<AvailableBattlerRecord> AvailableBattlerData { get; } = new List<AvailableBattlerRecord>();
    static bool[] isTutorialTriggered = new bool[(int)Tutorials.maxCount];

    static TokaBodyList tokabodylist;

    public static IReadOnlyList<int> TokaAvailableBody => tokaAvailableBody;

    public static bool IsMassageOptionUnlocked(string optionId) => unlockedMassageOptionIds.Contains(optionId);

    public static bool UnlockMassageOption(string optionId)
    {
        if (string.IsNullOrWhiteSpace(optionId) || IsMassageOptionUnlocked(optionId))
            return false;

        unlockedMassageOptionIds.Add(optionId);
        MassageOptionsChanged?.Invoke();
        return true;
    }

    /// <summary>Checks ownership in the current profile, independently of energy or time of day.</summary>
    public static bool HasAvailableEducateOption(EducateOptionData option)
    {
        return option != null && availableEducationOption.Contains(option);
    }

    public static bool GetTutorialTriggered(Tutorials tutorial)
    {
        return isTutorialTriggered[GetTutorialIndex(tutorial)];
    }

    public static void SetTutorialTriggered(Tutorials tutorial, bool triggered)
    {
        isTutorialTriggered[GetTutorialIndex(tutorial)] = triggered;
    }

    private static int GetTutorialIndex(Tutorials tutorial)
    {
        int index = (int)tutorial;
        if (index < 0 || index >= (int)Tutorials.maxCount
            || !System.Enum.IsDefined(typeof(Tutorials), tutorial))
            throw new System.ArgumentOutOfRangeException(nameof(tutorial), tutorial, "Unknown tutorial value.");
        return index;
    }

    static public int CurrentDate
    {
        get => currentDate;
        set
        {
            if (currentDate == value)
                return;

            currentDate = value;
            DateChanged?.Invoke();
        }
    }

    static public Clock CurrentClock
    {
        get => currentClock;
        set
        {
            if (!System.Enum.IsDefined(typeof(Clock), value))
                throw new System.ArgumentOutOfRangeException(nameof(value), value, "Unknown clock value.");
            currentClock = value;

            ClockChanged?.Invoke();
        }
    }

    static public int Money
    {
        get => money;
        set
        {
            if (money == value)
                return;

            money = value;
            MoneyChanged?.Invoke();
        }
    }

    static public int ResearchPoint
    {
        get => researchPoint;
        set
        {
            if (researchPoint == value)
                return;

            researchPoint = value;
            ResearchPointChanged?.Invoke();
        }
    }

    static public int Energy
    {
        get => energy;
        set
        {
            if (energy == value)
                return;

            energy = value;
            EnergyChanged?.Invoke();
        }
    }

    static public int BattlePoint
    {
        get => battlePoint;
        set
        {
            if (battlePoint == value)
                return;

            battlePoint = value;
            BattlePointChanged?.Invoke(battlePoint);
        }
    }

    public static int MonstrificationProgress
    {
        get => monstrificationProgress;
        set => SetCharacterStat(ref monstrificationProgress, value, "Common.MonstrificationProgress");
    }

    public static int Mental
    {
        get => mental;
        set => SetCharacterStat(ref mental, value, "Common.Mental");
    }

    public static int Physical
    {
        get => physical;
        set => SetCharacterStat(ref physical, value, "Common.Physical");
    }

    public static int Sexual
    {
        get => sexual;
        set => SetCharacterStat(ref sexual, value, "Common.Sexual");
    }

    private static void SetCharacterStat(ref int stat, int value, string labelId)
    {
        long delta = (long)value - stat;
        if (delta == 0)
            return;

        stat = value;
        CharacterStatChanged?.Invoke(labelId, delta);
        CharacterStatsUpdated?.Invoke();
    }

    static public Sprite TokaCurrentBody
    {
        get
        {
            EnsureTokaBodyList();

            if (tokaCurrentBody == null && tokabodylist != null)
            {
                tokaCurrentBody = tokabodylist.defaultSprite;
            }

            return tokaCurrentBody;
        }
        set
        {
            if (tokaCurrentBody == value)
                return;
            tokaCurrentBody = value;
            TokaBodyChanged?.Invoke();
        }
    }


    // Data that don't need to be saved

    static public void Initialization()
    {
        EnsureTokaBodyList();

        currentDate = 1;
        currentClock = Clock.Evening;
        System.Array.Fill(techUnlockStatus, false); // set all tech unlock status into false
        money = 10000;
        researchPoint = 0;
        monstrificationProgress = 0;
        mental = 0;
        physical = 0;
        sexual = 0;
        unlockedMassageOptionIds.Clear();
        BattlePoint = 0;
        Energy = DailyMaxEnergy;
        AvailableBattlerData.Clear();
        isTutorialTriggered = new bool[(int)Tutorials.maxCount];
        tokaAvailableBody = CreateDefaultAvailableBodies();
        TokaCurrentBody = tokabodylist != null ? tokabodylist.defaultSprite : null;
        availableEducationOption = CreateDefaultAvailableEducateOption();
        CharacterStatsUpdated?.Invoke();
        MassageOptionsChanged?.Invoke();
    }

    // Shared by new-game initialization and saves that predate available-body tracking.
    internal static List<int> CreateDefaultAvailableBodies() => new List<int> { 0, 2, 3 };

    static void EnsureTokaBodyList()
    {
        if (tokabodylist == null)
        {
            tokabodylist = Resources.Load<TokaBodyList>("TokaBodyList");
        }
    }

    internal static List<EducateOptionData> CreateDefaultAvailableEducateOption()
        => ResolveEducationOptions(CreateDefaultAvailableEducateOptionNames());

    // Fixed starter set. New assets are not automatically unlocked.
    // These names are also stored in saves; keep the corresponding asset names stable.
    internal static List<string> CreateDefaultAvailableEducateOptionNames() => new List<string>
    {
        "Anal_1",
        "Boobs_1",
        "Chinkobi_1",
        "Depravity_1",
        "Evil_1",
        "Excretion_1",
        "Immoral_1",
        "Mazo_1",
        "Mouth_1",
        "Pussy_1",
        "Rest",
        "Sentouin_1",
        "Shame_1",
        "Vile_1"
    };
}
