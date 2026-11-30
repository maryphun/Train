# Battle scene integration

The player controls 桃香. After each chosen heroine action, the monster automatically responds with the next skill in its list. The scene uses both monster HP (`体力`) and a turn countdown (`残された時間`). The countdown is measured in turns, not seconds.

## Test in Unity

The scene's preset is available **only in Unity Editor Play Mode**. Open Battle directly and
press Play; no Title or Dialogue startup is required. Select **Battle Scene Controller > Editor
debug preset (Unity Editor Play Mode only) > Standalone Setup** to edit it before playing.
An existing setup supplied through `BattleFlow.Setup` or `Enter` takes priority over this preset.
The preset field and fallback code are compiled out of player builds, including Development
Builds. Loading Battle in a player without a supplied setup reports a setup error.

1. Open `Assets/Scenes/Battle.unity` and press Play.
2. Choose `攻撃`, `防御`, or `回復` in `桃香の行動`. The monster's next action is shown above its HP.
3. With the unchanged sample, choose `攻撃` four times: monster HP reaches zero, 桃香 wins with 40 Energy, and the defeated monster does not retaliate.
4. Restart Play and choose `防御` five times: time expires with monster HP remaining; 桃香 survives with 50 Energy and wins when the monster retreats.
5. To test defeat, stop Play, temporarily set **Starting Energy** to `10`, and Play again. One `攻撃` results in defeat after the monster responds. Restore your original setting afterward.
6. Choose Return on the result screen to load `MainMenu`.

For automatic logic checks, select **Tests > Battle > Run Combat Checks** from Unity's menu. It reports 15 passing cases in the Console or throws the first failing check. These include deferred action effects, response order and unlimited-turn behavior. It does not change scene or profile data.

Edit settings while Play is stopped. The session copies its setup at entry, so Inspector changes during a running battle do not change that session.

## Customize the sample

Select **Battle Scene Controller** in the Battle scene and expand **Standalone Setup** under
the **Editor debug preset** header. The existing Attack/Guard/Recover sample remains configured.

| Field | Effect |
| --- | --- |
| Heroine / Monster | IDs, display names, and portrait sprites |
| Background | Optional sprite stretched across the battle background Image; empty means black |
| Starting Energy | 桃香's initial Energy and recovery cap |
| Starting Monster Health | Initial/max monster `体力` |
| Is Tutorial Battle | Default false; true requires victory and offers only retry after defeat |
| Tutorial Victory Dialogue Node | Optional Yarn node played automatically after a tutorial win; no victory result screen |
| Tutorial Return Dialogue Node | Optional follow-up node faded into directly after the victory dialogue, before the final return |
| Turn Limit | Positive integer limits completed turns; `0` means unlimited (negative values are invalid) |
| Heroine Skills | The player's buttons: monster damage, Energy cost, Energy recovery, and damage multiplier for the monster's response that turn |
| Monster Skills | Automatic enemy sequence; cycles in list order. Each skill reduces Energy and adds its physical/pleasure/confusion damage |
| Portrait Stages | Each threshold fires once, may change the heroine's sprite, and may add remaining turns |
| Status Rules | Starting status values and rates converting received damage into lasting changes |
| Heroine Victory / Defeat Status Multiplier | Outcome scaling from the player's perspective |
| Return Scene Name | Scene to load after results; the standalone sample uses `MainMenu` |

Example heroine skills: `攻撃` deals 30 monster damage; `防御` multiplies incoming Energy and all three damage types by `0.5` for that response; `回復` restores up to 25 Energy before the monster responds. All sample values are provisional and editable. Keep at least one zero-cost heroine skill so the player can always act at low Energy. A skill's cost must leave at least one Energy before recovery; otherwise its button is disabled.

The current monster behavior cycles through **Monster Skills** in order. Reorder, add, or remove entries to change its pattern; change `BattleSession.NextMonsterSkill` for a different selection strategy. Only heroine skills are selectable by the player.

## End conditions and status changes

- Monster `体力` reaches zero: `BattleOutcome.HeroineVictory`; skip its response.
- 桃香's Energy reaches zero: `BattleOutcome.MonsterVictory` (player defeat).
- `残された時間` reaches zero with Energy remaining: `BattleOutcome.TurnLimitReached`; the monster retreats and 桃香 wins. This preserves the earlier time-limit outcome as a provisional rule.
- A portrait stage adds its bonus time before the time-limit check. Energy depletion takes priority when Energy and time both reach zero on a monster response.

Use `result.HeroineWon` to test player victory. The result also carries `monsterHealthRemaining`, `energyRemaining`, remaining/used turns, the three received-damage totals, and each status's before/delta/after values.

Status delta is `(physical × physicalRate + pleasure × pleasureRate + confusion × confusionRate) × outcomeMultiplier`, rounded to an integer. Guard reduces the damage that contributes to both portrait stages and status changes. The live status display previews a **heroine victory**; the final result uses the actual outcome. The sample multipliers are `0.25` for heroine victory and `1` for heroine defeat, preserving the previous damage-to-status scale while making the perspective explicit.

## Enter from another scene

Create a `Train.Battle.BattleSetup` and call `BattleFlow.Enter(setup, callback)`. This setup replaces the scene's Standalone Setup. Both Battle and the return scene must be enabled in the build scene list. Empty `returnSceneName` means return to the calling scene.

```csharp
using System.Collections.Generic;
using Train.Battle;
using UnityEngine;

// Inside your launch method; obtain these sprites and current status from your own data.
var setup = new BattleSetup
{
    heroine = new BattleCharacter { id = "toka", displayName = "桃香", portrait = heroineSprite },
    monster = new BattleCharacter { id = "scorpion", displayName = "怪人", portrait = monsterSprite },
    startingEnergy = 100,
    startingMonsterHealth = 100,
    turnLimit = 5,
    heroineSkills = new List<BattleHeroineSkill>
    {
        new BattleHeroineSkill { id = "attack", displayName = "攻撃", monsterDamage = 30 },
        new BattleHeroineSkill { id = "guard", displayName = "防御", incomingDamageMultiplier = 0.5f },
        new BattleHeroineSkill { id = "recover", displayName = "回復", energyRecovery = 25 }
    },
    monsterSkills = new List<BattleSkill>
    {
        new BattleSkill { id = "attack", displayName = "攻撃", energyDamage = 25, physicalDamage = 50 }
    },
    statusRules = new List<BattleStatusRule>
    {
        new BattleStatusRule
        {
            statusId = "fatigue", displayName = "疲労度", startingValue = currentFatigue,
            physicalDamageRate = 0.1f
        }
    }
};

BattleFlow.Enter(setup, result =>
{
    Debug.Log(result.HeroineWon ? "桃香 wins" : "桃香 loses");
    foreach (BattleStatusChange change in result.statusChanges)
        Debug.Log($"{change.statusId}: {change.before} -> {change.after}");
    // Apply change.after to your character store, then save it there.
});
```

The callback runs after the return scene loads. `BattleFlow.LastResult` also holds the result. Combat returns status changes; the caller applies and persists them. The current `PlayerProfile` does not have these status fields. Avoid callbacks that access scene objects destroyed when entering Battle.

## Prepare a battle before dialogue

Use `BattleFlow.Setup(setup, callback)` to validate and store a copy of the battle data without
loading a scene. `BattleFlow.Enter` still prepares the data and immediately loads Battle.
The next Battle scene load consumes the prepared data once, including when DialogueFlow
loads Battle after dialogue. Intermediate scenes do not consume it.

For TitleManager's existing prologue flow, `SetupBattle(enemyData)` now calls `BattleFlow.Setup`:

```csharp
if (DialogueFlow.Setup("Prologue", BattleFlow.SceneName))
{
    SetupBattle(enemyData);
    SceneTransitionManager.Instance.LoadScene("Dialogue", 0.75f);
}
```

This produces Title → Dialogue → Battle. Battle's result return uses
`BattleSetup.returnSceneName`, independently of DialogueFlow's destination.
An empty battle return scene is resolved when `BattleFlow.Setup` is called.
Assign the enemy data and heroine portrait on TitleManager in the Inspector.
Only one pending battle setup is allowed. If the flow is abandoned before Battle loads,
call `BattleFlow.CancelSetup()` to release it; cancellation returns false after consumption.

## Tutorial battles and unlimited turns

Configure these fields before `BattleFlow.Setup` or `BattleFlow.Enter`:

```csharp
setup.IsTutorialBattle = true;
setup.turnLimit = 0; // Unlimited turns. Positive integers enforce a finite limit.
setup.tutorialVictoryDialogueNode = "Prologue_2";
setup.tutorialReturnDialogueNode = "Tutorial_Start";
setup.returnSceneName = "MainMenu";
BattleFlow.Setup(setup, result =>
{
    // Runs once after the accepted final victory and return-scene load.
});
```

TitleManager's prologue fight uses **IsTutorialBattle = true** and **turnLimit = 0**. Tutorial
victory skips the result window after its action presentation has finished and automatically follows:

**Battle victory → Dialogue: Prologue_2 → fade → Dialogue: Tutorial_Start → MainMenu → on-screen tutorial.**

The setup stores **Tutorial Victory Dialogue Node = Prologue_2**, **Tutorial Return Dialogue Node =
Tutorial_Start**, and **Return Scene Name = MainMenu**. MainMenu's existing on-screen tutorial waits
for the dialogue flow and scene transition to finish, then starts only if its profile flag is unset.
BattleFlow requests `returnBetweenNodes: false`: only Dialogue reloads underneath the existing
black scene-transition fade between the two Nodes, so MainMenu is never loaded/exposed there.
The two Yarn Nodes already exist in the generated source; no dialogue content was changed.
The original Prologue-before-Battle entry, skills, combat values and saved Editor preset are retained.
For a tutorial without a configured victory node, a win skips results and loads its normal return scene.

A tutorial defeat reuses the existing result window and one retry button. The message uses
**Battle.RetryPrompt** and the button uses **Battle.Retry**, using the existing user-supplied CSV
entries. The original normal-result caption and its Inspector localization ID are retained.
Confirming retry creates a fresh session from the original setup without reloading the scene,
replaying Dialogue, recreating skill buttons, invoking completion or publishing a failed LastResult.
Energy, enemy HP, damage totals, portrait stages, skill order, turn state, report and gauges reset.
Failed attempts do not reach the caller's reward/status-save callback. Only the final accepted
victory uses the configured continuation and completion callback. The callback retains its existing
return-scene semantics: with this chain it runs once on the only MainMenu entry, after Tutorial_Start.
Normal battles (`false`) retain the result screen and
their usual win/loss return behavior. Duplicate exit calls cannot replay the continuation.

With **turnLimit = 0**, no turn countdown or timeout is active. The remaining-turn label is hidden,
results omit remaining time, and portrait-stage turn bonuses do not activate a limit. Portrait
changes and other stage effects still occur. TurnsUsed still counts actions and advances the enemy
skill sequence; TurnsRemaining and reported remaining turns stay zero. HP/Energy victory/defeat
conditions remain active, so the battle can continue indefinitely until one side is defeated.
Positive limits retain existing rules, including player victory when the monster retreats at timeout.

Verification: runtime/Editor and non-Editor source compilation, **51 headless tutorial retry/flow/UI
checks** and **15 production combat cases** pass (66 total). These cover repeated failures then a
win, original-setup resets, callback/result isolation, presentation waits, normal finite battles,
localized retry labels and unlimited stages/end conditions. The retry label uses the original
font/style and button bounds; no scene or artwork was changed. Live Play Mode remains unverified
because no Unity MCP tools are exposed. Verification files: ignored
`Library/BattleTutorialRetryVerification`.

Victory-chain verification: runtime/Editor and non-Editor source compilation pass, plus **21 battle
continuation checks**, **89 dialogue/menu orchestration checks**, and **15 combat cases** (125 total).
Coverage includes automatic victory, loss/retry preservation, delayed or busy scene handoffs,
normal results, both dialogue nodes and MainMenu tutorial ordering, duplicate prevention,
continuation validation, cancellation and unrelated scene takeovers. Scene/artwork/Yarn contents
are preserved. Live Play Mode remains unverified. Checks: `Library/BattleTutorialVictoryVerification`.

## Background setup

Set `BattleSetup.background` to the Sprite you want to show. An empty reference produces an
opaque black background. The sprite stretches to fill the background Image, as requested.
TitleManager exposes **Battle Background** in its Inspector and passes it into its battle setup.

```csharp
setup.background = backgroundSprite; // null uses black
BattleFlow.Setup(setup);
```

## Design the Canvas in Unity

Create your Canvas in `Assets/Scenes/Battle.unity` while Play Mode is stopped. Add
`BattleUIReferences` to the Canvas, assign its UI fields, and drag that component into
**Scene UI** on the existing **Battle Scene Controller**. When Scene UI is assigned, the
controller uses those objects instead of creating a second Canvas. Missing required references
are reported in the Console. Leaving Scene UI empty retains the generated prototype interface.

The existing prototype uses Screen Space Overlay and Scale With Screen Size at 1920×1080;
you can use that configuration as your starting point. The controller supplies an EventSystem
if one is missing. It updates data and input without changing your authored text fonts, colors,
button dimensions or panel arrangement.

Required connections:

- **Background Image:** use an Image directly under the Canvas, stretched in both directions
  with zero offsets. Its sprite/color come from battle setup, and it does not block raycasts.
- **Action Popup:** your centered window. Anchor and pivot it at the middle of the screen.
- **Skill Button Parent:** a container inside the window for generated skill buttons.
- **Skill Button Template:** a prefab, or an inactive scene template, with `Button` and
  `BattleSkillButtonUI`. Assign the template's TMP **Label**; its TMP **Values** field is optional.
  Give the template a `LayoutElement` with your chosen preferred dimensions.
- **Result Overlay** and **Return Button:** the controller opens the overlay at the end of
  presentation and connects the button to battle return automatically.

Portraits, name/number labels, received-damage totals, status previews, log text, result text
and the cut-in Image are optional. Assigned gauge Images must use **Image Type = Filled**;
the controller changes `fillAmount`, and you choose their fill direction and styling.

Gauge changes now ease over **0.5 seconds**. Both Energy and enemy HP show their initial
values instantly; subsequent changes animate from the value currently visible. On **Battle Scene
Controller > Gauge Animation**, adjust **Gauge Animation Duration** and **Gauge Ease** (default
Out Cubic). A duration of zero applies values instantly. Unchanged UI refreshes do not restart a
transition, and a new value cancels/replaces the previous tween from its current displayed fill.
This also supports the generated prototype gauges. Tweens use unscaled time and stop when the
controller is disabled; re-enabling draws the current values immediately. Each gauge change now
begins when the corresponding action's effects are applied, after that action's animation.

For a vertically expanding window, add a **Vertical Layout Group** and **Content Size Fitter**
to the popup, and set its Vertical Fit to **Preferred Size**. Add another Vertical Layout Group
to the button container. The popup's Layout Group sizes the container from its preferred height;
the container does not need its own Content Size Fitter for this arrangement. Disable **Child
Force Expand Height** on both Layout Groups. The button template's Layout Element supplies its
preferred height. Configure the popup's width, padding and spacing in Unity. Avoid having a parent
Layout Group and a Content Size Fitter both control the same object's size on the same axis.
An inactive scene template is excluded from the visible layout; the controller creates one
visible clone for each `heroineSkills` entry.

The saved Battle scene now uses the authored **wide button in a vertical list**, as confirmed
by the user. `Action pop up` contains `Title` and the new `Skill Buttons` container. The latter
is assigned as **Skill Button Parent** and holds the inactive template. Both objects have
Vertical Layout Groups; the popup's Content Size Fitter uses **Vertical Fit = Preferred Size**
and **Horizontal Fit = Unconstrained**, keeping its existing width and centered vertical pivot.
The template's Layout Element preserves its **600 × 65** size and existing normal/pressed sprites.

The initial layout values come from the authored single-button arrangement: title size
598.15 × 74.769, approximately 24 units above the title and 72 below the button (rounded to
whole units for Unity's padding fields), and 12.932455 units between the title and button.
That same gap separates subsequent buttons. The container's **Min Height = 65** keeps room
for one row while its template is inactive; additional clones increase its preferred height.
To adjust the design in Unity, edit popup padding, `Skill Buttons` spacing, and the template's
Layout Element preferred dimensions. Layout Groups drive their child RectTransforms.

The action popup appears only while the battle is awaiting the player's choice. It hides after
a skill is selected and stays hidden through the heroine presentation, enemy response and
their waits. It reappears for the next choice, or stays hidden when the battle ends.
When a popup has a CanvasGroup, the controller also updates alpha, interactable and
blocksRaycasts so a hidden Inspector state does not leave the window invisible or unclickable.

The turn counter uses `LocalizationManager.Localize("Battle.TurnLeft", remainingTurns)`.
The current Japanese text is `残り{0}ターン`; its number refreshes after each resolved turn,
including bonus turns, and when the localization language changes. Spell cut-ins and action
animation events are optional and can remain empty until those assets are ready.

The existing top header now also displays the user-confirmed current-turn labels:

- **あなたのターン** (`Battle.PhasePlayer`): choosing a skill, heroine animation/effects and Heroine Action Delay.
- **相手のターン** (`Battle.PhaseEnemy`): enemy animation/effects and Monster Action Delay.

The label switches just before the enemy start event, returns to the player when the next choice
opens, and hides once a battle result exists. It stays visible over the spell overlay during active
combat. **Battle UI References > Current Turn Text** is connected to the scene's `Current turn text`.
It is optional for custom Canvases, and the generated prototype displays it in its header too.
The existing remaining-turn counter has its own text reference and localization key.

With a turn limit, both text objects share the existing header in two equal-width slots, preserving its 45-point
KiwiMaru font, white text, 50-unit text height and background. The added text does not receive
raycasts. The two Japanese labels and their English counterparts fit the measured 450.57725-unit
slots using the source font. The indicator reuses the existing `Battle.PhasePlayer` and
`Battle.PhaseEnemy` CSV entries and their translations; it refreshes with language changes.
With unlimited turns, the current-turn label spans the full header and is centered.

On Battle Scene Controller, the action sequence is:

1. Heroine start event and animation.
2. Apply heroine damage, Energy cost/recovery, and turn consumption; update the UI and start the attacking heroine scale snap and enemy damage feedback with the HP gauge change.
3. Run **Heroine Action Delay** alongside feedback; wait for both before the monster acts.
4. Monster start event and animation, if the monster survived.
5. Apply enemy Energy/status damage, portrait stages and turn bonuses; update the UI and start the attacking enemy scale snap and heroine damage feedback with the gauge change.
6. Run **Monster Action Delay** alongside feedback; wait for both, then show the next player choice or results.

The delay fields default to zero; the current scene saves **2 seconds** for each. A missing graphic
skips its spell animation; damage feedback and the configured delay still run. Feedback overlaps
the delay instead of adding another wait after it. With no graphic, no damage feedback and a zero
delay, no timed gap exists. **Cut In Duration** controls only the fallback **Cut In Image**, retaining
its existing 0.8-second default. Presentation and waits use unscaled time. A defeated enemy skips
its response and wait.

### Damage feedback

On **Battle Scene Controller > Damage feedback**, adjust:

- **Damage Feedback Duration**: 0.5 seconds; zero disables feedback.
- **Damage Shake Strength**: 20 Canvas UI units, horizontal only; zero disables movement.
- **Damage Tint Strength**: 0.5 (50% red); zero disables tint.

The portrait receiving actual damage shakes and turns red on the same frame the damage is
applied and its gauge starts moving. It snaps immediately to the configured horizontal distance,
then recoils quickly left/right with decreasing strength, returning to the exact starting position.
The motion uses evenly spaced reversals across the configured duration, avoiding the previous
slow settling movement. Tint eases back to the original color over the same duration, preserving
the portrait's alpha. The enemy reacts
to HP loss; the heroine reacts to incoming Energy, physical, pleasure or confusion damage.
Her skill Energy costs, healing and fully blocked/zero damage do not trigger feedback.
A changed heroine stage sprite is assigned before feedback starts.

This uses the existing Heroine Image and Monster Image references and also works with the
prototype UI. Missing/inactive portraits skip feedback. Completion, disabled controllers and
interrupted turns restore the original position and color without leaving active tweens.
The next action/result waits for both feedback and the action delay. No extra duration is added
when the action delay already covers the feedback.

### Attacker feedback

On **Battle Scene Controller > Attacker feedback**, adjust:

- **Attack Scale Multiplier**: 1.05, an instant snap to 105% of the original scale; 1 disables it.
- **Attack Scale Return Duration**: 0.1 seconds; zero disables it.

The attacker snaps larger on the same frame its attack effects are applied, alongside the target's
shake/tint and gauge movement, after the spell animation. It returns to its original scale using
OutCubic easing and unscaled time. The return overlaps target feedback and the action delay;
the next action/result waits until all have finished. It does not add 0.1 seconds after the delay.

Current scope is attacks only: skills with outgoing damage animate even if that damage is blocked.
Healing and guard-only skills do not trigger the snap. This follows the request for the attacking
side; the optional question about including other actions remains open.

The existing Heroine Image / Monster Image references are used. Original nonuniform scales and
negative scales used for facing are retained. Retriggering first restores the original scale, so
pulses cannot grow cumulatively. Missing/inactive portraits skip the effect; disabling the
controller or interrupting the turn cancels it and restores the exact original scale.

Verification: runtime/Editor compilation and 138 headless controller/motion/timing checks plus
13 combat cases pass (151 total). These cover simultaneous attacker/target presentation, spell
completion timing, scale restoration, blocked and lethal attacks, exclusions and zero-delay turns.
Scene contents and saved action delays were preserved. Unity MCP is unavailable, so live Play Mode
playback remains unverified.

## VS battle intro

**Battle UI References > Battle VS Image** is connected to the existing `BattleVS` Image.
Its scene position, size, sprite and hierarchy are preserved. On **Battle Scene Controller >
Battle intro**, the confirmed Inspector settings are:

| Field | Default |
| --- | --- |
| Play Battle Intro | Enabled |
| Intro Slide Duration | 0.6 seconds |
| Intro Hold Duration | 0.2 seconds |
| Intro VS Fade Duration | 0.4 seconds |
| Intro VS Scale Multiplier | 2.5 (250% of the authored scale at the end of the fade) |
| Intro Background Dim | 0.2 (20% less background RGB brightness) |

The heroine slides from outside the Canvas's left edge and the enemy from the right, easing to
their authored positions together. The start positions use Canvas bounds and portrait corners,
so scaled or flipped portraits are fully offscreen before entering. Only the background Image
is dimmed; character/UI colors and background alpha are preserved. After the 0.2-second hold,
VS eases from its authored scale to 250% while fading out over 0.4 seconds. The background returns
to its original color during the fade. Total animation time is 1.2 seconds, using unscaled time. An existing scene-entry
fade is allowed to finish before this animation's timer starts.

The action popup stays hidden and skill buttons/direct attack calls are locked throughout.
The current actor indicator appears when the intro finishes. Combat stats and turn counts do
not change during presentation. VS then hides, its original preview color/scale and both portrait
positions are restored, and the action popup opens.

The user confirmed **replay on every tutorial retry**. Retry restores the original battle state,
then plays this intro again before input returns. Disabling/interruption cancels the sequence,
restores positions/colors/scales and hides VS; re-enabling the controller releases input normally.
Leaving Battle VS Image empty or disabling Play Battle Intro skips presentation, preserving custom
Canvases and the prototype UI. There are no new scene objects or artwork assets.

Verification: runtime/Editor and non-Editor source compilation pass. **45 headless intro checks**
cover timeline, scale/fade, input locking, replay, cancellation, optional references and offscreen
geometry across Canvas widths/scales and flipped portraits; **22 victory-continuation checks** and
**15 combat cases** also pass (82 total). Exact scene comparison permits only the VS reference and
confirmed Inspector settings. Live Play Mode appearance remains unverified because Unity MCP tools
are unavailable. Snapshots/checks: ignored `Library/BattleIntroVerification`.

## Ability graphic and spell animation

Both `BattleHeroineSkill` and `BattleSkill` have a **Cut In** Sprite and an **Animation Direction**.
Set them separately for each ability while building the setup, before calling `BattleFlow.Setup`
or `BattleFlow.Enter`. Existing callers remain compatible: the default direction is **Right To Left**,
matching the authored example. An empty Cut In skips the spell animation, while the action event
and configured additional delay still run.

```csharp
// Assign your own ability sprites to the skills already present in the setup.
setup.heroineSkills[0].cutIn = heroineAbilityGraphic;
setup.heroineSkills[0].animationDirection = BattleAnimationDirection.RightToLeft;

setup.monsterSkills[0].cutIn = enemyAbilityGraphic;
setup.monsterSkills[0].animationDirection = BattleAnimationDirection.LeftToRight;
```

For a directly opened Battle scene, edit these fields on **Battle Scene Controller > Standalone
Setup > Heroine Skills / Monster Skills**. When entering through TitleManager, assign `cutIn`
and `animationDirection` in its `SetupBattle` skill initializers. Its current `attack` and `attack2`
use **Sprite Punch** and **Sprite Kick** respectively. Both Inspector fields are now saved in
Title.unity, connected to `CG_Battle_Punch` and `CG_Battle_Kick`. A null source field becomes
a null `cutIn` and skips animation. Save reference assignments outside Play Mode; to pick up
the repaired scene from an already open Editor, stop Play Mode, reload Title and start a new battle.
The sample Image sprite in SpellAnimation is a design preview, and does
not serve as a fallback for an ability with no graphic.

On **Battle UI References**, **Spell Animation** is now connected to the authored component on
`Back Fill (Ability)`. Its existing **Canvas Group**, **Ability Name**, and moving **Image**
references supply the overlay, label and ability artwork. The controller passes each selected
skill's name, sprite and direction to `SpellAnimation.InitAnimation`, waits until `IsPlaying` is
false, applies the action delay, and proceeds to the enemy or next player choice/result.
The old **Cut In Image** reference is cleared because that Image was the dim background;
the fallback remains available for scenes without a SpellAnimation component.

The right-to-left path is unchanged: x `955 → 100 → -100 → -955`. Left-to-right mirrors it:
`-955 → -100 → 100 → 955`. The supplied artwork is not flipped. The original phase durations
remain 0.25 / 0.5 / 1 / 0.5 / 0.25 seconds, totaling **2.5 seconds**. Your ribbon Animator and
AbilityEffect clip remain independent. Replaying cancels the previous tween sequence; completion,
explicit `EndAnimation`, and disabling the object clear animation state and raycast blocking.
The graphic now follows one continuous motion curve: a smooth entry, constant-speed center glide,
and smooth exit. Matching tangents remove speed jumps at the center boundaries, and the movement
fills the entrance/exit fades so the earlier 0.2-second stage pauses disappear. Overlay and graphic
alpha use In Out Sine easing. Positions, mirrored directions and the total duration are preserved.
The scene's enemy HP fill is corrected from Sliced to Filled so UI validation and `fillAmount` work.

Verification: runtime and Editor assemblies compile, 51 headless checks cover graphics/names,
continuous mirrored motion, speed at the glide boundaries, fades, timing, setup copies, cancellation,
presentation order and gauge initialization/interpolation/retargeting/lifecycle behavior. Serialized
scene connections and the saved 0.5-second gauge timing are checked. Unity MCP is unavailable,
so live Play Mode playback remains unverified.

Connect future animation methods to **On Heroine Action Started** and **On Monster Action
Started**. They fire once for the corresponding presentation phase. Animation scripts can read
`BattleSceneController.CurrentTurnReport` for the selected skills and progressively resolved
before/after values. `heroineActionResolved` and `monsterActionResolved` identify committed phases;
the planned monster skill is cleared if the heroine defeats it. Enemy damage, projected status
changes, portrait stages and bonus turns remain pending until the enemy animation finishes.

`BattleSession.BeginHeroineSkill` reserves the turn without applying effects.
`ApplyHeroineAction` and `ApplyMonsterResponse` commit the two phases separately. Input remains
locked during the pending turn. The existing `UseHeroineSkill` API still resolves a full turn
synchronously for simulations and combat checks. Presentation cleanup stops a still-running
effect and uses `CompleteTurn` to commit remaining effects once if presentation is interrupted,
preventing a half-resolved turn from leaving input locked. Combat formulas and terminal-condition
priority are preserved.

Action-timing verification: 37 headless controller checks plus all 13 production combat cases
pass. They cover delayed effects, no-art waits, recovery, duplicate inputs, portrait/status timing,
finishing attacks, defeat and interrupted presentation. Editor/runtime and non-Editor runtime
assemblies compile. Live Play Mode playback remains unverified because Unity MCP is unavailable.

Turn-indicator verification extends these checks to **48 controller timing/indicator checks plus
13 combat cases (61 total)**. Editor/runtime and non-Editor runtime compile; scene references,
hierarchy, header draw order, localization rows and source-font text fit pass static checks.
Live Play Mode appearance remains unverified.

For callers of the earlier prototype: replace `UseMonsterSkill` with `UseHeroineSkill`, provide `heroineSkills`, and use `heroineVictoryStatusMultiplier` / `heroineDefeatStatusMultiplier`. Previously serialized scene multiplier values migrate to the matching heroine outcome automatically.
