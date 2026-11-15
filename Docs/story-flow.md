# Story Flow

## Episode 1 model (what the code was built for)
A linear sequence of Unity scenes. Each scene's action chains play its story beats and end in a
`ChangeSceneAction` to the next scene. Branch memory goes through `PlayerData` stats.

## Episode 2 reality
The ship is a persistent open space made of 3 deck scenes the player moves between freely. Story
beats must happen **regardless of which scene loads when**, and progress must survive deck changes.

### Current mechanisms available
- **Per-scene action roots**: each deck scene has an `Actions-*` root (Bridge `Actions-Default`,
  CrewDeck `Actions`, Shuttlebay `Actions-Default` + `Actions-EngIntro-1`). They run on scene load.
- **`WorldActionsManager` / `ChangeSceneAction.SceneActionsResourceName`**: instantiates a Resources
  prefab of actions as DontDestroyOnLoad, replacing the previous one. This is an existing seed for
  "story scripts that outlive scenes", but it isn't used in any current scene.
- **PlayerData stats** as story flags.

### The prototype: Shuttlebay `Actions-EngIntro-1` (story beat "Engineering intro, part 1")
Shuttlebay also has an inactive `Actions-Default` (the generic deck boot). `Actions-EngIntro-1` is the
active one, which implies the plan is **one action root per story beat, enabled or disabled by
story state**.

```
OnSceneLoaded → SetNavWorld(Monitor, MonitorDeck3)
  → Spawn Captain @ "Node" (rot 180) → Find → SetNpcComponentsActive(nav on, directives off)
  → Spawn ChiefEngineer @ MD3_eng_upper_central_comp → … same
  → Spawn Engineer1 @ Node (34) → … same
  → Spawn Engineer2 @ Node (35) → … → NavigateToNode MD3_eng_lower_comp_station (2)
StartActions (AreaTrigger, once): fade out → lock → move player to ShuttlePosTarget → recenter 180° → fade in → unlock
SpeakWithCaptain (AreaTrigger, once):
  Linear dialogue (Captain): "Welcome aboard the Monitor, captain." / "If you'd be kind enough to follow me, I'll show you to your quarters."
  → Captain navigates to Node (44) (OnArrived → GuidePlayerToLadder) → disable this trigger
GuidePlayerToLadder: objective icon @ Node (2) → enable LadderBottomTrigger
LadderAreaTrigger: Captain → Node (51); hide icon; objective icon @ Node (7)
UpperLevelAreaTrigger: hide icon → Engineer1 → MD3_eng_upper_central_comp (3)
```
It's unfinished: the beat stops at the upper level.

## Decided structure
**One main story line**, with side conversations and dynamic NPC relationships around it. There are
no parallel quest arcs. Episode 1 choices must eventually carry over (see the save-system notes in
[roadmap.md](roadmap.md#shelved-topics-to-be-taken-up-in-their-own-sessions)).

Convention: a story beat takes ownership of the NPCs it uses (directives off at spawn), and **hands
them back at the end of the beat** by re-enabling directives.

## Problems a story system must solve (from the current code)
1. **Spawn ownership**: NPCs spawn only on the first deck loaded (`SpawnOnlyIfNotExists`), at that
   scene's start nodes. Story beats that need an NPC somewhere specific must move or teleport it,
   not respawn it.
2. **Beat ↔ scene binding**: a beat's triggers and props are scene objects, so they exist only while
   that deck is loaded. Beat *state* has to live outside the scene and be read on load.
3. **NPC ownership conflicts**: when a beat is scripting an NPC, its directives must be suspended and
   later resumed. `SetNpcComponentsActiveAction` is the current lever.
4. **Save/load**: none exists for story state. Only `PlayerData` stats, and loading those is broken
   (see known-issues).
5. **Time**: should beats pause the clock, or gate on time of day? (`TimeOfDayService.Pause` exists.)

The proposed direction is in [roadmap.md](roadmap.md#story-flow).
