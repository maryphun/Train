using DG.Tweening;
using UnityEngine;

public class OutdoorMapPanel : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup canvasGrp;

    public void TravelToScene(string sceneName)
    {
        if (!SceneTransitionManager.IsTransitioning)
            MenuAudio.Play(SceneTransitionManager.Load(sceneName) ? MenuAudio.Click : MenuAudio.Error);
    }

    public void OpenMassageRoom() => TravelToScene("Massage");

    public void DisplayUI(bool display)
    {
        MenuAudio.PlayPanelChange(canvasGrp, display);
        canvasGrp.DOKill();
        canvasGrp.interactable = display;
        canvasGrp.blocksRaycasts = display;
        canvasGrp.DOFade(display ? 1f : 0f, 0.5f);
    }
}
