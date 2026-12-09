using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Assets.SimpleLocalization.Scripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MassageRoomManager : MonoBehaviour
{
    [SerializeField] public GameObject menu_1;
    [SerializeField] public GameObject menu_2;

    [Header("Opening dialogue")]
    [SerializeField] private GameObject dialogueBox;
    [SerializeField] public TMP_Text dialogue;
    [SerializeField, Min(1f)] private float charactersPerSecond = 60f;

    [Header("Massage options")]
    [SerializeField] private ScrollRect optionList;
    [SerializeField] private Button optionButtonTemplate;
    [SerializeField] private List<MassageOption> options = new List<MassageOption>();
    [SerializeField] private Button cgDisplay;

    private const string OpeningDialogueKey = "Massage.Dialogue";
    private const float DialogueRevealPoint = 0.5f;
    private const float CGDismissDelay = 1.5f;
    private readonly List<Button> generatedButtons = new List<Button>();
    private double cgDismissAt;
    private bool openingDialogueDismissed;

    private bool IsShowingCG => cgDisplay != null && cgDisplay.gameObject.activeSelf;

    [Serializable]
    private class MassageOption
    {
        [Tooltip("Unique ID stored in save files. Keep it stable when editing the name.")]
        public string id;
        public string displayName;
        [Min(0)] public int cost;
        public Sprite cg;
        public bool unlockedByDefault;
        [Tooltip("Positive values add to a stat. Negative values subtract from it.")]
        public CharacterStatChanges statChanges;
    }

    private void Awake()
    {
        if (dialogueBox != null)
            dialogueBox.SetActive(false);
        ShowMenu1();
    }

    private IEnumerator Start()
    {
        if (dialogue == null || dialogueBox == null)
            yield break;

        while (!openingDialogueDismissed && SceneTransitionManager.SceneRevealProgress < DialogueRevealPoint)
            yield return null;

        if (openingDialogueDismissed)
            yield break;

        string line = LocalizationManager.Localize(OpeningDialogueKey);
        dialogue.text = line == OpeningDialogueKey ? string.Empty : line;
        dialogue.maxVisibleCharacters = 0;
        dialogueBox.SetActive(true);
        dialogue.ForceMeshUpdate();

        int characterCount = dialogue.textInfo.characterCount;
        float revealSpeed = Mathf.Max(1f, charactersPerSecond);
        float revealedCharacters = 0f;
        while (revealedCharacters < characterCount)
        {
            yield return null;
            if (openingDialogueDismissed)
                yield break;

            revealedCharacters += Time.unscaledDeltaTime * revealSpeed;
            dialogue.maxVisibleCharacters = Mathf.FloorToInt(revealedCharacters);
        }
        dialogue.maxVisibleCharacters = int.MaxValue;
    }

    private void OnEnable()
    {
        PlayerProfile.MassageOptionsChanged += RefreshOptions;
        PlayerProfile.MoneyChanged += RefreshOptions;
        RefreshOptions();
    }

    private void OnDisable()
    {
        PlayerProfile.MassageOptionsChanged -= RefreshOptions;
        PlayerProfile.MoneyChanged -= RefreshOptions;
    }

    private void Update()
    {
        if (IsShowingCG && !cgDisplay.interactable && Time.unscaledTimeAsDouble >= cgDismissAt)
            cgDisplay.interactable = true;
    }

    public void ShowMenu1() => ShowMenu(menu_1, menu_2);

    public void ShowMenu2()
    {
        bool wasOpen = menu_2 != null && menu_2.activeSelf;
        ShowMenu(menu_2, menu_1);
        if (!wasOpen && menu_2 != null && menu_2.activeSelf)
            MenuAudio.Play(MenuAudio.PanelOpen);
        RefreshOptions();
        if (optionList != null)
            optionList.verticalNormalizedPosition = 1f;
    }

    public void GoBack()
    {
        if (IsShowingCG)
            DismissCG();
        else if (menu_2 != null && menu_2.activeSelf)
        {
            ShowMenu1();
            if (!menu_2.activeSelf)
                MenuAudio.Play(MenuAudio.PanelClose);
        }
        else if (!SceneTransitionManager.IsTransitioning)
        {
            MenuAudio.Play(SceneTransitionManager.Load("MainMenu") ? MenuAudio.PanelClose : MenuAudio.Error);
        }
    }

    public void DismissCG()
    {
        if (IsShowingCG && Time.unscaledTimeAsDouble >= cgDismissAt)
            ShowMenu2();
    }

    public void UnlockOption(string optionId) => PlayerProfile.UnlockMassageOption(optionId);

    private void ShowMenu(GameObject menuToShow, GameObject menuToHide)
    {
        if (menuToShow == null || menuToHide == null || menuToShow == menuToHide)
        {
            Debug.LogWarning("Assign two separate menu objects to MassageRoomManager.", this);
            return;
        }

        if (cgDisplay != null)
            cgDisplay.gameObject.SetActive(false);
        if (menuToShow == menu_2)
        {
            openingDialogueDismissed = true;
            if (dialogueBox != null)
                dialogueBox.SetActive(false);
        }
        menuToHide.SetActive(false);
        menuToShow.SetActive(true);
    }

    private static bool IsUnlocked(MassageOption option) =>
        option.unlockedByDefault || PlayerProfile.IsMassageOptionUnlocked(option.id);

    private void RefreshOptions()
    {
        if (menu_2 == null || !menu_2.activeSelf || optionList == null || optionList.content == null
            || optionButtonTemplate == null)
            return;

        foreach (Button button in generatedButtons)
        {
            if (button == null)
                continue;

            button.gameObject.SetActive(false);
            Destroy(button.gameObject);
        }
        generatedButtons.Clear();

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (MassageOption option in options)
        {
            if (option == null || string.IsNullOrWhiteSpace(option.id) || !ids.Add(option.id) || !IsUnlocked(option))
                continue;

            Button button = Instantiate(optionButtonTemplate, optionList.content, false);
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => SelectOption(option));
            button.interactable = CanSelect(option);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                string fee = option.cost.ToString("N0", CultureInfo.InvariantCulture)
                    + LocalizationManager.Localize("Common.MoneyUnit");
                label.text = $"{option.displayName}\n{fee}";
            }
            button.gameObject.SetActive(true);
            generatedButtons.Add(button);
        }
    }

    private bool CanSelect(MassageOption option) =>
        cgDisplay != null && cgDisplay.image != null && option.cg != null
            && option.cost >= 0 && PlayerProfile.Money >= option.cost;

    private void SelectOption(MassageOption option)
    {
        if (menu_2 == null || !menu_2.activeSelf || IsShowingCG)
            return;
        if (!IsUnlocked(option) || !CanSelect(option))
        {
            MenuAudio.Play(MenuAudio.Error);
            return;
        }

        MenuAudio.Play(MenuAudio.Apply);
        menu_2.SetActive(false);
        cgDisplay.image.sprite = option.cg;
        cgDisplay.interactable = false;
        cgDismissAt = Time.unscaledTimeAsDouble + CGDismissDelay;
        cgDisplay.gameObject.SetActive(true);
        PlayerProfile.Money -= option.cost;
        option.statChanges.Apply();
    }
}
