using UnityEngine;
using DG.Tweening;

public class IndoorMapPanel : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup canvasGrp;

    public void DisplayUI(bool display)
    {
        MenuAudio.PlayPanelChange(canvasGrp, display);
        canvasGrp.DOKill();
        canvasGrp.interactable = display;
        canvasGrp.blocksRaycasts = display;
        canvasGrp.DOFade(display ? 1f : 0f, 0.5f);
    }
}
