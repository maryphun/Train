using System.Collections.Generic;
using System.Globalization;
using Assets.SimpleLocalization.Scripts;
using UnityEngine;

/// <summary>Displays live profile changes using the MainMenu's placed StatusChanges prefab.</summary>
public sealed class StatusChangeStack : MonoBehaviour
{
    [SerializeField] private RectTransform template;

    [Header("Education timing")]
    [SerializeField, Min(0f)] private float educationFirstNoticeDelay = 0.5f;
    [SerializeField, Min(0f)] private float educationNoticeInterval = 0.25f;

    private readonly Queue<(string labelId, long delta, double? educationReadyTime)> pending =
        new Queue<(string labelId, long delta, double? educationReadyTime)>();
    private readonly List<StatusChangeUI> visible = new List<StatusChangeUI>();
    private RectTransform canvas;
    private MainMenuManager mainMenu;
    private double nextEducationNoticeTime;

    private void Awake()
    {
        mainMenu = GetComponent<MainMenuManager>();
        if (template == null)
            return;

        canvas = template.parent as RectTransform;
        template.gameObject.SetActive(false);
    }

    private void OnEnable() => PlayerProfile.CharacterStatChanged += Enqueue;

    private void OnDisable()
    {
        PlayerProfile.CharacterStatChanged -= Enqueue;
        pending.Clear();
        nextEducationNoticeTime = 0;
        foreach (StatusChangeUI notice in visible)
        {
            if (notice != null)
                Destroy(notice.gameObject);
        }
        visible.Clear();
    }

    private void Enqueue(string labelId, long delta)
    {
        if (canvas == null)
            return;

        double? educationReadyTime = null;
        if (mainMenu != null && mainMenu.IsApplyingEducationEffects)
            educationReadyTime = Time.unscaledTimeAsDouble + educationFirstNoticeDelay;
        pending.Enqueue((labelId, delta, educationReadyTime));
    }

    private void LateUpdate()
    {
        if (canvas == null || (mainMenu != null && mainMenu.IsUIHidden))
            return;
        if (pending.Count == 0 && visible.Count == 0)
            return;

        visible.RemoveAll(notice => notice == null);
        float rowHeight = template.rect.height;
        float halfHeight = canvas.rect.height * 0.5f;
        if (rowHeight <= 0f || rowHeight > canvas.rect.height)
            return;

        float bottomRowY = -halfHeight + rowHeight * template.pivot.y;
        float topRowY = Mathf.Clamp(template.anchoredPosition.y, bottomRowY,
            halfHeight - rowHeight * (1f - template.pivot.y));
        int slots = 1 + Mathf.FloorToInt((topRowY - bottomRowY) / rowHeight);

        double now = Time.unscaledTimeAsDouble;
        while (pending.Count > 0 && visible.Count < slots)
        {
            (string labelId, long delta, double? educationReadyTime) = pending.Peek();
            if (educationReadyTime is double readyTime && (now < readyTime || now < nextEducationNoticeTime))
                break;

            pending.Dequeue();
            RectTransform rect = Instantiate(template, canvas, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(rect.rect.width * rect.pivot.x, topRowY);

            StatusChangeUI notice = rect.GetComponent<StatusChangeUI>();
            rect.gameObject.SetActive(true);
            float dockX = -rect.rect.width * (1f - rect.pivot.x);
            notice.Init(LocalizationManager.Localize(labelId), delta.ToString("+0;-0;0", CultureInfo.InvariantCulture), dockX);
            visible.Insert(0, notice);
            if (educationReadyTime.HasValue)
                nextEducationNoticeTime = now + educationNoticeInterval;
        }

        for (int row = 0; row < visible.Count; row++)
            visible[row].MoveToRow(topRowY - row * rowHeight);
    }
}
