using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Assets.SimpleLocalization.Scripts;
using DG.Tweening;

public class MainMenuManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] TMPro.TMP_Text date_label;
    [SerializeField] TMPro.TMP_Text weekday_label;
    [SerializeField] TMPro.TMP_Text clock_label;
    [SerializeField] TMPro.TMP_Text money_label;
    [SerializeField] EnergyGauge energyGauge;
    [SerializeField] Image background;
    [SerializeField] MainMenuTurorial tutorial;
    [SerializeField] GoingOutTutorial goingOutTutorial;
    [SerializeField] EndDayTutorial endDayTutorial;
    [SerializeField] EducatePanel educatePanel;
    [SerializeField] Image tokaBodyImage;
    [SerializeField] CanvasGroup dayChange;
    [SerializeField] MorningConversation morningConversation;
    [SerializeField] TMPro.TMP_Text todayDate;
    [SerializeField] TMPro.TMP_Text endTodayBtnText;
    [SerializeField, Min(0.01f)] float dayChangeFadeDuration = 0.5f;


    private Coroutine dayChangeRoutine;
    private Tween dayChangeTween;
    private bool deferCalendarRefresh;
    private readonly List<Graphic> hiddenUIGraphics = new List<Graphic>();
    private Coroutine uiRestoreRoutine;
    public bool IsUIHidden { get; private set; }
    internal bool IsApplyingEducationEffects => educatePanel != null && educatePanel.IsApplyingActionEffects;

    void OnEnable()
    {
        PlayerProfile.DateChanged += UpdateUI;
        PlayerProfile.ClockChanged += UpdateUI;
        PlayerProfile.MoneyChanged += UpdateUI;
        PlayerProfile.ResearchPointChanged += UpdateUI;
        PlayerProfile.EnergyChanged += UpdateUI;
        PlayerProfile.TokaBodyChanged += UpdateTokaBody;
        UpdateUI();
        UpdateEndTodayLabel();
        UpdateTokaBody();
    }

    void OnDisable()
    {
        PlayerProfile.DateChanged -= UpdateUI;
        PlayerProfile.ClockChanged -= UpdateUI;
        PlayerProfile.MoneyChanged -= UpdateUI;
        PlayerProfile.ResearchPointChanged -= UpdateUI;
        PlayerProfile.EnergyChanged -= UpdateUI;
        PlayerProfile.TokaBodyChanged -= UpdateTokaBody;
        StopDayChange();
        if (morningConversation != null)
            morningConversation.Deactivate();
        ShowUI();
    }

    void UpdateTokaBody()
    {
        if (tokaBodyImage != null)
            tokaBodyImage.sprite = PlayerProfile.TokaCurrentBody;

        // perform an autosave everytime there is a change in UI in the mainmenu
        SaveLoad.AutoSave();
    }

    public void UpdateUI()
    {
        if (!deferCalendarRefresh)
            UpdateCalendarLabels();

        string currentClock = LocalizationManager.Localize("Calender." + PlayerProfile.CurrentClock.ToString());
        string money = PlayerProfile.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
            + LocalizationManager.Localize("Common.MoneyUnit");
        int energyPoint = PlayerProfile.Energy;

        clock_label.text = currentClock;
        money_label.text = money;
        energyGauge.UpdateEnergyGauge(energyPoint);

        // perform an autosave everytime there is a change in UI in the mainmenu
        SaveLoad.AutoSave();
    }

    private void UpdateCalendarLabels()
    {
        int day = PlayerProfile.CurrentDate;
        date_label.text = day.ToString();
        weekday_label.text = LocalizationManager.Localize("Calender." + GetWeekday(day));
    }

    /// <summary>Converts the game's day counter to a weekday: day 1 is Thursday.</summary>
    public static System.DayOfWeek GetWeekday(int currentDate)
    {
        // Normalize before adding the offset to support negative debug dates and avoid overflow.
        int dayInWeek = ((currentDate % 7) + 7) % 7;
        return (System.DayOfWeek)((dayInWeek + (int)System.DayOfWeek.Wednesday) % 7);
    }

    private IEnumerator Start()
    {
        while (DialogueFlow.IsRunning || SceneTransitionManager.IsTransitioning) yield return null;
        if (PlayerProfile.GetTutorialTriggered(Tutorials.MainMenu) == false)
        {
            // Start tutorial
            tutorial.StartTutorial();
        }
    }

    public void StartNewDay(bool incraseDayCnt)
    {
        if (!isActiveAndEnabled || dayChange == null || todayDate == null)
        {
            Debug.LogWarning("StartNewDay requires an enabled MainMenuManager with Day Change and Today Date assigned.", this);
            return;
        }

        StopDayChange();
        deferCalendarRefresh = true;
        if (incraseDayCnt)
        {
            PlayerProfile.CurrentDate++;
            PlayerProfile.Energy = PlayerProfile.DailyMaxEnergy;
        }
        todayDate.text = "DAY " + PlayerProfile.CurrentDate;
        dayChange.gameObject.SetActive(true);
        dayChange.blocksRaycasts = true;
        dayChange.interactable = true;
        dayChangeRoutine = StartCoroutine(ShowDayChange());
    }

    private void UpdateEndTodayLabel()
    {
        if (endTodayBtnText != null)
            endTodayBtnText.text = LocalizationManager.Localize("Home.EndToday", PlayerProfile.CurrentDate);
    }

    private void LateUpdate()
    {
        // Check each frame as Energy can reach zero later than the Going Out tutorial.
        // Wait for existing playback/overlays so the last education CG is never interrupted.
        if (IsUIHidden || endDayTutorial == null || !endDayTutorial.CanStart
            || DialogueFlow.IsRunning || SceneTransitionManager.IsTransitioning || dayChangeRoutine != null
            || (tutorial != null && tutorial.IsRunning)
            || (goingOutTutorial != null && goingOutTutorial.IsRunning)
            || (educatePanel != null && educatePanel.IsBusy)) return;

        endDayTutorial.transform.SetAsLastSibling();
        endDayTutorial.StartTutorial();
    }

    private IEnumerator ShowDayChange()
    {
        int day = PlayerProfile.CurrentDate;
        float duration = Mathf.Max(0.01f, dayChangeFadeDuration);
        dayChangeTween = dayChange.DOFade(1f, duration).SetUpdate(true);
        yield return dayChangeTween.WaitForCompletion();
        dayChangeTween = null;
        // Update the calendar and button while the overlay covers them.
        deferCalendarRefresh = false;
        UpdateCalendarLabels();
        UpdateEndTodayLabel();

        // Do not dismiss with the mouse press that opened the overlay.
        yield return null;
        while (!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
            yield return null;

        dayChangeTween = dayChange.DOFade(0f, duration).SetUpdate(true);
        yield return dayChangeTween.WaitForCompletion();
        dayChangeTween = null;

        // Keep the overlay blocking until MainMenu can take over the conversation.
        while (DialogueFlow.IsRunning || SceneTransitionManager.IsTransitioning)
            yield return null;

        if (morningConversation == null || !morningConversation.TryPlay(day))
            Debug.LogWarning($"Could not start the MainMenu morning conversation for day {day}.", this);
        dayChange.blocksRaycasts = false;
        dayChange.interactable = false;
        dayChangeRoutine = null;
    }

    public void OnDay1TeachingTutorialCompleted()
    {
        // Add the next forced-tutorial step here. MainMenu is loaded and its return fade has finished.
        Debug.Log("Day 1 teaching tutorial completed. Edit OnDay1TeachingTutorialCompleted() for the next step.", this);

        OpenEducationPanel();
    }

    public void OpenEducationPanel()
    {
        if (educatePanel == null || !educatePanel.isActiveAndEnabled)
        {
            Debug.LogWarning("Assign an active Educate Panel to MainMenuManager.", this);
            return;
        }

        if (!educatePanel.IsBusy)
            educatePanel.DisplayUI(true);
    }

    private void StopDayChange()
    {
        if (dayChangeRoutine != null)
            StopCoroutine(dayChangeRoutine);
        dayChangeRoutine = null;
        dayChangeTween?.Kill();
        dayChangeTween = null;
        deferCalendarRefresh = false;
        if (dayChange != null)
        {
            dayChange.alpha = 0f;
            dayChange.blocksRaycasts = false;
            dayChange.interactable = false;
        }
    }

    // Keep the parameterless method for the existing Button On Click binding.
    public void HideUI()
    {
        bool wasHidden = IsUIHidden;
        HideUI(disableMouseRestore: false);
        if (!wasHidden && IsUIHidden)
            MenuAudio.Play(MenuAudio.Click);
    }

    public void HideUI(bool disableMouseRestore)
    {
        if (!isActiveAndEnabled)
            return;

        if (IsUIHidden)
        {
            if (disableMouseRestore)
                StopClickRestore();
            return;
        }

        if (background == null)
            return;

        Transform backgroundRoot = background.transform;
        Transform canvasRoot = backgroundRoot.parent;
        if (canvasRoot == null)
            return;

        IsUIHidden = true;
        // Toggle graphics so panels keep their state and the artwork keeps animating.
        foreach (Transform child in canvasRoot)
        {
            if (child == backgroundRoot)
                continue;

            foreach (Graphic graphic in child.GetComponentsInChildren<Graphic>())
            {
                if (!graphic.enabled)
                    continue;

                hiddenUIGraphics.Add(graphic);
                graphic.enabled = false;
            }
        }

        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null)
            eventSystem.SetSelectedGameObject(null);

        if (!disableMouseRestore)
            uiRestoreRoutine = StartCoroutine(WaitForRestoreClick());

        IEnumerator WaitForRestoreClick()
        {
            // The click that hid the UI must not restore it.
            yield return null;
            while (!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                yield return null;

            while (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2))
                yield return null;

            uiRestoreRoutine = null;
            ShowUI();
        }
    }

    public void ShowUI()
    {
        StopClickRestore();
        foreach (Graphic graphic in hiddenUIGraphics)
        {
            if (graphic != null)
                graphic.enabled = true;
        }
        hiddenUIGraphics.Clear();
        IsUIHidden = false;
    }

    private void StopClickRestore()
    {
        if (uiRestoreRoutine == null)
            return;

        StopCoroutine(uiRestoreRoutine);
        uiRestoreRoutine = null;
    }

}
