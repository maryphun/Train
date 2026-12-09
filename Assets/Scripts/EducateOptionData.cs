using UnityEngine;

[CreateAssetMenu(fileName = "EducateOptionData", menuName = "Scriptable Objects/EducateOptionData")]
public class EducateOptionData : ScriptableObject
{
    [Min(0)] public int energyCost;

    public Sprite icon;
    public Sprite image;

    [Tooltip("Localization key for the option name.")]
    public string nameID;

    [Tooltip("Localization key for the option description.")]
    public string descriptionID;

    public string dialogueID;

    [Header("Profile changes per use")]
    [Tooltip("Positive values add, negative values subtract, and zero leaves the value alone.")]
    public ProfileChanges effects;

    [System.Serializable]
    public struct ProfileChanges
    {
        [Header("Character stats")]
        public int monstrificationProgress;
        public int mental;
        public int physical;
        public int sexual;

        [Header("Resources")]
        public int money;
        public int battlePoints;
        public int researchPoints;

        internal bool HasChanges => monstrificationProgress != 0 || mental != 0 || physical != 0
            || sexual != 0 || money != 0 || battlePoints != 0 || researchPoints != 0;

        internal void Apply()
        {
            var changes = new CharacterStatChanges
            {
                monstrificationProgress = monstrificationProgress,
                mental = mental,
                physical = physical,
                sexual = sexual
            };
            changes.Apply();

            PlayerProfile.BattlePoint = CharacterStatChanges.AddDelta(PlayerProfile.BattlePoint, battlePoints);
            PlayerProfile.Money = CharacterStatChanges.AddDelta(PlayerProfile.Money, money);
            PlayerProfile.ResearchPoint = CharacterStatChanges.AddDelta(PlayerProfile.ResearchPoint, researchPoints);
        }
    }
}
