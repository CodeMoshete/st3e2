# ST3E2 Documentation Index

These docs come from a full read of `ST3E2-Unity/Assets/Source` plus live inspection of the binary
scenes and prefabs through the Unity Editor (Nov 2026). They describe how the code **actually
behaves**, and call out where that differs from the design intent.

| Doc | Read it when you're working on… |
|---|---|
| [architecture.md](architecture.md) | Anything. Covers services, the update loop, events, persistence, and how scenes, decks and NPCs relate |
| [scripting-system.md](scripting-system.md) | Triggers, CustomActions, authoring gameplay sequences, the full action catalog |
| [navigation.md](navigation.md) | NavWorld/NavNetwork/NavNode, pathfinding, cross-deck travel, node arrival actions |
| [characters-and-directives.md](characters-and-directives.md) | NPC entities and views, the time-of-day clock, directive scheduling |
| [dialogue-and-conversations.md](dialogue-and-conversations.md) | The current dialogue actions and UI, plus the unfinished conversation system |
| [node-graph-scripting.md](node-graph-scripting.md) | The visual node-graph scripting system (Graph Toolkit), `ExecuteNodeGraphScriptAction`, graph dialogue nodes |
| [story-flow.md](story-flow.md) | How story progression works today, and the scene-decoupled story direction |
| [scenes-and-content.md](scenes-and-content.md) | Scene inventory, deck ↔ scene mapping, characters, directive assets, node naming |
| [unity-workflow.md](unity-workflow.md) | The Unity CLI, inspecting binary assets, Editor recipes, builds, desktop testing |
| [known-issues.md](known-issues.md) | Bugs and fragilities found during the audit. Check here before debugging |
| [roadmap.md](roadmap.md) | Planned systems (relationships, open-world dialogue, story graph), open questions, decisions log |

`tools/` holds reusable C# snippets for `unity command script eval`, such as dumping a scene's action
graph.

## Glossary

- **Action / CustomAction**: a MonoBehaviour "node" with `Initiate()`. It chains to other actions
  through inspector fields such as `NextAction`, `OnComplete` and `OnDone`.
- **Trigger**: a component that calls `Initiate()` on actions when something happens, such as an area
  entered, a look-at target or scene start.
- **Provider**: a design concept for value-supplying nodes. **No provider classes exist in code yet.**
- **NavWorld**: a whole navigable location, e.g. the Monitor. Enum `NavWorldID`.
- **NavNetwork**: one connected graph within a world. On the Monitor, one per deck/scene.
- **Exit node**: a NavNode with an `ExitNodeTag`, such as `LeftTurbolift`, that connects networks.
- **Entity / View**: the persistent logical NPC (`CharacterEntity`) and its visual prefab, which is
  loaded on demand.
- **Directive**: a scheduled "go to node X and do its thing for N seconds" behaviour.
- **Context area**: a weighted group of directives, such as "Mess hall morning shift".
