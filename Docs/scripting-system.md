# Gameplay Scripting System (Triggers → Actions)

An inspector-driven visual-scripting pattern. Each "node" is a MonoBehaviour on its own GameObject,
and nodes are wired together by dragging references into fields. GameObject hierarchy is used purely
for organization, **except** that `NpcBaseAction` walks *up* the hierarchy to find its target NPC (see
below).

## Core contract

```csharp
public class CustomAction : MonoBehaviour { public virtual void Initiate() { } }
```

- `Initiate()` starts the node. A node calls the next node's `Initiate()` either synchronously or once
  its async work finishes, via a timer, an `Update` or a callback.
- **Continuation field names vary.** You'll see `NextAction`, `OnComplete`, `OnDone`, `OnStart`,
  `OnFinishAction`, branching `OnTrue`/`OnFalse`, `IfTrue`/`IfFalse`/`IfNotExists`, and
  `OnNpcFound`/`OnNpcNotFound`. Always null-check before calling.
- Fan-out: `MultiAction.NextActions` (initiates all of them synchronously, in order).
- There is no "join/wait for all". Use a `WaitAction` sized to the longest branch, as in
  `EngineeringLift1Down`.
- Actions are re-entrant only if their state is reset in `Initiate()`. Many keep fields like
  `currentTime` and `isActive`, so firing the same instance twice concurrently is unsafe.

### Authoring a new action (convention)

```csharp
public class MyNewAction : CustomAction          // or NpcBaseAction for NPC-targeted actions
{
    public string SomeParam;
    public CustomAction NextAction;               // prefer the name NextAction for new code

    public override void Initiate()
    {
        // base.Initiate();                       // REQUIRED for NpcBaseAction subclasses
        // ... do work ...
        if (NextAction != null) NextAction.Initiate();
    }
}
```

Put it in `Assets/Source/Monobehaviours/Actions/` (or `.../NPCActions/`), one class per file.

## Triggers (entry points) — `Monobehaviours/Triggers/` and friends

| Trigger | Fires when | Notes |
|---|---|---|
| `OnSceneLoadedAction` (Actions folder) / `OnStartTrigger` | `Start()` | Identical behaviour. Scenes use `OnSceneLoadedAction` |
| `AreaTrigger` | Collider tagged `Player` enters or exits | `EnterActions`/`ExitActions` are lists of `{GameObject Parent}`, and it calls `GetComponent<CustomAction>()` on each (the **first** action on that GO). `DisableOnUse` makes it fire once |
| `LookAtObjectTrigger` | A camera ray (5 m, layer `Interactible`) hits this collider | `OnLookAt`, `OnLookAway`, `OnInteract` (trigger press while looking). This is the closest existing pattern to "talk to NPC by looking at them" |
| `AnimationEventTrigger` | An animation event calls `OnAnimationEvent(id)` | Can fire animator triggers or actions |
| `ProjectileHitTrigger` | A `WeaponBase` enters the trigger N times | Space-combat legacy |
| `NavNode.ArrivalAction` | An NPC arrives at the node | See [navigation.md](navigation.md). This is the main NPC behaviour hook |

## Providers
These don't exist in code. The design intent is value-supplying nodes, such as an `IntProvider` base
with `PlayerHealthPoints` and similar. Today, values are literals in fields, or string keys into
`PlayerData`. A provider layer would be the natural foundation for relationship and approval
conditions (see [roadmap.md](roadmap.md)).

## NPC-targeting actions (`NpcBaseAction`)

`NpcBaseAction.Initiate()` walks up `transform.parent` to find either:
- a `NavNode`, which sets `ParentNode` and `TargetEntity = ParentNode.CurrentCharacter` (the head of
  that node's character queue). This is how arrival actions inside the nav prefab target "whoever just
  arrived", **or**
- a `FindNpcAction`, which uses `TargetEntity = findNpcAction.GetTargetEntity()`. This is how scene
  scripts target a named NPC.

**So an NPC action must be a descendant of a `NavNode` or a `FindNpcAction` GameObject.** Subclasses
must call `base.Initiate()`.

`FindNpcAction` uses `GameObject.Find(NpcName)`, where the name is the runtime clone name, e.g.
`"MonitorCaptainEntity(Clone)"`.

`ObjectReferenceActionBase` is the base for actions inside the **persistent nav prefab** that need
scene objects. They resolve objects **by name** through the scene's `InteractiveLevelContent`
(`LevelContent` root, `InteractiveObjects` list) and re-resolve on `CurrentNavNetworkChanged`.

## Action catalog

Story / flow:
- `ExecuteNodeGraphScriptAction(Script, Inputs, Exits)` runs a node graph script, and `StopNodeGraphScriptAction(Target, NextAction)` stops it. See [node-graph-scripting.md](node-graph-scripting.md)
- `MultiAction(NextActions[])`, `WaitAction(Duration, NextAction)`
- `ChangeSceneAction(NextSceneName, SceneActionsResourceName)`, which loads a scene and optionally
  instantiates a persistent actions prefab from Resources
- `SendBooleanEvent(Event, Value, OnDone)`, `SendStringEvent(Event, Value)`
- `SplitOnDeviceAction(OnOculusQuest, OnOculusGo)`

Player stats (the current "state" mechanism):
- `SetPlayerStatAction(Operation Set/Increment/Decrement, StatName, Value, OnComplete)`
- `EvaluatePlayerStatAction(StatName, GreaterThan/LessThan/EqualTo/NotEqualTo, TestValue, OnTrue, OnFalse)`

Dialogue / HUD (see [dialogue-and-conversations.md](dialogue-and-conversations.md)):
- `ShowLinearDialogueAction(LockMovement, Dialogues[{CharacterIcon, DialogueText, ShowDelay, ShowDuration}], OnStart, OnComplete)`
- `ShowBranchingDialogueAction(Prompt, ProfileImage, ShowDelay, TimeLimit, OnTimeRanOut, Options[{OptionText, OnSelected}])`
  (up to 4 options, mapped to the thumbstick directions)
- `PromptTextAction(PromptText, Duration, OnDone)`, `ShowObjectiveIconAction(SpawnTargetName, OffsetToPlayerHeight, NextAction)`, `HideObjectiveIconAction(ShowAction, NextAction)`

Player / camera:
- `FadeScreenOutAction` / `FadeScreenInAction(ScreenFade=CenterEyeAnchor's OVRScreenFade, Delay, Duration, OnStart, OnComplete)`
- `SetPlayerControlsEnabledAction(TouchEnabled, TriggerEnabled, BackButtonEnabled, PlayerMovementEnabled, OnComplete)`
  (all false means locked)
- `SetControlSchemeAction`, `SetPlayerControllerActive`, `SetPlayerCameraToPosition`
- `MovePlayerToLocation(Player, TargetPosition, IsInstantaneous, ...)`, `InterpolatePlayerToLocationAction`
- `RecenterPlayerAction(OVRPlayerController, Rotation, CompletionDelay, OnDone, OnPlayerRecentered)`, `RecenterPlayerActionEndScene`

Objects / animation:
- `SetGameObjectActiveAction(Targets[], SetActive, OnDone)`, `SetGameObjectPositionAction`, `SetGameObjectRotationAction`
- `InterpolateObjectToLocationAction`, `MoveTransformOverTimeAction`, `ShakeGameObjectAction`
- `AnimationAction` (int/bool/string triggers + direct plays), `AnimationActionData`, `SetAnimatorEnabledAction`
- `FadeOutAudioAction`, `SetSplinePathEnabledAction`

Navigation / NPC:
- `SetUpNavWorldAction(NavWorld, NetworkName, NextAction)`
- `SpawnNpcAction(EntityResourcePath, SpawnOnlyIfNotExists, NavNetworkName, StartNavNodeName, StartRotation, NextAction)`
- `FindNpcAction(NpcName, OnNpcFound, OnNpcNotFound)`. Its children target that NPC.
- `NavigateToNodeAction : NpcBase(NavNetworkName, NavNodeNames[] (random pick), CancelIfOccupied, NextAction, OnArrivedAtDestination)`
- `SetNpcComponentsActiveAction : NpcBase(OverrideEnableView, OverrideDisableView, IsNavigationActive, IsDirectivesActive, IsConversationsActive, NextAction)`
  **sets all three flags every time**, so an unticked box means *disable*.
- `AlignNpcWithNodeAction`, `MoveNpcOverTimeAction`, `RotateNpcOverTimeAction`, `SetNpcAnimationState(StateName, StateValue)`
- `AdvanceNavigationQueueAction`, `ReleaseCurrentCharacterAction` (releases the node's queue head; this is *required* after `CaptureCharactersForAction`)
- `SetNavNodeAttribute(TargetNode, ...)`, `SetNavNodeAttributeByNodeName(TargetNetworkName, TargetNodeName, ...)`, `CheckNavNodeAttribute(IfTrue/IfFalse/IfNotExists)`
- `InterpolateObjectByNameAction`, `SetGameObjectActiveByNameAction`. These are name-resolved via `InteractiveLevelContent`.

Space combat (Episode 1 legacy): `FireWeaponAction`, `FireAtWillAction`, `CeaseFireAction`,
`CloakAction`, `TogglePilotingControlsAction`.

## Typical patterns seen in scenes

- **Scene boot**: `Actions-*/OnSceneLoaded` → SetNavWorld → Spawn NPCs. A separate `StartActions`
  `AreaTrigger` (DisableOnUse) sits around the spawn point: fade out → lock controls → position the
  player by `lastTurbolift` → fade in → unlock.
- **Turbolift**: `AreaTrigger` shows two `LookAtObjectTrigger` buttons ("Go to Deck N"). On interact:
  fade out → `SetPlayerStat lastTurbolift` → `ChangeSceneAction`.
- **Ladders / lifts**: area trigger → lock → fade → teleport or interpolate the player → unlock. The
  lift also sets nav node attributes (`Occupied`, `ElevatorUp`) so NPCs queue correctly.
- **Story beat** (Shuttlebay `Actions-EngIntro-1`): see [story-flow.md](story-flow.md).

To view any scene's graph, use `Docs/tools/dump-actions.cs` (see [unity-workflow.md](unity-workflow.md)).
