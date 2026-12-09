using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class StatusBoardHover : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float hoverOpacityIncrease = 0.15f;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.5f;

    private readonly List<RaycastResult> hits = new List<RaycastResult>();
    private Graphic panel;
    private GraphicRaycaster panelRaycaster;
    private EventSystem pointerEventSystem;
    private PointerEventData mousePointer;
    private Tween fade;
    private float restingOpacity;
    private bool hovered;

    private void OnEnable()
    {
        panel = GetComponent<Graphic>();
        if (panel == null)
            return;

        panelRaycaster = panel.canvas != null ? panel.canvas.GetComponent<GraphicRaycaster>() : null;
        restingOpacity = panel.color.a;
    }

    private void Update()
    {
        if (panel == null)
            return;

        bool isOverPanel = IsTopRaycastHit();
        if (hovered == isOverPanel)
            return;

        hovered = isOverPanel;
        fade?.Kill();
        float targetOpacity = hovered ? Mathf.Clamp01(restingOpacity + hoverOpacityIncrease) : restingOpacity;
        fade = panel.DOFade(targetOpacity, fadeDuration).SetEase(Ease.InOutSine).SetUpdate(true);
    }

    private bool IsTopRaycastHit()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || !panel.isActiveAndEnabled || !panel.raycastTarget)
            return false;

        Vector2 position = Input.mousePosition;
        Camera camera = panelRaycaster != null ? panelRaycaster.eventCamera : null;
        if (!RectTransformUtility.RectangleContainsScreenPoint(panel.rectTransform, position, camera, panel.raycastPadding))
            return false;

        if (pointerEventSystem != eventSystem)
        {
            pointerEventSystem = eventSystem;
            mousePointer = new PointerEventData(eventSystem);
        }

        // The EventSystem sorts the hits front to back, including objects on other canvases.
        mousePointer.position = position;
        eventSystem.RaycastAll(mousePointer, hits);
        return hits.Count > 0 && hits[0].gameObject == panel.gameObject;
    }

    private void OnDisable()
    {
        fade?.Kill();
        fade = null;
        hovered = false;
        if (panel == null)
            return;

        Color color = panel.color;
        color.a = restingOpacity;
        panel.color = color;
    }
}
