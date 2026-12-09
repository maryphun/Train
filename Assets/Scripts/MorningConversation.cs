using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class MorningConversation : MonoBehaviour
{
    [SerializeField] public Image character;
    [SerializeField] public Image background;
    [SerializeField] public MainMenuManager mainMenuManager;
    [SerializeField] public Image dialogueBox;
    [SerializeField] public TMP_Text dialogue;
    [SerializeField] public Button buttonOrigin;
    [SerializeField] private TextAsset dialogueSource;
    [SerializeField, Min(1f)] private float charactersPerSecond = 60f;

    [Header("Choice buttons")]
    [SerializeField, Min(0f)] private float choiceHorizontalPadding = 24f;
    [SerializeField, Min(0f)] private float choiceSlideDistance = 64f;
    [SerializeField, Min(0.01f)] private float choiceEntranceDuration = 0.3f;
    [SerializeField, Min(0f)] private float choiceStagger = 0.08f;

    private const string NodePrefix = "Conversation_Day";
    private const string TeachingNode = "Tutorial_Teach";
    private const float TransitionDuration = 0.5f;
    private const float ZoomMultiplier = 1.2f;
    private const float BackgroundBrightness = 0.8f;

    private readonly List<Button> choiceButtons = new List<Button>();
    private CanvasGroup canvasGroup;
    private Dictionary<string, List<string>> nodes;
    private Coroutine playback;
    private Sequence transition;
    private Sequence choiceEntrance;
    private Vector3 originalScale;
    private Color originalBackground;

    public bool IsRunning { get; private set; }

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        SetCanvasGroupActive(false);
        if (buttonOrigin != null)
            buttonOrigin.gameObject.SetActive(false);
        if (dialogueBox != null)
            dialogueBox.gameObject.SetActive(false);
    }

    public void Activate() => TryPlay(PlayerProfile.CurrentDate);

    public bool TryPlay(int day)
    {
        if (!isActiveAndEnabled || IsRunning)
            return false;
        if (canvasGroup == null || mainMenuManager == null || !mainMenuManager.isActiveAndEnabled || character == null
            || background == null || dialogueBox == null || dialogue == null || buttonOrigin == null
            || buttonOrigin.GetComponentInChildren<TMP_Text>(true) == null || dialogueSource == null)
        {
            Debug.LogWarning("Assign the MorningConversation CanvasGroup, artwork, dialogue UI, MainMenu manager and text source.", this);
            return false;
        }

        nodes ??= ReadMorningNodes(dialogueSource.text);
        string node = NodePrefix + day.ToString(CultureInfo.InvariantCulture);
        if (!nodes.TryGetValue(node, out List<string> lines) || lines.Count == 0)
        {
            Debug.LogWarning($"MorningConversation has no text for {node}.", this);
            return false;
        }

        IsRunning = true;
        originalScale = character.rectTransform.localScale;
        originalBackground = background.color;
        // Enable the dialogue box after HideUI hides the menu's existing graphics.
        mainMenuManager.HideUI(disableMouseRestore: true);
        transform.SetAsLastSibling();
        SetCanvasGroupActive(true);
        playback = StartCoroutine(PlayMorning(node, day));
        return true;
    }

    private IEnumerator PlayMorning(string node, int day)
    {
        Color dimmed = originalBackground;
        dimmed.r *= BackgroundBrightness;
        dimmed.g *= BackgroundBrightness;
        dimmed.b *= BackgroundBrightness;
        transition = DOTween.Sequence().SetUpdate(true);
        transition.Append(character.rectTransform.DOScale(originalScale * ZoomMultiplier, TransitionDuration));
        transition.Join(background.DOColor(dimmed, TransitionDuration));
        yield return transition.WaitForCompletion();
        transition = null;

        dialogue.text = string.Empty;
        dialogueBox.gameObject.SetActive(true);
        yield return PlayNodes(node);

        dialogueBox.gameObject.SetActive(false);
        transition = DOTween.Sequence().SetUpdate(true);
        transition.Append(character.rectTransform.DOScale(originalScale, TransitionDuration));
        transition.Join(background.DOColor(originalBackground, TransitionDuration));
        yield return transition.WaitForCompletion();

        playback = null;
        RestoreMainMenu();
        if (day == 1)
        {
            // Day 1 opens education after the teaching scenario returns to MainMenu.
            if (!DialogueFlow.Start(TeachingNode, "MainMenu", onCompleted: CompleteDay1TeachingTutorial))
                Debug.LogWarning($"Could not start {TeachingNode} after the morning conversation.", this);
        }
        else
        {
            mainMenuManager.OpenEducationPanel();
        }
    }

    private IEnumerator PlayNodes(string node)
    {
        while (node != null)
        {
            foreach (string line in nodes[node])
                yield return ShowLine(line);

            List<string> choices = GetChoices(nodes, node);
            if (choices.Count == 0)
                yield break;

            string selectedNode = null;
            choiceEntrance = DOTween.Sequence().SetUpdate(true);
            for (int i = 0; i < choices.Count; i++)
            {
                string destination = choices[i];
                string label = ChoiceLabel(nodes[destination][0]);
                Button button = AddChoice(label, choices.Count - i - 1);
                button.onClick.AddListener(() => selectedNode ??= destination);
            }

            while (selectedNode == null)
                yield return null;

            ClearChoices();
            node = selectedNode;
        }
    }

    private IEnumerator ShowLine(string line)
    {
        dialogue.text = line;
        dialogue.maxVisibleCharacters = 0;
        dialogue.ForceMeshUpdate();
        int characterCount = dialogue.textInfo.characterCount;

        // A click used to advance or select an option cannot also reveal this line.
        yield return null;
        float shown = 0f;
        while (shown < characterCount)
        {
            if (Input.GetMouseButtonDown(0))
                break;
            shown += Time.unscaledDeltaTime * charactersPerSecond;
            dialogue.maxVisibleCharacters = Mathf.FloorToInt(shown);
            if (shown < characterCount)
                yield return null;
        }

        dialogue.maxVisibleCharacters = int.MaxValue;
        yield return null;
        while (!Input.GetMouseButtonDown(0))
            yield return null;
    }

    private Button AddChoice(string text, int row)
    {
        Button button = Instantiate(buttonOrigin, buttonOrigin.transform.parent, false);
        button.onClick = new Button.ButtonClickedEvent();
        var rect = (RectTransform)button.transform;
        float gap = Mathf.Max(0f, buttonOrigin.GetComponent<RectTransform>().anchoredPosition.y);
        rect.anchoredPosition += Vector2.up * row * (rect.rect.height + gap);

        var group = button.GetComponent<CanvasGroup>();
        if (group == null)
            group = button.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        label.text = text;
        button.gameObject.SetActive(true);
        Vector4 margin = label.margin;
        margin.x += choiceHorizontalPadding;
        margin.z += choiceHorizontalPadding;
        label.margin = margin;
        float width = Mathf.Ceil(label.GetPreferredValues(text).x);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(width, dialogueBox.rectTransform.rect.width));

        float restingX = rect.anchoredPosition.x;
        rect.anchoredPosition += Vector2.right * choiceSlideDistance;
        float delay = row * choiceStagger; // Row 0 is the bottom button.
        choiceEntrance.Insert(delay, rect.DOAnchorPosX(restingX, choiceEntranceDuration).SetEase(Ease.OutCubic));
        choiceEntrance.Insert(delay, group.DOFade(1f, choiceEntranceDuration).SetEase(Ease.OutCubic));
        choiceEntrance.InsertCallback(delay + choiceEntranceDuration, () =>
        {
            group.interactable = true;
            group.blocksRaycasts = true;
        });

        choiceButtons.Add(button);
        return button;
    }

    private void ClearChoices()
    {
        choiceEntrance?.Kill();
        choiceEntrance = null;
        foreach (Button button in choiceButtons)
        {
            if (button == null)
                continue;
            button.gameObject.SetActive(false);
            Destroy(button.gameObject);
        }
        choiceButtons.Clear();
    }

    public void Deactivate()
    {
        if (!IsRunning)
            return;
        if (playback != null)
        {
            StopCoroutine(playback);
            playback = null;
        }
        RestoreMainMenu();
    }

    private void OnDisable() => Deactivate();

    private void RestoreMainMenu()
    {
        transition?.Kill();
        transition = null;
        IsRunning = false;
        SetCanvasGroupActive(false);
        ClearChoices();
        if (dialogueBox != null)
            dialogueBox.gameObject.SetActive(false);
        if (character != null)
            character.rectTransform.localScale = originalScale;
        if (background != null)
            background.color = originalBackground;
        if (mainMenuManager != null)
            mainMenuManager.ShowUI();
    }

    private void SetCanvasGroupActive(bool active)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = active ? 1f : 0f;
        canvasGroup.interactable = active;
        canvasGroup.blocksRaycasts = active;
    }

    // Read only the daily conversation sections as plain text. No Yarn runner is used here.
    internal static Dictionary<string, List<string>> ReadMorningNodes(string source)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        using var reader = new StringReader(source);
        string title = null;
        List<string> lines = null;
        string sourceLine;
        while ((sourceLine = reader.ReadLine()) != null)
        {
            string line = sourceLine.Trim().TrimStart('\uFEFF');
            if (line.StartsWith("title:", StringComparison.Ordinal))
            {
                title = line.Substring("title:".Length).Trim();
                lines = null;
            }
            else if (line == "---" && title != null && title.StartsWith(NodePrefix, StringComparison.Ordinal))
            {
                lines = new List<string>();
                result[title] = lines;
            }
            else if (line == "===")
            {
                title = null;
                lines = null;
            }
            else if (lines != null && line.Length > 0
                && !line.StartsWith("//", StringComparison.Ordinal)
                && !line.StartsWith("<<", StringComparison.Ordinal)
                && !line.StartsWith("->", StringComparison.Ordinal))
            {
                lines.Add(line);
            }
        }
        return result;
    }

    internal static List<string> GetChoices(Dictionary<string, List<string>> nodes, string node)
    {
        var choices = new List<string>();
        foreach (char suffix in "ABC")
        {
            string destination = node + "_" + suffix;
            if (nodes.TryGetValue(destination, out List<string> lines) && lines.Count > 0)
                choices.Add(destination);
        }
        return choices;
    }

    internal static string ChoiceLabel(string firstLine)
    {
        int separator = firstLine.IndexOf(": ", StringComparison.Ordinal);
        return separator >= 0 ? firstLine.Substring(separator + 2) : firstLine;
    }

    private static void CompleteDay1TeachingTutorial()
    {
        MainMenuManager manager = FindFirstObjectByType<MainMenuManager>();
        if (manager != null && manager.isActiveAndEnabled)
            manager.OnDay1TeachingTutorialCompleted();
        else
            Debug.LogWarning("Day 1 teaching tutorial finished, but no active MainMenuManager was found.");
    }
}
