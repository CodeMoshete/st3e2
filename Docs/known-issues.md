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
- Missing script references: 19 on the scene `OVRPlayerController` rig (LocomotionController etc.,
  likely from the Meta SDK upgrade), 1 on `Resources/HUDCanvas.prefab` (GameObject `Text`), and 1 on
  `Models/GalaxyCorridor/InteractiveDoor.prefab` (Ep1 legacy). They cause the "referenced script is
  missing" warnings. **Unity refuses to save a prefab that has a missing script**, so those two prefabs
  are still binary after the Force Text conversion. Remove or replace the missing components, then run
  `AssetDatabase.ForceReserializeAssets` on them.
- `MainMenuScene` loads `IntroScene`, which isn't in Build Settings.
- Empty stubs: `CharacterConversation`, `DirectiveList`, `NavContextArea`.
- Unused: `PersistentServices/TimerService.cs`, `WorldActionsManager`.
- `.DS_Store` and `UserSettings/` are tracked by git.
- `FindObjectOfType` is deprecated in Unity 6 (warnings only).
