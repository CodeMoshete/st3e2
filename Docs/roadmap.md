# Roadmap, Design Direction & Open Questions

Status: **exploration only.** Nothing below has been built. The "Proposed direction" sections are
Claude's starting suggestions from the audit, not decisions. Record decisions in the log at the
bottom as they're made.

## Systems status

| System | Status | Doc |
|---|---|---|
| Scripting (Triggers/Actions) | ✅ Working, ~55 actions | scripting-system.md |
| Providers | ⛔ Concept only | scripting-system.md |
| Node navigation | ✅ Working (some edge-case bugs) | navigation.md |
| Time of day + directives | ✅ Built. Off by design until a story script re-enables them per NPC | characters-and-directives.md |
| Multi-deck persistence | ✅ Working (NPCs simulate off-screen) | architecture.md |
| Scripted dialogue (linear/branching) | ✅ Working (Ep1 level) | dialogue-and-conversations.md |
| Node graph scripting | ✅ v1 built (dialogue nodes, bridge action, subgraphs) | node-graph-scripting.md |
| Open-world NPC conversations | 🟡 Data skeleton only | dialogue-and-conversations.md |
| Relationships / approval | ⛔ Not started (flat player stats only) | — |
| Story flow decoupled from scenes | 🟡 Prototype (`Actions-EngIntro-1`), `WorldActionsManager` seed | story-flow.md |
| Save/load | ⛔ Stats only, and loading is broken | known-issues.md |

## Proposed direction (to discuss)

### Relationships
- A `RelationshipService` keyed by character ID (a stable ID, **not** a GameObject name) holding
  approval values, optionally per axis, plus a history of the events that changed them.
- Actions: `ModifyApprovalAction(character, delta, reason)`, plus a condition/provider
  `ApprovalProvider(character) → int` usable by dialogue gates and `Evaluate*` actions.
- This is a good first use of the **Provider** concept: `IntProvider` → `PlayerStatProvider`,
  `ApprovalProvider`, `TimeOfDayProvider`, and so on, with one generic `CompareAction` /
  `ConditionSet` that replaces the ad-hoc `EvaluatePlayerStatAction` and `ConversationCondition`.

### Proximity + gaze conversations
- Each NPC View gets an interact collider. A player-side `ConversationInitiator` picks the best NPC
  within range and inside a view cone, then shows a HUD prompt ("Talk to Cmdr. X"). A trigger press
  starts the conversation.
- Conversation runtime: suspend nav and directives (remember their prior state), face the player,
  run the dialogue graph, apply consequences, then resume. Optionally pause the clock.
- Re-evaluate the available conversations at interaction time, not at spawn.

### Dialogue graph
- Candidates: build on Unity **GraphView/GraphToolkit** with a ScriptableObject graph, adopt an
  existing tool (Yarn Spinner, Ink, Dialogue System for Unity, xNode), or a custom editor. Graph
  nodes would include line, choice, condition (provider-driven), action hook (fire a `CustomAction`
  or a typed effect such as approval), and jump.
- Keep compatibility with scripted beats: a `PlayConversationAction(graph)` lets story scripts invoke
  graphs.

### Story flow {#story-flow}
- A persistent `StoryService` holding story **beats/quests** as data (ScriptableObjects): state
  (locked/active/complete), prerequisites (providers/conditions), and per-deck "beat content" prefabs.
- On deck load (or when a beat changes), the service enables the beat content for the current deck.
  Generalize the `Actions-EngIntro-1` pattern from "scene root toggled by hand" to "content keyed by
  beat + deck".
- Story actions: `SetBeatStateAction`, `CheckBeatStateAction`, `AdvanceStoryAction`.
- Make this part of a real save system: beats, approvals, stats, time of day, and NPC positions
  and directives.

### Foundations worth doing first
1. Fix the high-severity bugs in known-issues.md, especially pathfinding null-refs and PlayerData load.
2. A small EditMode/PlayMode test assembly. Pathfinding and directive selection are pure enough to
   unit test.
3. ~~Switch asset serialization to Force Text~~. Done 2026-11-15, including the two prefabs once
   their missing scripts were removed.
4. Stable character IDs (an enum or SO asset) instead of `"...(Clone)"` name lookups.
5. **TODO: Meta/Oculus VR SDK upgrade and refactor pass.** Bring the project's Oculus VR SDK usage
   up to the latest Meta XR SDK: the `OVRPlayerController`/`OVRManager` rig, `OVRInput` in
   `ControlsManager` and `ControlsSchemes/`, `OVRScreenFade` in the fade actions, headset detection
   via `SystemInfo.deviceModel`, and the Oculus Go code paths. The old SampleFramework locomotion
   components were already stripped from the scenes (2026-11-15) because their scripts no longer
   existed. **Before starting, ask the developer for the instructions** from the Claude session that
   did this upgrade for Episode 1 on another machine. They plan to have it write a fast-track guide.

## Shelved topics (to be taken up in their own sessions)
These are deliberately undecided. Don't make assumptions that lock them in. Raise them when work
starts on the related system.

- **Dialogue tooling** *(planned as one of the first dedicated sessions)*. Options: a custom
  GraphView/GraphToolkit editor over ScriptableObject graphs, or adopting Yarn Spinner, Ink, Dialogue
  System for Unity or xNode. Also undecided: VO audio, and how graphs interoperate with scripted
  `CustomAction` beats (e.g. a `PlayConversationAction`). It must support open-world, player-initiated
  conversations and approval-gated options.
- **Relationship model depth**. Leaning toward something simpler than multiple axes, but there's no
  definitive answer. Undecided: a single approval value per NPC vs. axes, and whether approval is
  visible to the player. Design so the storage can grow from one value to several without rewriting
  callers (go through a provider/service API).
- **Save system**. Undecided: checkpoints vs. save anywhere, and which runtime state persists (story
  beats, approvals, stats, time of day, NPC positions and directives). **Requirement:** Episode 1
  choices must eventually carry over into Episode 2. That requires an import format for Ep1 save
  data (Ep1 stored choices as `PlayerData` stats, i.e. `key:value` lines in `playerdata.txt`), plus a
  sensible default when there's no Ep1 save.

## Open questions for the developer
(Answers go in the decisions log.)
1. Target hardware: Quest 2/3/Pro only? (Oculus Go paths are staying for now, per the "leave
   legacy in" decision.)
2. Are Engineer1/2 meant to remain scripted-only (no directives)? Are more crew coming?
3. Should conversations pause the ship clock? Should story beats gate on time of day?

## Decisions log
| Date | Decision | Notes |
|---|---|---|
| 2026-11-15 | Docs created from audit | No code changes made |
| 2026-11-15 | **Directives start disabled on purpose** | NPCs spawn with directives off while story scripts own them. Each NPC's scripted sequence must end with a `SetNpcComponentsActiveAction` (or similar) that re-enables directives. Not a bug |
| 2026-11-15 | **The scene copy of `MonitorNavigation` is intentional** | It exists for editing and gizmos. Edit it in the scene, *apply overrides to the prefab*, and the runtime-spawned Resources copy picks up the changes |
| 2026-11-15 | **Switch asset serialization to Force Text**: done | Its own commit. The two prefabs blocked by missing scripts were converted after the dead components were removed |
| 2026-11-15 | **Dead Oculus SampleFramework and other missing-script components removed** from 12 scenes + 2 prefabs | Full Meta XR SDK upgrade pass is TODO #5 (wait for the Ep1 session's instructions) |
| 2026-11-15 | **Story structure: one main story line** with side conversations and dynamic NPC relationships | Not parallel quest arcs |
| 2026-11-15 | **Keep all legacy Ep1 systems** (piloting, combat, flocking, splines, Oculus Go paths) | Don't delete them |
| 2026-11-15 | **Opening flow (MainMenu → IntroScene) is the developer's to set up** | Leave it alone |
| 2026-11-15 | Dialogue tooling, relationship depth, save system + Ep1 carry-over: **shelved** | See "Shelved topics" |
| 2026-11-15 | **Dialogue tooling: node graph scripting on Unity Graph Toolkit** | Second system alongside CustomActions, bridged by `ExecuteNodeGraphScriptAction` with dynamic scene inputs and exits. Dialogue nodes duplicate the existing linear/branching actions exactly. Design: [node-graph-scripting.md](node-graph-scripting.md) |
| 2026-11-16 | **Fixed `ShowLinearDialogueAction` skipping the first line's `ShowDelay` in single-line dialogues** | Changes timing of 36 Ep1 dialogues (EndScene, QuartersScene, AirlockScene, shuttle scenes). The graph node has the same fix |
