# Known Issues & Fragilities (audit, Nov 2026)

Found by reading code and inspecting assets. Nothing here has been fixed yet. Severity is a guess at
impact. ✅ = verified in assets/code, ❓ = needs confirmation from the developer or a play-test.

## High

### `NavNetwork.Navigate` can null-ref ✅
- If no path is found, it logs a warning and then calls `optimalPath.ToString()`, which throws a NRE.
- If the source links **directly** to the destination, the first loop marks `isAtDestination` but
  never sets `currentOptimalPath`. When there's no longer alternative, the result is null and throws
  a NRE. When there is one, it returns the *longer* path.

### Final destination = exit node throws ✅
`NodeNavigationSystem.Update` computes `isExitNodeTransition` with `NavigationQueue.Peek()` *before*
checking `Count == 0`. Arriving at an exit node as the final destination throws
`InvalidOperationException`.

### PlayerData never loads from disk ✅
`LoadStats`/`SaveStats` test `File.Exists(PLAYER_DATA_FILE)` (the bare filename, relative to the
CWD) instead of `PLAYER_DATA_PATH`. Saves write correctly, but loads never happen, so stats reset on
every launch. In-session behaviour is fine.

## Medium

- **`SetNpcComponentsActiveAction` writes all three flags** (✅, by design but easy to trip on).
  Directives start disabled on purpose (see the roadmap decisions log), but the 12 nav-prefab
  "ReEnableNavigation"/"EnableNavigation" actions pass `IsDirectivesActive = false`. Once a story
  script re-enables an NPC's directives, using one of those nodes (lift, occupancy checks) will
  **switch directives off again**. Fix it by making the flags tri-state ("leave unchanged"), or by
  ticking directives on in those node actions.
- **Scene copies of MonitorNavigation pile up at runtime** ✅. The scene instance is intentionally
  kept for editing and gizmos. But the prefab has a `DontDestroyOnLoad` component, so in Play mode
  each deck's scene copy is moved to DontDestroyOnLoad and survives scene changes. That adds one inert
  copy per deck visit, alongside the Resources copy `NavWorldManager` uses. Possible fix: have the
  scene copy destroy or disable itself at runtime when `NavWorldManager` already has a world.
- **SingleOccupant logic inverted** ✅. `NodeNavigationSystem`: `if (IsSingleOccupant && SingleOccupant != null) SingleOccupant = character;`
  lets an arriving NPC steal an occupied node. It probably should be `== null`.
- **Attribute name case mismatch** ✅. `NavigateToNodeAction` checks `"occupied"`, while the engineering
  lift sets `"Occupied"`, so `CancelIfOccupied` never sees the lift's flag.
- **`FindNpcAction` fires `OnNpcFound` even when the NPC isn't found** ✅ (its condition checks
  `OnNpcFound != null` twice), so children then NRE on a null `TargetEntity`.
- **`RotateNpcOverTimeAction`** (has uncommitted edits) ✅. It doesn't call `base.Initiate()`, so
  `TargetEntity` is null and it throws a NRE. It ignores its own `TurnRate` field. Without a
  `LookTarget`, a negative angle delta completes immediately.
- **Stale player reference in conversations** ✅. `CharacterConversationSystem` caches the
  `OVRPlayerController` transform once, but each scene has its own rig, so after a turbolift the
  reference is destroyed and range checks throw once conversations are active.
- **Timers and update observers outlive scenes** ✅. `TimerManager` has no cancel, and
  `UpdateManager`'s observer sets are static. Callbacks on destroyed scene objects (dialogue timers,
  rotate actions) can fire after a scene change.
- **Conversation conditions evaluated once at spawn**, and `AllConversations` is never populated. See
  the dialogue doc.

## Low / hygiene
- `TimeOfDayService.CurrentFormattedTime` getter: `% (numHours * 3600)` divides by zero at hour 0, and
  the minute math is wrong. Use `CurrentSecondsToFormattedTime()` instead.
- `CharacterDirective.TimeOfDayBound` / `DirectiveContextArea.TimeOfDayBound` aren't read anywhere.
- `ConversationCondition.ConditionGroup` and `AndWithPrevious` aren't read.
- Pathfinding cost uses **squared** link distances.
- ~~Missing script references~~: **removed 2026-11-15** from all 12 affected scenes and both prefabs,
  so every prefab now saves as text. The follow-up SDK upgrade is TODO #5 in roadmap.md. What they
  were (identified by GUID against the history before the Unity 6 upgrade):
  - **Scenes (19 distinct scripts, about 4 per deck/menu scene):** the old **Oculus SampleFramework
    locomotion** scripts (`LocomotionController`, `LocomotionTeleport`, the `Teleport*Handler*` and
    `TeleportTransition*` families, `CharacterCameraConstraint`, `CharacterCapsule`, and
    `SimpleCapsuleWithStickMovement` on `OVRPlayerController`), plus one GUID (`3b3bb179…`, on
    `LocomotionController`, no saved fields) not found in git history. `Assets/Oculus` was deleted in
    commit `50060c5` (Unity 6 upgrade). None of the game code references them: teleport and movement
    are the custom `ControlsSchemes/`. The capsule-movement component was saved with movement and
    rotation disabled, so it was already inert.
  - **`Resources/HUDCanvas.prefab`** (GameObject `Text`): `OVRGearVrControllerTest`, an old Oculus SDK
    debug script (also deleted in `50060c5`). No saved fields.
  - **`Models/GalaxyCorridor/InteractiveDoor.prefab`**: a Unity 4.1-era prefab, not referenced by any
    scene or prefab. The script's GUID (`8066daa6…`) has never existed in this repo, so it was
    probably imported from Episode 1 without its script. No saved fields.

  They cause the "referenced script is missing" warnings. Note: **Unity refuses to save a prefab that contains a missing script.**
- `MainMenuScene` loads `IntroScene`, which isn't in Build Settings.
- Empty stubs: `CharacterConversation`, `DirectiveList`, `NavContextArea`.
- Unused: `PersistentServices/TimerService.cs`, `WorldActionsManager`.
- `.DS_Store` and `UserSettings/` are tracked by git.
- `FindObjectOfType` is deprecated in Unity 6 (warnings only).
