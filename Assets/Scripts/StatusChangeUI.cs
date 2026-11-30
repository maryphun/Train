using UnityEngine;
using TMPro;
using DG.Tweening;

public class StatusChangeUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup canvasGrp;
    [SerializeField] private TMP_Text status_name;
    [SerializeField] private TMP_Text status_number;

    [Header("Motion")]
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.75f;
    [SerializeField, Min(0f)] private float timeBeforeFadeOut = 5f;
    [SerializeField, Min(0.01f)] private float rowMoveDuration = 0.25f;

    private Sequence lifetime;
    private Tween rowMove;
    private float? rowY;

    public void Init(string name, string number)
    {
        Init(name, number, ((RectTransform)transform).anchoredPosition.x);
    }

    public void Init(string name, string number, float dockX)
    {
        lifetime?.Kill();
        status_name.text = name;
        status_number.text = number;

        canvasGrp.alpha = 0;
        canvasGrp.blocksRaycasts = false;
        canvasGrp.interactable = false;
        var rect = (RectTransform)transform;
        lifetime = DOTween.Sequence().SetUpdate(true);
        lifetime.Append(rect.DOAnchorPosX(dockX, fadeDuration).SetEase(Ease.OutCubic));
        lifetime.Join(canvasGrp.DOFade(1f, fadeDuration));
        lifetime.AppendInterval(Mathf.Max(0f, timeBeforeFadeOut - fadeDuration));
        lifetime.Append(canvasGrp.DOFade(0f, fadeDuration));
        lifetime.OnComplete(() => Destroy(gameObject));
    }

    public void MoveToRow(float y)
    {
        if (rowY == y)
            return;

        rowY = y;
        rowMove?.Kill();
        var rect = (RectTransform)transform;
        rowMove = rect.DOAnchorPosY(y, rowMoveDuration).SetEase(Ease.OutCubic).SetUpdate(true);
    }

    private void OnDisable()
    {
        lifetime?.Kill();
        lifetime = null;
        rowMove?.Kill();
        rowMove = null;
        rowY = null;
    }
}
