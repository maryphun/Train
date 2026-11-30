using System.Collections.Generic;
using System.Globalization;
using Assets.SimpleLocalization.Scripts;
using UnityEngine;

/// <summary>Displays live profile changes using the MainMenu's placed StatusChanges prefab.</summary>
public sealed class StatusChangeStack : MonoBehaviour
{
    [SerializeField] private RectTransform template;

    private readonly Queue<(string labelId, long delta)> pending = new Queue<(string labelId, long delta)>();
    private readonly List<StatusChangeUI> visible = new List<StatusChangeUI>();
    private RectTransform canvas;
    private MainMenuManager mainMenu;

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
        foreach (StatusChangeUI notice in visible)
        {
            if (notice != null)
                Destroy(notice.gameObject);
        }
        visible.Clear();
    }

    private void Enqueue(string labelId, long delta)
    {
        if (canvas != null)
            pending.Enqueue((labelId, delta));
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

        while (pending.Count > 0 && visible.Count < slots)
        {
            (string labelId, long delta) = pending.Dequeue();
            RectTransform rect = Instantiate(template, canvas, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(rect.rect.width * rect.pivot.x, topRowY);

            StatusChangeUI notice = rect.GetComponent<StatusChangeUI>();
            rect.gameObject.SetActive(true);
            float dockX = -rect.rect.width * (1f - rect.pivot.x);
            notice.Init(LocalizationManager.Localize(labelId), delta.ToString("+0;-0;0", CultureInfo.InvariantCulture), dockX);
            visible.Insert(0, notice);
        }

        for (int row = 0; row < visible.Count; row++)
            visible[row].MoveToRow(topRowY - row * rowHeight);
    }
}
