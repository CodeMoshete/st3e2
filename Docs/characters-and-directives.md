# Characters, Time of Day & Directives

## CharacterEntity (`CharacterBehavior/CharacterEntity.cs`)

- Prefabs live in `Resources/Characters/Entities/<Name>Entity.prefab`. A prefab holds only a
  `CharacterEntity` with `ViewPrefabPath` (→ `Resources/Characters/Views/<Name>Prefab`) and
  `WorldDirectives` (a list of `CharacterDirectiveData`, one per NavWorld).
- It's spawned by `SpawnNpcAction`. `Initialize()` creates the plain-C# components (Nav, Anim,
  Directive, Conversation) and calls `DontDestroyOnLoad`. It is registered with all three systems and
  with `NavWorld.ActiveCharacters`.
- Runtime GameObject name: `<PrefabName>(Clone)`. Scripts find NPCs by this name.
- **View** (the animated model) is async-loaded with `Resources.LoadAsync` while the NPC is on the
  active network, and destroyed otherwise. `AnimationComponent` caches bool params so state survives
  view reloads.
- `Dispose()` purges the entity from the systems and destroys the view (`NavWorld.OnDestroy` calls it).

### Current cast

| Entity | View | Directives |
|---|---|---|
| MonitorCaptainEntity | MonitorCaptainPrefab | MonitorCaptainDirectives |
| MonitorCommanderEntity | MonitorCommanderPrefab | MonitorCommanderDirectives |
| MonitorChiefEngineerEntity | MonitorChiefEngineerPrefab | MonitorChiefEngineerDirectives |
| MonitorDoctorEntity | MonitorDoctorPrefab | MonitorDoctorDirectives |
| MonitorEngineer1Entity | MonitorEngineerPrefab | *(none, scripted only)* |
| MonitorEngineer2Entity | MonitorEngineer2Prefab | *(none, scripted only)* |

Portrait sprites for dialogue live under `Assets/Textures/CharacterPortraits/`, with a PSD template
added recently.

## Time of day (`PersistentServices/TimeOfDayService.cs`)

- `CurrentDaySeconds` counts up at 12× real time (`TIME_MULTIPLIER`, though the code hardcodes `12f`).
  It wraps at 86400.
- Formatted times are `"H:MM"` / `"HH:MM"` strings, parsed by `FormattedTimeToSeconds`.
- `Pause()`/`Unpause()` exist. Nothing calls them yet; they're useful for cutscenes and conversations.
- The clock starts at 00:00 on every launch, and the time isn't saved.
- Debug: `Engine.OverrideTimeOfDay = "13:30"` + tick `SetTimeOfDay` in Play mode.

## Directives

### Data (`ScriptableObjects/CharacterDirectives/CharacterDirectiveData.cs`)
```
CharacterDirectiveData (asset)               Resources/CharacterDirectives/{MonitorCharacterDirectives,SubDirectives}
  NavWorld                                   which world this set applies to
  BaseDirectives: CharacterDirective[]
  DirectiveContextAreas: DirectiveContextArea[]
  SharedDirectives: CharacterDirectiveData[] reusable sub-sets merged in recursively (e.g. MessHallMorningShift1)

CharacterDirective
  TimeOfDayBound, StartTime, EndTime         "H:MM" strings; active if Start <= now < End
  MinDuration, MaxDuration                   seconds to stay once arrived (random in range)
  DirectiveWeight                            relative selection weight
  NavNetworkName, NavNodeName                where to go (the node's ArrivalAction does the "activity")

DirectiveContextArea                         a weighted bundle, e.g. "Sickbay day shift"
  Name, EntryWeight, ExitWeight              ExitWeight is used when the NPC is ALREADY in this context (stickiness)
  TimeOfDayBound, StartTime, EndTime
  NavNetworkName, DirectivesInheritBaseSettings (if true: ignore per-directive times and force the area's network)
  Directives: CharacterDirective[]
```

Note: `TimeOfDayBound` isn't read anywhere. Every directive is time-filtered, so set a full-day range
for "any time".

### Selection (`CharacterDirectiveSystem`)
For each managed NPC that is not in transit and has `IsDirectivesEnabled`:
1. If it's at the current directive's node and not expired, count `CurrentDirectiveDuration` down,
   then mark it expired.
2. Otherwise, after any wait, choose a new directive:
   - Build a weighted list of time-valid base directives + context areas. Use the ExitWeight if it's
     the NPC's current area. Recurse into SharedDirectives.
   - Pick one at random. If it's an area, pick a time-valid directive inside it.
   - If it's the same as the current directive, keep going. Otherwise navigate there, set a duration,
     and reset the anim bools.
   - If nothing is valid, wait `DEFAULT_DIRECTIVE_TIMEOUT` (60 s) and retry.
3. The directive set is chosen on `AddCharacter` by matching `CharacterDirectiveData.NavWorld` to the
   current world.

**Activities are expressed by the destination node's `ArrivalAction`**: sit, play animation, wait,
release, re-enable navigation, and so on. These action trees live inside the `MonitorNavigation`
prefab (about 400 actions across the 3 decks).

### Enabling directives (by design)
`IsDirectivesEnabled` defaults to **false** on purpose. NPCs spawn under story-script control so they
don't wander off mid-scene. **Each NPC's scripted sequence must end by re-enabling directives** with
`SetNpcComponentsActiveAction` (`IsNavigationActive` + `IsDirectivesActive` ticked, and
`IsConversationsActive` as needed). No current scene does this yet, since the Shuttlebay intro is
unfinished, so NPCs stay put for now.

Caveat: that action writes all three flags every time, and the nav-prefab lift/occupancy node actions
pass directives = false. See [known-issues.md](known-issues.md).
