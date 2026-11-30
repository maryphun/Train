using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Assets.SimpleLocalization.Scripts;
using DG.Tweening;

namespace Train.Battle
{
    // Uses the scene's assigned UI, or builds the prototype UI when no scene UI is assigned.
    public sealed class BattleSceneController : MonoBehaviour
    {
#if UNITY_EDITOR
        [Header("Editor debug preset (Unity Editor Play Mode only)")]
        [Tooltip("Used when Battle starts without a setup from BattleFlow. Excluded from player builds.")]
        [SerializeField] private BattleSetup standaloneSetup;
#endif
        [SerializeField] private BattleUIReferences sceneUI;

        [Header("Battle intro")]
        [SerializeField] private bool playBattleIntro = true;
        [Min(0)] [SerializeField] private float introSlideDuration = 0.6f;
        [Min(0)] [SerializeField] private float introHoldDuration = 0.2f;
        [Min(0)] [SerializeField] private float introVSFadeDuration = 0.4f;
        [Tooltip("Final VS scale during its fade, relative to the authored scale.")]
        [Min(1)] [SerializeField] private float introVSScaleMultiplier = 2.5f;
        [Tooltip("Background-only dimming during the intro. Zero keeps its normal brightness.")]
        [Range(0f, 1f)] [SerializeField] private float introBackgroundDim = 0.2f;

        [Header("Action presentation")]
        [Tooltip("Wait after the heroine's animation and effects, before the monster responds. Runs alongside damage feedback.")]
        [Min(0)] [SerializeField] private float heroineActionDelay;
        [Tooltip("Wait after the monster's animation and effects, before the next player choice or results. Runs alongside damage feedback.")]
        [Min(0)] [SerializeField] private float monsterActionDelay;
        [Tooltip("Duration of the fallback Cut In Image. SpellAnimation uses its own completion time.")]
        [Min(0)] [SerializeField] private float cutInDuration = 0.8f;
        [SerializeField] private UnityEvent onHeroineActionStarted = new UnityEvent();
        [SerializeField] private UnityEvent onMonsterActionStarted = new UnityEvent();

        [Header("Gauge animation")]
        [Tooltip("Seconds to ease changed gauge values. Initial values appear instantly; zero disables easing.")]
        [Min(0)] [SerializeField] private float gaugeAnimationDuration = 0.5f;
        [SerializeField] private Ease gaugeEase = Ease.OutCubic;

        [Header("Damage feedback")]
        [Tooltip("Seconds for the damaged portrait's horizontal shake and red tint to fade back to normal. Zero disables feedback.")]
        [Min(0)] [SerializeField] private float damageFeedbackDuration = 0.5f;
        [Tooltip("Distance of the immediate sideways hit and its fading recoils, in Canvas UI units. Zero disables movement.")]
        [Min(0)] [SerializeField] private float damageShakeStrength = 20f;
        [Tooltip("Blend from the portrait's original color toward red, preserving its alpha. Zero disables tint.")]
        [Range(0f, 1f)] [SerializeField] private float damageTintStrength = 0.5f;

        [Header("Attacker feedback")]
        [Tooltip("Instant scale relative to the attacking portrait's original size. Use 1 to disable the snap.")]
        [Min(1)] [SerializeField] private float attackScaleMultiplier = 1.05f;
        [Tooltip("Seconds to return from the scale snap. Zero disables the snap.")]
        [Min(0)] [SerializeField] private float attackScaleReturnDuration = 0.1f;

        public BattleTurnReport CurrentTurnReport { get; private set; }
        public bool IsIntroPlaying => introPlaying;

        private BattleSession session;
        private BattleSetup initialSetup;
        private TMP_FontAsset font;
        private Image backgroundImage;
        private Image battleVSImage;
        private bool introPlaying;
        private bool introPrepared;
        private Coroutine battleIntroRoutine;
        private Sequence battleIntroTween;
        private Vector2 introHeroinePosition;
        private Vector2 introMonsterPosition;
        private Vector3 introVSScale;
        private Color introVSColor;
        private Color introBackgroundColor;
        private Image heroineImage;
        private Image monsterImage;
        private RectTransform energyFill;
        private RectTransform monsterHealthFill;
        private Image sceneEnergyFill;
        private Image sceneMonsterHealthFill;
        private Image cutInImage;
        private SpellAnimation spellAnimation;
        private TMP_Text energyText;
        private TMP_Text monsterHealthText;
        private TMP_Text monsterIntentText;
        private TMP_Text turnsText;
        private TMP_Text currentTurnText;
        private TMP_Text damageText;
        private TMP_Text projectedStatusText;
        private TMP_Text logText;
        private GameObject resultOverlay;
        private TMP_Text resultTitle;
        private TMP_Text resultStatusText;
        private Button returnButton;
        private TMP_Text originalReturnButtonText;
        private TMP_Text retryButtonText;
        private GameObject actionPopup;
        private Button[] skillButtons;
        private bool resolvingTurn;
        private bool leavingBattle;
        private bool isMonsterTurn;
        private Tween energyGaugeTween;
        private Tween monsterHealthGaugeTween;
        private float energyGaugeTarget;
        private float monsterHealthGaugeTarget;
        private bool gaugesInitialized;
        private Sequence damageFeedbackTween;
        private Image damageFeedbackTarget;
        private Vector2 damageFeedbackOriginalPosition;
        private Color damageFeedbackOriginalColor;
        private Tween attackerScaleTween;
        private Image attackerScaleTarget;
        private Vector3 attackerOriginalScale;

        private const int DamageShakeReversals = 10;

        private static readonly Color Background = new Color(0.075f, 0.055f, 0.12f);
        private static readonly Color Panel = new Color(0.15f, 0.105f, 0.22f, 0.96f);
        private static readonly Color PanelLight = new Color(0.23f, 0.15f, 0.33f, 0.98f);
        private static readonly Color Accent = new Color(0.98f, 0.40f, 0.73f);
        private static readonly Color Muted = new Color(0.77f, 0.70f, 0.83f);

        private void Awake()
        {
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/KiwiMaru-Regular SDF");
            if (font == null) font = TMP_Settings.defaultFontAsset;

            try
            {
                initialSetup = ResolveSetup().Copy();
                session = new BattleSession(initialSetup);
                if (sceneUI != null)
                    BindSceneInterface();
                else
                    BuildInterface();
                CenterUnlimitedTurnLabel();
                ApplyBackground();
                PrepareBattleIntro();
                RefreshInterface($"{session.Setup.heroine.displayName}の行動を選んでください。\n行動後、怪人が自動で反撃します。");
            }
            catch (Exception exception)
            {
                Debug.LogError($"Battle setup failed: {exception}");
                BuildErrorInterface(exception.Message);
            }
        }

        private BattleSetup ResolveSetup()
        {
            if (BattleFlow.TryTakeSetup(out BattleSetup requested)) return requested;
#if UNITY_EDITOR
            if (standaloneSetup != null) return standaloneSetup;
            throw new InvalidOperationException("Assign the Battle Scene Controller's Editor debug preset before starting Battle directly.");
#else
            throw new InvalidOperationException("No battle setup was provided. Call BattleFlow.Setup or BattleFlow.Enter before loading Battle.");
#endif
        }

        private void Start()
        {
            StartBattleIntro();
        }

        private void PrepareBattleIntro()
        {
            CancelBattleIntro();
            if (!playBattleIntro || battleVSImage == null) return;

            introPlaying = true;
            introPrepared = true;
            introVSScale = battleVSImage.rectTransform.localScale;
            introVSColor = battleVSImage.color;
            introBackgroundColor = backgroundImage.color;
            introHeroinePosition = heroineImage != null ? heroineImage.rectTransform.anchoredPosition : Vector2.zero;
            introMonsterPosition = monsterImage != null ? monsterImage.rectTransform.anchoredPosition : Vector2.zero;
            Canvas.ForceUpdateCanvases();
            if (heroineImage != null && heroineImage.isActiveAndEnabled)
                heroineImage.rectTransform.anchoredPosition = GetIntroStartPosition(heroineImage, true);
            if (monsterImage != null && monsterImage.isActiveAndEnabled)
                monsterImage.rectTransform.anchoredPosition = GetIntroStartPosition(monsterImage, false);
            Color dimmed = introBackgroundColor;
            float brightness = 1f - introBackgroundDim;
            dimmed.r *= brightness;
            dimmed.g *= brightness;
            dimmed.b *= brightness;
            backgroundImage.color = dimmed;
            battleVSImage.raycastTarget = false;
            battleVSImage.gameObject.SetActive(true);
        }

        private static Vector2 GetIntroStartPosition(Image image, bool fromLeft)
        {
            RectTransform portrait = image.rectTransform;
            Canvas canvas = image.canvas;
            RectTransform stage = canvas != null ? (RectTransform)canvas.rootCanvas.transform : portrait.parent as RectTransform;
            if (stage == null || portrait.parent == null) return portrait.anchoredPosition;
            var corners = new Vector3[4];
            portrait.GetWorldCorners(corners);
            float min = float.PositiveInfinity;
            float max = float.NegativeInfinity;
            foreach (Vector3 corner in corners)
            {
                float x = stage.InverseTransformPoint(corner).x;
                min = Mathf.Min(min, x);
                max = Mathf.Max(max, x);
            }
            float offset = fromLeft ? stage.rect.xMin - max : stage.rect.xMax - min;
            Vector3 movement = portrait.parent.InverseTransformVector(stage.TransformVector(new Vector3(offset, 0f, 0f)));
            return portrait.anchoredPosition + new Vector2(movement.x, movement.y);
        }

        private void StartBattleIntro()
        {
            if (introPlaying && battleIntroRoutine == null)
                battleIntroRoutine = StartCoroutine(PlayBattleIntro());
        }

        private IEnumerator PlayBattleIntro()
        {
            try
            {
                while (introPlaying && SceneTransitionManager.IsTransitioning) yield return null;
                if (!introPlaying) yield break;
                Sequence sequence = battleIntroTween = DOTween.Sequence().SetUpdate(true);
                sequence.AppendInterval(introSlideDuration);
                if (heroineImage != null && heroineImage.isActiveAndEnabled)
                    sequence.Join(heroineImage.rectTransform.DOAnchorPos(introHeroinePosition, introSlideDuration)
                        .SetEase(Ease.OutCubic));
                if (monsterImage != null && monsterImage.isActiveAndEnabled)
                    sequence.Join(monsterImage.rectTransform.DOAnchorPos(introMonsterPosition, introSlideDuration)
                        .SetEase(Ease.OutCubic));
                sequence.AppendInterval(introHoldDuration);
                sequence.Append(battleVSImage.DOFade(0f, introVSFadeDuration).SetEase(Ease.InOutSine));
                sequence.Join(battleVSImage.rectTransform.DOScale(introVSScale * introVSScaleMultiplier,
                    introVSFadeDuration).SetEase(Ease.InOutSine));
                sequence.Join(backgroundImage.DOColor(introBackgroundColor, introVSFadeDuration).SetEase(Ease.InOutSine));
                while (sequence.IsActive() && sequence.IsPlaying()) yield return null;
            }
            finally
            {
                battleIntroRoutine = null;
                RestoreBattleIntro();
                if (isActiveAndEnabled && session != null && skillButtons != null)
                    RefreshInterface(logText != null ? logText.text : "");
            }
        }

        private void RestoreBattleIntro()
        {
            if (battleIntroTween != null) battleIntroTween.Kill();
            battleIntroTween = null;
            if (introPrepared)
            {
                if (heroineImage != null) heroineImage.rectTransform.anchoredPosition = introHeroinePosition;
                if (monsterImage != null) monsterImage.rectTransform.anchoredPosition = introMonsterPosition;
                if (backgroundImage != null) backgroundImage.color = introBackgroundColor;
                if (battleVSImage != null)
                {
                    battleVSImage.rectTransform.localScale = introVSScale;
                    battleVSImage.color = introVSColor;
                }
            }
            if (battleVSImage != null) battleVSImage.gameObject.SetActive(false);
            introPlaying = false;
            introPrepared = false;
        }

        private void CancelBattleIntro()
        {
            if (battleIntroRoutine != null) StopCoroutine(battleIntroRoutine);
            battleIntroRoutine = null;
            RestoreBattleIntro();
        }

        private void BindSceneInterface()
        {
            sceneUI.ValidateReferences();
            EnsureEventSystem();
            backgroundImage = sceneUI.backgroundImage;
            battleVSImage = sceneUI.battleVSImage;
            heroineImage = sceneUI.heroineImage;
            monsterImage = sceneUI.monsterImage;
            sceneEnergyFill = sceneUI.energyFill;
            sceneMonsterHealthFill = sceneUI.monsterHealthFill;
            energyText = sceneUI.energyText;
            monsterHealthText = sceneUI.monsterHealthText;
            monsterIntentText = sceneUI.monsterIntentText;
            turnsText = sceneUI.turnsText;
            currentTurnText = sceneUI.currentTurnText;
            damageText = sceneUI.damageText;
            projectedStatusText = sceneUI.projectedStatusText;
            logText = sceneUI.logText;
            cutInImage = sceneUI.cutInImage;
            spellAnimation = sceneUI.spellAnimation;
            resultOverlay = sceneUI.resultOverlay;
            resultTitle = sceneUI.resultTitle;
            resultStatusText = sceneUI.resultStatusText;
            returnButton = sceneUI.returnButton;
            actionPopup = sceneUI.actionPopup;

            SetText(sceneUI.heroineNameText, session.Setup.heroine.displayName);
            SetText(sceneUI.monsterNameText, session.Setup.monster.displayName);
            SetText(sceneUI.skillsHeadingText, session.Setup.heroine.displayName + "の行動");
            if (monsterImage != null)
            {
                monsterImage.sprite = session.Setup.monster.portrait;
                monsterImage.enabled = monsterImage.sprite != null;
            }
            if (cutInImage != null) cutInImage.gameObject.SetActive(false);
            if (spellAnimation != null) spellAnimation.EndAnimation();
            SetPopupVisible(resultOverlay, false);
            SetPopupVisible(actionPopup, false);
            returnButton.onClick.AddListener(ReturnFromBattle);

            int count = session.Setup.heroineSkills.Count;
            skillButtons = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int selectedIndex = i;
                BattleSkillButtonUI skillUI = Instantiate(sceneUI.skillButtonTemplate,
                    sceneUI.skillButtonParent, false);
                skillUI.Bind(session.Setup.heroineSkills[i], () => UseSkill(selectedIndex));
                skillUI.gameObject.SetActive(true);
                skillButtons[i] = skillUI.Button;
            }
        }

        private void ApplyBackground()
        {
            backgroundImage.sprite = session.Setup.background;
            backgroundImage.overrideSprite = null;
            backgroundImage.type = Image.Type.Simple;
            backgroundImage.preserveAspect = false;
            backgroundImage.color = session.Setup.background != null ? Color.white : Color.black;
            backgroundImage.enabled = true;
            backgroundImage.raycastTarget = false;
        }

        private void BuildInterface()
        {
            RectTransform canvas = CreateCanvas();
            backgroundImage = MakePanel(canvas, "Background", Vector2.zero, Vector2.one,
                Color.black).GetComponent<Image>();

            RectTransform header = MakePanel(canvas, "Header", new Vector2(0, 0.87f),
                Vector2.one, Panel);
            currentTurnText = MakeText(header, "Current Turn", "", 48, Accent, TextAlignmentOptions.Left,
                new Vector2(0.03f, 0.12f), new Vector2(0.52f, 0.90f));
            turnsText = MakeText(header, "Turns", "", 30, Color.white, TextAlignmentOptions.Right,
                new Vector2(0.53f, 0.12f), new Vector2(0.97f, 0.90f));

            RectTransform heroinePanel = MakePanel(canvas, "Magical Girl", new Vector2(0.035f, 0.29f),
                new Vector2(0.295f, 0.845f), Panel);
            MakeText(heroinePanel, "Name", session.Setup.heroine.displayName, 29, Color.white,
                TextAlignmentOptions.Center, new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.99f));
            heroineImage = MakePortrait(heroinePanel, "Heroine Portrait",
                new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.86f));

            RectTransform monsterPanel = MakePanel(canvas, "Monster", new Vector2(0.705f, 0.29f),
                new Vector2(0.965f, 0.845f), Panel);
            MakeText(monsterPanel, "Name", session.Setup.monster.displayName, 29, Color.white,
                TextAlignmentOptions.Center, new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.99f));
            monsterImage = MakePortrait(monsterPanel, "Monster Portrait",
                new Vector2(0.04f, 0.23f), new Vector2(0.96f, 0.86f));
            monsterIntentText = MakeText(monsterPanel, "Monster Intent", "", 20, Muted,
                TextAlignmentOptions.Center, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.23f));
            monsterHealthText = MakeText(monsterPanel, "Monster Health", "", 24, Color.white,
                TextAlignmentOptions.Center, new Vector2(0.04f, 0.075f), new Vector2(0.96f, 0.16f));
            RectTransform healthBar = MakePanel(monsterPanel, "Monster Health Bar",
                new Vector2(0.08f, 0.035f), new Vector2(0.92f, 0.07f), Background);
            monsterHealthFill = MakePanel(healthBar, "Monster Health Fill", Vector2.zero,
                Vector2.one, new Color(0.95f, 0.58f, 0.30f));

            RectTransform statusPanel = MakePanel(canvas, "Battle Status", new Vector2(0.31f, 0.29f),
                new Vector2(0.69f, 0.845f), PanelLight);
            MakeText(statusPanel, "Energy Label", "ピュアプリエナジー", 27, Color.white,
                TextAlignmentOptions.Center, new Vector2(0.04f, 0.85f), new Vector2(0.96f, 0.98f));
            energyText = MakeText(statusPanel, "Energy Value", "", 40, Accent,
                TextAlignmentOptions.Center, new Vector2(0.04f, 0.73f), new Vector2(0.96f, 0.86f));
            RectTransform bar = MakePanel(statusPanel, "Energy Bar", new Vector2(0.08f, 0.68f),
                new Vector2(0.92f, 0.73f), new Color(0.07f, 0.045f, 0.10f));
            energyFill = MakePanel(bar, "Energy Fill", Vector2.zero, Vector2.one, Accent);
            damageText = MakeText(statusPanel, "Damage Totals", "", 24, Color.white,
                TextAlignmentOptions.TopLeft, new Vector2(0.08f, 0.39f), new Vector2(0.92f, 0.65f));
            MakeText(statusPanel, "Status Heading", "勝利時のステータス変化（予測）", 22, Accent,
                TextAlignmentOptions.Left, new Vector2(0.08f, 0.29f), new Vector2(0.92f, 0.38f));
            projectedStatusText = MakeText(statusPanel, "Projected Changes", "", 21, Muted,
                TextAlignmentOptions.TopLeft, new Vector2(0.08f, 0.035f), new Vector2(0.92f, 0.28f));

            RectTransform skillsPanel = MakePanel(canvas, "Heroine Skills", new Vector2(0.035f, 0.035f),
                new Vector2(0.62f, 0.27f), Panel);
            actionPopup = skillsPanel.gameObject;
            MakeText(skillsPanel, "Skills Heading", session.Setup.heroine.displayName + "の行動", 25, Accent,
                TextAlignmentOptions.Left, new Vector2(0.03f, 0.79f), new Vector2(0.97f, 0.98f));
            BuildSkillButtons(skillsPanel);

            RectTransform logPanel = MakePanel(canvas, "Battle Log", new Vector2(0.635f, 0.035f),
                new Vector2(0.965f, 0.27f), Panel);
            MakeText(logPanel, "Log Heading", "BATTLE LOG", 25, Accent,
                TextAlignmentOptions.Left, new Vector2(0.05f, 0.79f), new Vector2(0.95f, 0.98f));
            logText = MakeText(logPanel, "Log Text", "", 22, Color.white,
                TextAlignmentOptions.TopLeft, new Vector2(0.05f, 0.07f), new Vector2(0.95f, 0.77f));

            cutInImage = MakePortrait(canvas, "Skill Cut-in", new Vector2(0.35f, 0.32f),
                new Vector2(0.65f, 0.83f));
            cutInImage.gameObject.SetActive(false);

            BuildResultOverlay(canvas);
            heroineImage.sprite = session.HeroinePortrait;
            monsterImage.sprite = session.Setup.monster.portrait;
            heroineImage.enabled = heroineImage.sprite != null;
            monsterImage.enabled = monsterImage.sprite != null;
        }

        private void BuildSkillButtons(RectTransform parent)
        {
            int count = session.Setup.heroineSkills.Count;
            skillButtons = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int selectedIndex = i;
                BattleHeroineSkill skill = session.Setup.heroineSkills[i];
                float left = 0.03f + i * 0.94f / count;
                float right = 0.03f + (i + 1) * 0.94f / count - 0.012f;
                RectTransform rectangle = MakePanel(parent, skill.id, new Vector2(left, 0.10f),
                    new Vector2(right, 0.75f), PanelLight);
                Button button = rectangle.gameObject.AddComponent<Button>();
                button.targetGraphic = rectangle.GetComponent<Image>();
                button.onClick.AddListener(() => UseSkill(selectedIndex));
                skillButtons[i] = button;
                MakeText(rectangle, "Label", skill.displayName, 27, Color.white,
                    TextAlignmentOptions.Center, new Vector2(0.05f, 0.60f), new Vector2(0.95f, 0.98f));
                var values = new StringBuilder();
                if (skill.monsterDamage > 0) values.Append($"体力 -{skill.monsterDamage}\n");
                if (skill.energyCost > 0) values.Append($"エナジー -{skill.energyCost}\n");
                if (skill.energyRecovery > 0) values.Append($"エナジー +{skill.energyRecovery}\n");
                if (skill.incomingDamageMultiplier < 1f)
                    values.Append($"被ダメージ ×{skill.incomingDamageMultiplier:0.##}");
                MakeText(rectangle, "Values", values.ToString().TrimEnd(), 19, Muted,
                    TextAlignmentOptions.Center, new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.60f));
            }
        }

        private void UseSkill(int index)
        {
            if (introPlaying || resolvingTurn || !session.CanUseHeroineSkill(index)) return;
            BattleTurnReport report = session.BeginHeroineSkill(index);
            CurrentTurnReport = report;
            resolvingTurn = true;
            RefreshInterface(BuildTurnMessage(report));
            StartCoroutine(ShowTurn(report));
        }

        private string BuildTurnMessage(BattleTurnReport report)
        {
            var message = new StringBuilder();
            message.Append(session.Setup.heroine.displayName).Append(": ")
                .Append(report.heroineSkill.displayName);
            if (report.monsterHealthBefore != report.monsterHealthAfter)
                message.Append("  体力 -").Append(report.monsterHealthBefore - report.monsterHealthAfter);
            if (report.energyRecovered > 0) message.Append("  エナジー +").Append(report.energyRecovered);
            if (report.monsterActionResolved && report.monsterSkill != null)
                message.Append('\n').Append(session.Setup.monster.displayName).Append(": ")
                    .Append(report.monsterSkill.displayName).Append("  エナジー -")
                    .Append(report.incomingEnergyDamage);
            foreach (BattlePortraitStage stage in report.reachedStages)
            {
                message.Append('\n').Append(stage.label);
                if (session.HasTurnLimit && stage.bonusTurns > 0)
                    message.Append("  残された時間 +").Append(stage.bonusTurns);
            }

            return message.ToString();
        }

        private IEnumerator ShowTurn(BattleTurnReport report)
        {
            try
            {
                isMonsterTurn = false;
                UpdateTurnText();
                onHeroineActionStarted?.Invoke();
                yield return ShowAbility(report.heroineSkill.displayName,
                    report.heroineSkill.cutIn, report.heroineSkill.animationDirection);
                session.ApplyHeroineAction(report);
                RefreshInterface(BuildTurnMessage(report));
                if (report.heroineSkill.monsterDamage > 0) PlayAttackerFeedback(heroineImage);
                Sequence feedback = report.monsterHealthAfter < report.monsterHealthBefore
                    ? PlayDamageFeedback(monsterImage) : null;
                yield return WaitForActionFeedback(feedback, heroineActionDelay);
                if (report.monsterSkill != null)
                {
                    isMonsterTurn = true;
                    UpdateTurnText();
                    onMonsterActionStarted?.Invoke();
                    yield return ShowAbility(report.monsterSkill.displayName,
                        report.monsterSkill.cutIn, report.monsterSkill.animationDirection);
                    int physicalBefore = session.PhysicalDamage;
                    int pleasureBefore = session.PleasureDamage;
                    int confusionBefore = session.ConfusionDamage;
                    session.ApplyMonsterResponse(report);
                    RefreshInterface(BuildTurnMessage(report));
                    if (report.monsterSkill.energyDamage > 0 || report.monsterSkill.physicalDamage > 0 ||
                        report.monsterSkill.pleasureDamage > 0 || report.monsterSkill.confusionDamage > 0)
                        PlayAttackerFeedback(monsterImage);
                    bool heroineTookDamage = report.incomingEnergyDamage > 0 ||
                        session.PhysicalDamage > physicalBefore || session.PleasureDamage > pleasureBefore ||
                        session.ConfusionDamage > confusionBefore;
                    feedback = heroineTookDamage ? PlayDamageFeedback(heroineImage) : null;
                    yield return WaitForActionFeedback(feedback, monsterActionDelay);
                }
            }
            finally
            {
                if (spellAnimation != null && spellAnimation.IsPlaying) spellAnimation.EndAnimation();
                if (cutInImage != null) cutInImage.gameObject.SetActive(false);
                CancelDamageFeedback();
                CancelAttackerFeedback();
                if (session.IsResolvingTurn) session.CompleteTurn(report);
                resolvingTurn = false;
                isMonsterTurn = false;
                RefreshInterface(BuildTurnMessage(report));
                if (session.Result != null) ShowResult();
            }
        }

        private IEnumerator ShowAbility(string abilityName, Sprite sprite, BattleAnimationDirection direction)
        {
            if (sprite == null) yield break;
            if (spellAnimation != null)
            {
                spellAnimation.InitAnimation(abilityName, sprite, direction);
                while (spellAnimation != null && spellAnimation.IsPlaying) yield return null;
                yield break;
            }

            if (cutInImage == null) yield break;
            cutInImage.sprite = sprite;
            cutInImage.gameObject.SetActive(true);
            if (cutInDuration > 0f) yield return new WaitForSecondsRealtime(cutInDuration);
            cutInImage.gameObject.SetActive(false);
        }

        private Sequence PlayDamageFeedback(Image target)
        {
            CancelDamageFeedback();
            if (target == null || !target.isActiveAndEnabled || damageFeedbackDuration <= 0f ||
                damageShakeStrength <= 0f && damageTintStrength <= 0f)
                return null;

            damageFeedbackTarget = target;
            damageFeedbackOriginalPosition = target.rectTransform.anchoredPosition;
            damageFeedbackOriginalColor = target.color;
            Sequence feedback = DOTween.Sequence().SetUpdate(true);
            damageFeedbackTween = feedback;
            feedback.AppendInterval(damageFeedbackDuration);
            if (damageShakeStrength > 0f)
            {
                Vector2 origin = damageFeedbackOriginalPosition;
                float strength = damageShakeStrength;
                float progress = 0f;
                target.rectTransform.anchoredPosition = new Vector2(origin.x + strength, origin.y);
                feedback.Join(DOTween.To(() => progress, value =>
                    {
                        progress = value;
                        if (target != null)
                            target.rectTransform.anchoredPosition = new Vector2(
                                origin.x + EvaluateDamageShake(progress, strength), origin.y);
                    }, 1f, damageFeedbackDuration).SetEase(Ease.Linear));
            }
            if (damageTintStrength > 0f)
            {
                Color red = new Color(1f, 0f, 0f, damageFeedbackOriginalColor.a);
                target.color = Color.Lerp(damageFeedbackOriginalColor, red, damageTintStrength);
                feedback.Join(target.DOColor(damageFeedbackOriginalColor, damageFeedbackDuration)
                    .SetEase(Ease.OutCubic));
            }
            return feedback;
        }

        private static float EvaluateDamageShake(float progress, float strength)
        {
            progress = Mathf.Clamp01(progress);
            return Mathf.Cos(progress * Mathf.PI * DamageShakeReversals) * strength * (1f - progress);
        }

        private void PlayAttackerFeedback(Image target)
        {
            CancelAttackerFeedback();
            if (target == null || !target.isActiveAndEnabled || attackScaleMultiplier <= 1f ||
                attackScaleReturnDuration <= 0f)
                return;

            attackerScaleTarget = target;
            attackerOriginalScale = target.rectTransform.localScale;
            target.rectTransform.localScale = attackerOriginalScale * attackScaleMultiplier;
            attackerScaleTween = target.rectTransform.DOScale(attackerOriginalScale, attackScaleReturnDuration)
                .SetEase(Ease.OutCubic).SetUpdate(true);
        }

        private void CancelAttackerFeedback()
        {
            if (attackerScaleTween != null) attackerScaleTween.Kill();
            attackerScaleTween = null;
            if (attackerScaleTarget != null)
                attackerScaleTarget.rectTransform.localScale = attackerOriginalScale;
            attackerScaleTarget = null;
        }

        private IEnumerator WaitForActionFeedback(Sequence feedback, float actionDelay)
        {
            try
            {
                if (actionDelay > 0f) yield return new WaitForSecondsRealtime(actionDelay);
                while ((feedback != null && feedback.IsActive() && feedback.IsPlaying()) ||
                    (attackerScaleTween != null && attackerScaleTween.IsActive() && attackerScaleTween.IsPlaying()))
                    yield return null;
            }
            finally
            {
                if (damageFeedbackTween == feedback) CancelDamageFeedback();
                CancelAttackerFeedback();
            }
        }

        private void CancelDamageFeedback()
        {
            if (damageFeedbackTween != null) damageFeedbackTween.Kill();
            damageFeedbackTween = null;
            if (damageFeedbackTarget != null)
            {
                damageFeedbackTarget.rectTransform.anchoredPosition = damageFeedbackOriginalPosition;
                damageFeedbackTarget.color = damageFeedbackOriginalColor;
            }
            damageFeedbackTarget = null;
        }

        private void RefreshInterface(string message)
        {
            SetText(energyText, $"{session.EnergyRemaining} / {session.Setup.startingEnergy}");
            RefreshGauges();
            UpdateTurnText();
            SetText(monsterHealthText, $"体力  {session.MonsterHealthRemaining} / {session.Setup.startingMonsterHealth}");
            SetText(monsterIntentText, session.NextMonsterSkill != null
                ? "次の行動: " + session.NextMonsterSkill.displayName : "");
            for (int i = 0; i < skillButtons.Length; i++)
                skillButtons[i].interactable = !introPlaying && !resolvingTurn && session.CanUseHeroineSkill(i);
            SetText(damageText, $"攻撃ダメージ   {session.PhysicalDamage}\n" +
                              $"快楽ダメージ   {session.PleasureDamage}\n" +
                              $"混乱ダメージ   {session.ConfusionDamage}");
            if (heroineImage != null)
            {
                heroineImage.sprite = session.HeroinePortrait;
                heroineImage.enabled = heroineImage.sprite != null;
            }
            SetText(logText, message);
            if (actionPopup != null)
                SetPopupVisible(actionPopup, !introPlaying && !resolvingTurn && session.Outcome == BattleOutcome.InProgress);

            var projection = new StringBuilder();
            foreach (BattleStatusChange change in session.PreviewStatusChanges(BattleOutcome.HeroineVictory))
            {
                if (projection.Length > 0) projection.Append('\n');
                projection.Append(change.displayName).Append("  ").Append(change.before)
                    .Append(" → ").Append(change.after)
                    .Append("  (").Append(change.delta >= 0 ? "+" : "")
                    .Append(change.delta).Append(')');
            }
            SetText(projectedStatusText, projection.Length > 0 ? projection.ToString() : "No status rules configured");
        }

        private void RefreshGauges()
        {
            UpdateGauge(sceneEnergyFill, energyFill,
                (float)session.EnergyRemaining / session.Setup.startingEnergy,
                ref energyGaugeTween, ref energyGaugeTarget);
            UpdateGauge(sceneMonsterHealthFill, monsterHealthFill,
                (float)session.MonsterHealthRemaining / session.Setup.startingMonsterHealth,
                ref monsterHealthGaugeTween, ref monsterHealthGaugeTarget);
            gaugesInitialized = true;
        }

        private void UpdateGauge(Image fill, RectTransform prototypeFill, float target,
            ref Tween tween, ref float previousTarget)
        {
            if (gaugesInitialized && Mathf.Approximately(previousTarget, target)) return;
            tween?.Kill();
            tween = null;
            previousTarget = target;

            if (!gaugesInitialized || gaugeAnimationDuration <= 0f)
            {
                SetGaugeValue(fill, prototypeFill, target);
                return;
            }
            if (fill == null && prototypeFill == null) return;

            float displayed = fill != null ? fill.fillAmount : prototypeFill.anchorMax.x;
            tween = DOTween.To(() => displayed, value =>
                {
                    displayed = value;
                    SetGaugeValue(fill, prototypeFill, value);
                }, target, gaugeAnimationDuration)
                .SetEase(gaugeEase)
                .SetUpdate(true);
        }

        private static void SetGaugeValue(Image fill, RectTransform prototypeFill, float value)
        {
            if (fill != null) fill.fillAmount = value;
            if (prototypeFill != null) prototypeFill.anchorMax = new Vector2(value, 1f);
        }

        private void CancelGaugeAnimations()
        {
            energyGaugeTween?.Kill();
            monsterHealthGaugeTween?.Kill();
            energyGaugeTween = null;
            monsterHealthGaugeTween = null;
            gaugesInitialized = false;
        }

        private static void SetText(TMP_Text label, string value)
        {
            if (label != null) label.text = value;
        }

        private void OnEnable()
        {
            LocalizationManager.OnLocalizationChanged += UpdateTurnText;
            UpdateTurnText();
            if (session != null && !gaugesInitialized) RefreshGauges();
            if (!introPlaying && session != null && skillButtons != null)
                RefreshInterface(logText != null ? logText.text : "");
        }

        private void OnDisable()
        {
            LocalizationManager.OnLocalizationChanged -= UpdateTurnText;
            CancelGaugeAnimations();
            CancelDamageFeedback();
            CancelAttackerFeedback();
            CancelBattleIntro();
        }

        private void CenterUnlimitedTurnLabel()
        {
            if (session.HasTurnLimit || currentTurnText == null) return;

            RectTransform label = currentTurnText.rectTransform;
            label.anchorMin = new Vector2(0f, label.anchorMin.y);
            label.anchorMax = new Vector2(1f, label.anchorMax.y);
            label.offsetMin = new Vector2(0f, label.offsetMin.y);
            label.offsetMax = new Vector2(0f, label.offsetMax.y);
            currentTurnText.horizontalAlignment = HorizontalAlignmentOptions.Center;
        }

        private void UpdateTurnText()
        {
            if (session != null && turnsText != null)
            {
                turnsText.gameObject.SetActive(session.HasTurnLimit);
                if (session.HasTurnLimit)
                    turnsText.text = LocalizationManager.Localize("Battle.TurnLeft", session.TurnsRemaining);
            }
            if (session != null && currentTurnText != null)
            {
                bool visible = !introPlaying && session.Outcome == BattleOutcome.InProgress;
                currentTurnText.gameObject.SetActive(visible);
                if (visible)
                    currentTurnText.text = LocalizationManager.Localize(
                        isMonsterTurn ? "Battle.PhaseEnemy" : "Battle.PhasePlayer");
            }
            if (NeedsTutorialRetry && !resolvingTurn && resultOverlay != null && resultOverlay.activeSelf)
            {
                SetText(resultStatusText, LocalizationManager.Localize("Battle.RetryPrompt"));
                SetTutorialRetryButton(true);
            }
        }

        private static void SetPopupVisible(GameObject popup, bool visible)
        {
            if (popup == null) return;
            CanvasGroup group = popup.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = visible ? 1f : 0f;
                group.interactable = visible;
                group.blocksRaycasts = visible;
            }
            popup.SetActive(visible);
        }

        public void ReturnFromBattle()
        {
            if (session?.Result == null || resolvingTurn || leavingBattle) return;
            if (NeedsTutorialRetry)
            {
                RestartTutorialBattle();
                return;
            }
            leavingBattle = true;
            try
            {
                BattleFlow.Complete(session.Result, session.Setup.returnSceneName,
                    session.Setup.IsTutorialBattle ? session.Setup.tutorialVictoryDialogueNode : null,
                    session.Setup.IsTutorialBattle ? session.Setup.tutorialReturnDialogueNode : null);
            }
            catch
            {
                leavingBattle = false;
                throw;
            }
        }

        private bool NeedsTutorialRetry => session?.Result != null &&
            session.Setup.IsTutorialBattle && !session.Result.HeroineWon;

        private void RestartTutorialBattle()
        {
            CancelGaugeAnimations();
            CancelDamageFeedback();
            CancelAttackerFeedback();
            if (spellAnimation != null) spellAnimation.EndAnimation();
            if (cutInImage != null) cutInImage.gameObject.SetActive(false);

            session = new BattleSession(initialSetup);
            CurrentTurnReport = null;
            resolvingTurn = false;
            leavingBattle = false;
            isMonsterTurn = false;
            SetPopupVisible(resultOverlay, false);
            SetTutorialRetryButton(false);
            SetText(resultTitle, "");
            SetText(resultStatusText, "");
            PrepareBattleIntro();
            RefreshInterface($"{session.Setup.heroine.displayName}の行動を選んでください。\n行動後、怪人が自動で反撃します。");
            StartBattleIntro();
        }

        private void SetTutorialRetryButton(bool retry)
        {
            if (returnButton == null) return;
            if (originalReturnButtonText == null && retryButtonText == null)
                originalReturnButtonText = returnButton.GetComponentInChildren<TMP_Text>(true);
            if (retry && retryButtonText == null)
            {
                // Keep the original label's Inspector localization ID intact for normal results.
                TMP_Text original = originalReturnButtonText;
                retryButtonText = MakeText((RectTransform)returnButton.transform, "Tutorial Retry Label", "",
                    original != null ? original.fontSize : 26f,
                    original != null ? original.color : Background,
                    original != null ? original.alignment : TextAlignmentOptions.Center,
                    Vector2.zero, Vector2.one);
                if (original != null)
                {
                    retryButtonText.font = original.font;
                    retryButtonText.fontStyle = original.fontStyle;
                }
                retryButtonText.raycastTarget = false;
            }
            if (originalReturnButtonText != null) originalReturnButtonText.gameObject.SetActive(!retry);
            if (retryButtonText != null)
            {
                if (retry) retryButtonText.text = LocalizationManager.Localize("Battle.Retry");
                retryButtonText.gameObject.SetActive(retry);
            }
        }

        private void OnDestroy()
        {
            if (returnButton != null) returnButton.onClick.RemoveListener(ReturnFromBattle);
        }

        private void BuildResultOverlay(RectTransform canvas)
        {
            RectTransform shade = MakePanel(canvas, "Result Overlay", Vector2.zero, Vector2.one,
                new Color(0.025f, 0.015f, 0.045f, 0.91f));
            resultOverlay = shade.gameObject;
            RectTransform panel = MakePanel(shade, "Result Panel", new Vector2(0.19f, 0.12f),
                new Vector2(0.81f, 0.88f), PanelLight);
            resultTitle = MakeText(panel, "Result Title", "", 42, Accent, TextAlignmentOptions.Center,
                new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.97f));
            MakeText(panel, "Status Heading", "CHARACTER STATUS CHANGES", 28, Color.white,
                TextAlignmentOptions.Center, new Vector2(0.07f, 0.70f), new Vector2(0.93f, 0.81f));
            resultStatusText = MakeText(panel, "Status Changes", "", 29, Color.white,
                TextAlignmentOptions.TopLeft, new Vector2(0.12f, 0.24f), new Vector2(0.88f, 0.69f));
            RectTransform buttonRect = MakePanel(panel, "Return Button", new Vector2(0.33f, 0.07f),
                new Vector2(0.67f, 0.20f), Accent);
            returnButton = buttonRect.gameObject.AddComponent<Button>();
            returnButton.targetGraphic = buttonRect.GetComponent<Image>();
            returnButton.onClick.AddListener(ReturnFromBattle);
            MakeText(buttonRect, "Label", "Return", 26, Background, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one);
            SetPopupVisible(resultOverlay, false);
        }

        private void ShowResult()
        {
            foreach (Button button in skillButtons) button.interactable = false;
            if (session.Setup.IsTutorialBattle && session.Result.HeroineWon)
            {
                SetPopupVisible(resultOverlay, false);
                StartCoroutine(CompleteTutorialVictory());
                return;
            }
            SetTutorialRetryButton(NeedsTutorialRetry);
            SetText(resultTitle, session.Setup.heroine.displayName +
                (session.Result.HeroineWon ? "の勝利" : "の敗北"));
            if (NeedsTutorialRetry)
            {
                SetText(resultStatusText, LocalizationManager.Localize("Battle.RetryPrompt"));
                SetPopupVisible(resultOverlay, true);
                return;
            }
            var text = new StringBuilder();
            text.Append(session.Result.outcome == BattleOutcome.HeroineVictory ? "怪人の体力が0になりました。" :
                session.Result.outcome == BattleOutcome.TurnLimitReached ? "時間切れで怪人が撤退しました。" :
                "ピュアプリエナジーが0になりました。").Append("\n\n");
            foreach (BattleStatusChange change in session.Result.statusChanges)
            {
                text.Append(change.displayName).Append("    ").Append(change.before)
                    .Append(" → ").Append(change.after)
                    .Append("    (").Append(change.delta >= 0 ? "+" : "")
                    .Append(change.delta).Append(")\n");
            }
            if (text.Length == 0) text.Append("No status rules configured");
            text.Append("\nエナジー ").Append(session.Result.energyRemaining)
                .Append("  怪人の体力 ").Append(session.Result.monsterHealthRemaining);
            if (session.HasTurnLimit)
                text.Append("\n残された時間 ").Append(session.Result.turnsRemaining).Append(" ターン");
            SetText(resultStatusText, text.ToString());
            SetPopupVisible(resultOverlay, true);
        }

        private IEnumerator CompleteTutorialVictory()
        {
            while (DialogueFlow.IsRunning || SceneTransitionManager.IsTransitioning) yield return null;
            ReturnFromBattle();
        }

        private void BuildErrorInterface(string error)
        {
            if (sceneUI != null)
            {
                SetPopupVisible(sceneUI.actionPopup, false);
                SetPopupVisible(sceneUI.resultOverlay, false);
                if (sceneUI.currentTurnText != null) sceneUI.currentTurnText.gameObject.SetActive(false);
                SetText(sceneUI.logText, "Battle setup is missing or invalid:\n" + error);
                return;
            }
            RectTransform canvas = CreateCanvas();
            MakePanel(canvas, "Background", Vector2.zero, Vector2.one, Color.black);
            string setupHint = "Call BattleFlow.Setup or BattleFlow.Enter before loading Battle.";
#if UNITY_EDITOR
            setupHint = "Edit the Battle Scene Controller's Editor debug preset, or call BattleFlow.Enter(setup).";
#endif
            MakeText(canvas, "Setup Error", "Battle setup is missing or invalid:\n" + error +
                "\n\n" + setupHint,
                32, Color.white, TextAlignmentOptions.Center,
                new Vector2(0.12f, 0.20f), new Vector2(0.88f, 0.80f));
        }

        private RectTransform CreateCanvas()
        {
            var canvasObject = new GameObject("Battle UI", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            RectTransform rect = canvasObject.GetComponent<RectTransform>();
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            EnsureEventSystem();

            return rect;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current == null)
            {
                var eventObject = new GameObject("Battle EventSystem", typeof(EventSystem));
                eventObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

        }

        private static RectTransform MakePanel(Transform parent, string name, Vector2 min, Vector2 max,
            Color color)
        {
            RectTransform rect = MakeRect(parent, name, min, max);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return rect;
        }

        private static Image MakePortrait(Transform parent, string name, Vector2 min, Vector2 max)
        {
            RectTransform rect = MakeRect(parent, name, min, max);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text MakeText(Transform parent, string name, string value, float size,
            Color color, TextAlignmentOptions alignment, Vector2 min, Vector2 max)
        {
            RectTransform rect = MakeRect(parent, name, min, max);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.text = value;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform MakeRect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var element = new GameObject(name, typeof(RectTransform));
            RectTransform rect = element.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
