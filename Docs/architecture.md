# Architecture

## Big picture

```
Unity Scene (one per deck)                    Persistent (DontDestroyOnLoad)
─────────────────────────────                 ─────────────────────────────────────────
Engine (MonoBehaviour)                         NavWorldManager  ── CurrentNavWorld ──▶ MonitorNavigation (NavWorld)
  ├ UpdateManager (added at runtime)                                                     ├ MonitorDeck1 (NavNetwork)
  └ control schemes (Teleport/Movement/Pilot)                                            ├ MonitorDeck2
OVRPlayerController (VR rig)                                                             └ MonitorDeck3
HUDCanvas (HUDLogic, DialoguePanel, ...)       CharacterEntity × N  ── View (loaded only on the active deck)
LevelContent (InteractiveLevelContent)         WorldActionsManager's current actions object (optional)
Actions-* / Interactions (CustomAction trees)
MonitorNavigation (prefab instance, see known-issues)
                                               Plain C# singletons (survive scene loads):
                                                 Service.EventManager, TimerManager, TimeOfDay,
                                                 CharacterSystems, PlayerData, Controls
```

## Service locator: `Services/Service.cs`

A static class with lazily created singletons:

| Accessor | Type | Lifetime / notes |
|---|---|---|
| `Service.EventManager` | `EventManager` | Plain C#. `EventId` enum + `bool EventCallback(object cookie)`. A callback that returns `true` **stops propagation** ("eaten"). |
| `Service.TimerManager` | `TimerManager` | Plain C#. `CreateTimer(seconds, Action<object>, cookie)`. Registers as a *persistent* UpdateManager observer. No cancellation API. |
| `Service.UpdateManager` | `UpdateManager` | A MonoBehaviour added to the `Engine` GameObject, or to a new one if missing. Its observer sets are **static**, so observers outlive the scene. `AddObserver(fn, isPersistent)`. |
| `Service.TimeOfDay` | `TimeOfDayService` | Plain C#. 12× real time, so one in-game day takes 2 real hours. Seconds since midnight in `CurrentDaySeconds`. |
| `Service.CharacterSystems` | `CharacterSystemManager` | Creates and ticks `Navigation`, `Directives` and `Conversations` systems. |
| `Service.NavWorldManager` | `NavWorldManager` | A MonoBehaviour instantiated from `Resources/NavWorldManager` (DontDestroyOnLoad). Maps `NavWorldID` → Resources prefab path. |
| `Service.PlayerData` | `PlayerData` | `Dictionary<string,int>` stats, saved to `persistentDataPath/player/playerdata.txt` (see known-issues: the load path is broken). |
| `Service.Controls` | `ControlsManager` | Polls OVRInput or the keyboard. Observer lists for touchpad, trigger and back button, plus enable flags. |
| `Service.SceneActions` | `WorldActionsManager` | Instantiates a Resources prefab of actions as DontDestroyOnLoad. It is used by `ChangeSceneAction.SceneActionsResourceName`. This is the original hook for scene-independent story scripts. |

There is also an unused `PersistentServices/TimerService.cs` (a MonoBehaviour timer with update callbacks).

### Events (`EventId`)
`ShowTriggerPrompt, ShowPromptText, HidePromptText, DebugToggleJobs, DebugToggleConsole,
ShowDialogueText, DialogueTextDismissed, ShowChoiceDialogue, ChoiceDialogueDismissed,
SetControlsEnabled, SetNewControlScheme, TogglePilotingControls, LogDebugMessage, NavWorldChanged,
CurrentNavNetworkChanged`.

Events are untyped (`object cookie`). Receivers cast. Listeners must remove themselves in `OnDestroy`.

## Update order

- `UpdateManager.Update` (on Engine) runs the non-persistent observers, then the persistent ones.
  These include CharacterSystemManager, which ticks nav → directives → conversations, plus TimerManager
  and TimeOfDay.
- Many actions use their own `Update()`, for example WaitAction and the interpolate actions. Others
  register with UpdateManager, like RotateNpcOverTimeAction.
- Unity Jobs are used only by the ship flocking code (`Jobs/`), which is Episode 1 space-combat legacy.

## Scene ↔ world model

- The **Monitor** is one `NavWorld` with three `NavNetwork`s. Each deck is a separate Unity scene.
- Every deck scene's `OnSceneLoaded` chain:
  1. `SetUpNavWorldAction(Monitor, "MonitorDeckN")` loads the nav world if needed and sets the active
     network. That fires `CurrentNavNetworkChanged`, so NPC views on this deck load and others unload.
  2. `SpawnNpcAction(... SpawnOnlyIfNotExists)` for each crew member. Only the first deck loaded
     actually spawns them, at that deck's start nodes. After that they persist.
- On a scene change (turbolift → `ChangeSceneAction`), only the scene objects die. Entities, the nav
  world and the C# services survive. NPCs on other decks keep simulating: they move node to node in a
  cheap straight-line mode, with no raycasts and no animation.
- The player's arrival position is chosen by the `lastTurbolift` player stat (1 or 2), which each
  scene's `StartActions` reads.

## Control schemes (`ControlsSchemes/`)

`IControlScheme`: Teleport (the default), Movement (thumbstick locomotion) and Piloting (shuttle).
`Engine` swaps them on `SetNewControlScheme`, and `SetPlayerControlsEnabledAction` toggles input. The
headset is detected from `SystemInfo.deviceModel`. Oculus Go support is Episode 1 legacy.

## Persistence (save data)

- Only `PlayerData` stats persist to disk, as `key:value` lines.
- Story progress, relationships, NPC state, time of day and inventory have **no save system** yet.
  Everything except the stats resets on app launch.

## Legacy / unrelated code still in tree
Episode 1 space-combat and cinematic systems: `Scripts/WeaponScripts`, `Scripts/ShipScripts/Flocking`,
`Jobs/`, `Monobehaviours/FX`, `Crowds/BillboardCrowdManager`, `Splines/`, `CloakAction`,
`FireWeaponAction`, `FireAtWillAction`, `CeaseFireAction`, `TogglePilotingControlsAction`,
`HallSegment` + `EditorMenus` ("LongView/Align Sockets"), `BillboardBaker*`. The shuttle-piloting
parts may still matter for this episode. Ask before deleting any of it.
