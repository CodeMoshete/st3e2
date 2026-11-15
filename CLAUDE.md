# ST3E2 — Star Trek 3, Episode 2 (VR story RPG)

First-person VR story-driven adventure/RPG for Meta Quest (Android), built in Unity. Part 2 of a planned
6-part series. The player is aboard the **USS Monitor**, a living starship whose crew follow
time-of-day schedules ("directives") across three decks. Solo-developer project, revived Nov 2026
after a ~2-year pause.

**Start here for any task:** read [Docs/README.md](Docs/README.md). It indexes the system docs. Then
read the doc for the system you are touching.

## Repo layout

| Path | What |
|---|---|
| `ST3E2-Unity/` | The Unity project (Unity **6000.3.11f1**, Built-in RP, Android/Quest target, Meta XR SDK 71) |
| `ST3E2-Unity/Assets/Source/` | All game C# (~10k lines, 157 files, no asmdefs, no namespaces apart from `Utils`) |
| `ST3E2-Unity/Assets/Resources/` | Runtime-loaded prefabs: characters, directives, nav world, HUD |
| `ST3E2-Unity/Assets/Scenes/` | Scenes. Build list: MainMenu, MonitorBridge, MonitorCrewDeck, MonitorShuttlebay |
| `BlenderSource/`, `TextureSource/`, `ReferenceSource/` | Source art (.blend, PSDs, reference images). Not used by the build |
| `Docs/` | Project documentation for humans and agents |

## Rules that matter

1. **Assets are serialized as Force Text** (converted 2026-11-15). Scenes, prefabs and assets are YAML,
   so you can grep and diff them. Still, **make changes through the live Editor**
   (`unity command script eval ...`) rather than hand-editing YAML while an Editor is open. Two
   prefabs are still binary because of missing scripts (see [Docs/known-issues.md](Docs/known-issues.md)),
   and `LightingData.asset` files are always binary. See [Docs/unity-workflow.md](Docs/unity-workflow.md).
2. **Drive the live Editor with the `unity` CLI** (com.unity.pipeline is installed). Run `unity status`
   first. Pass `--caller plugin --skill <skill>` on `unity command` calls.
3. **Don't change the user's open scene without restoring it.** If you open another scene to inspect
   it, check `isDirty` first, then reopen the original scene afterwards.
4. **Gameplay is authored as inspector-wired `CustomAction` chains** on GameObjects in scenes and
   prefabs. New gameplay logic should usually be a new `CustomAction` subclass, not bespoke
   MonoBehaviour logic. See [Docs/scripting-system.md](Docs/scripting-system.md).
5. **Many lookups go by string name**: nav network names, nav node names, NPC GameObject names such as
   `"MonitorCaptainEntity(Clone)"`, player stat keys and Resources paths. Renaming a node or prefab
   silently breaks scripts. Grep and inspect before renaming anything.
6. Keep one `MonoBehaviour` per file, named after its class. Player builds crash otherwise.
7. Commit only when asked. The working branch is `unity6`; `master` is main.

## Quick architecture map

- `Service` (static locator) → EventManager, TimerManager, UpdateManager, TimeOfDay, CharacterSystems,
  NavWorldManager, PlayerData, Controls, SceneActions.
- `Engine` MonoBehaviour (one per scene) owns the VR control schemes and the debug keys.
- **NavWorld** (`MonitorNavigation` prefab) = the whole ship; **NavNetwork** = one deck
  (`MonitorDeck1/2/3`) = one Unity scene. Both persist across scene loads (DontDestroyOnLoad).
- **CharacterEntity** (DontDestroyOnLoad) is the persistent logical NPC. Its **View** (the visual prefab)
  is loaded only while the NPC is on the player's active NavNetwork.
- Character systems (ECS-lite): `NodeNavigationSystem`, `CharacterDirectiveSystem`,
  `CharacterConversationSystem`, ticked by `CharacterSystemManager`.

## Desktop testing (no headset)

WASD moves, right mouse looks, `I` = trigger/interact, `T` = teleport, `Esc` = back, `U` = debug
console, `J` (with the console open) toggles jobs. Set `Engine.OverrideTimeOfDay` + `SetTimeOfDay`
in the inspector to jump the clock.
