using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using TMPro;
using Assets.SimpleLocalization.Scripts;

public class DayChangeConfirmationPanel : MonoBehaviour
{

    const float FadeDuration = 0.5f;
    CanvasGroup canvasGroup;
    bool isOpen;

    [Header("References")]
    [SerializeField] private MainMenuManager mainMenuManager;
    [SerializeField] private TMP_Text messageText;

    void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        bool visible = canvasGroup.alpha > 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
        isOpen = visible;
    }

    public void DisplayUI(bool display)
    {
        MenuAudio.PlayPanelChange(canvasGroup, display, MenuAudio.EndToday);
        isOpen = display;
        if (display && messageText != null)
            messageText.text = LocalizationManager.Localize("Home.EndTodayConfirm", PlayerProfile.CurrentDate);

        canvasGroup.DOKill();
        canvasGroup.interactable = display;
        canvasGroup.blocksRaycasts = display;
        canvasGroup.DOFade(display ? 1f : 0f, FadeDuration);
    }

    public void OnClickButton(bool isYesPressed)
    {
        DisplayUI(false);

        if (isYesPressed) mainMenuManager.StartNewDay(true);
    }
}
