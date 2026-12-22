# Node Graph Scripting (design, v1)

Status: **v1 built** (2026-11-16): runtime, Graph Toolkit editor/importer, bridge action, dialogue nodes. This is the second, visual way to author
gameplay logic (dialogue first). The existing inspector-wired `CustomAction` chains stay fully
supported and the two systems interoperate through `ExecuteNodeGraphScriptAction`.

## Goals
- Make writing dialogue easier than wiring `ShowLinearDialogueAction` / `ShowBranchingDialogueAction`
  chains by hand.
- Stay general: new node types are plain C# classes, so more of the `CustomAction` catalog can move
  over later if this works out.
- Full backwards compatibility. No existing action or scene changes behaviour.

## Building blocks

| Piece | What it is |
|---|---|
| **Graph script** | A `.nodegraph` asset in the Project window, edited with Unity **Graph Toolkit** (`com.unity.graphtoolkit`, experimental) |
| **Importer** | A `ScriptedImporter` that converts the Graph Toolkit graph into a runtime `NodeGraphScript` asset (nodes, ports, connections, scene-input and exit declarations). The player build never touches Graph Toolkit, so its API churn can only break the editor |
| **Runtime node** | A stateless, serializable C# node definition inside `NodeGraphScript` |
| **Runner** | `NodeGraphRunner`, one per execution. Holds all per-run state, so the same graph can run several times at once (unlike re-entrancy-unsafe `CustomAction`s) |
| **Bridge action** | `ExecuteNodeGraphScriptAction : CustomAction`. Starts a runner, supplies scene inputs, routes exits back into `CustomAction` chains |

Code layout: runtime in `Assets/Source/NodeGraph/`, editor code (Graph Toolkit graph and node
definitions, importer, inspector) in `Assets/Source/NodeGraph/Editor/`. No asmdefs, because the
runtime must reference `CustomAction` in `Assembly-CSharp`. EditMode tests for the runner go in a
test folder (the project's first tests).

## Execution model
- **Flow ports** (`In`, `Next`, and named outputs such as `OnStart`, `OnTimeRanOut`) decide the order
  things run in. A flow node may finish synchronously or asynchronously, through a timer, input or UI
  callback.
- **Data ports** carry values. **Value-provider** nodes have only data outputs: scene inputs,
  constants, Get Player Stat, Compare. A data input is **re-evaluated every time a node reads it**,
  with no caching.
- Each graph has one **Start** node. The runner begins there when `Run()` is called.
- **Exit** nodes end the run (see below).
- **Stop**: `NodeGraphRunner.Stop()` cancels a running graph. Pending timers and input observers are
  removed, open dialogue panels are dismissed, and no exit fires. Exposed as
  `StopNodeGraphScriptAction(Target: ExecuteNodeGraphScriptAction, NextAction)` and as a `Stop()` method
  on the bridge action.
- **Threads**: a run can have several threads, e.g. a dialogue's `OnStart` runs alongside it. Reaching
  an Exit fires it but doesn't cancel other threads. The run *finishes* when no thread is active. Flow
  is pumped iteratively, so it never grows the stack. Over 10,000 nodes run without waiting is treated
  as an infinite loop, and the graph is stopped with an error.
- Graph state is not saved. Scene changes mid-graph are out of scope, because player input (and so
  scene changes) is locked during conversations.

## Scene inputs (dynamic inputs)
- Declared once per graph as Graph Toolkit **Input variables** (blackboard). One variable, e.g.
  `Captain`, can be dropped into the graph and wired to as many nodes as needed.
- Types: `GameObject`, `Transform`, `Sprite`, `AudioClip`, `string`, `int`, `float`, `bool`. (No
  `CustomAction` input, because chains start only from exits.)
- Each input has a hidden **stable ID**. Bindings on the bridge action are keyed by that ID, so
  renaming an input in the graph keeps what was dragged into the inspector.
- **Default value**: settable in the graph, initially the C# default for the type (`null`, `0`,
  `0f`, `false`, `""`). The inspector value overrides it.
- The `ExecuteNodeGraphScriptAction` inspector lists one field per input. Inputs that were removed from
  the graph show as **orphaned**, with a Clean Up button. They never disappear silently.

## Exits (dynamic outputs)
- An **Exit** node has a `Name`. Every distinct name becomes one `CustomAction` field on the bridge
  action's inspector, keyed by a stable ID just like scene inputs. Several Exit nodes with the same
  name are the same exit.
- A graph whose exits all use the default name shows a single `OnComplete` field, matching the
  original spec.
- Rule: **new `CustomAction` chains are started only from exits.** There is no "Run CustomAction" node
  inside graphs in v1.

## Subgraphs
- A **Run Graph Script** node references another `.nodegraph`. Its scene inputs appear as data input
  ports and its exits appear as flow output ports, both rebuilt when the referenced graph changes.
- The child runs in its own runner, which the parent owns, so stopping the parent stops the child.
  Recursive references (A → B → A) are rejected at import.
- The **first** exit the child fires continues the parent down that output and stops the child, so a
  subgraph behaves like one call. A child that finishes without an exit ends that parent thread.

## v1 node set
Flow: **Start**, **Exit(Name)**, **Show Linear Dialogue**, **Show Branching Dialogue**, **Branch**
(bool data input → `True`/`False`), **Wait(Duration)**, **Sequence** (fan-out, like `MultiAction`),
**Set Player Stat**, **Send Event**, **Run Graph Script**.
Data: scene inputs, constants, **Get Player Stat**, **Compare**, **Logic** (And/Or/Not).

The runtime (slice 1) is built: `Assets/Source/NodeGraph/Core` (script asset, runner, execution, ports,
values) and `Assets/Source/NodeGraph/Nodes`. Tests live in `NodeGraph/Editor/Tests`. Run them in the open
Editor with `unity command test run --mode editor --filter NodeGraph` and `--filter ExecuteNodeGraph`.

### Dialogue nodes: behaviour parity with the CustomActions
The two dialogue nodes duplicate `ShowLinearDialogueAction` and `ShowBranchingDialogueAction`
exactly. They use the same fields, timing, input handling and events, and the same HUD panels:
- **Show Linear Dialogue**: `LockMovement`; a list of lines `{CharacterIcon, DialogueText, ShowDelay,
  ShowDuration}`; flow outputs `OnStart` (fires immediately on entry) and `OnComplete`. A trigger
  press advances a line only when `ShowDuration <= 0`. It skips `DialogueTextDismissed` when
  `OnComplete` leads straight into another linear dialogue node, so the panel stays up, as the action
  does when its `OnComplete` is another `ShowLinearDialogueAction`.
- **Show Branching Dialogue**: `Prompt`, `ProfileImage`, `ShowDelay`, `TimeLimit`, up to 4 options
  (thumbstick up/right/down/left) each with `OptionText` and a flow output, plus an `OnTimeRanOut` flow
  output.
- Every dialogue field (text, icon, delays, durations, prompt, option text, …) is a node field **and**
  an optional data input port. A wired port overrides the field, so a `Sprite` scene input can supply
  the portrait.
- Inline text only. No VO and no localization.
- Bug fixed in both systems (2026-11-15): the original action ignored the first line's `ShowDelay`
  when the dialogue had only one line.

### UI change (backwards compatible)
`MultiDialoguePanel` currently casts its event cookie to `ShowBranchingDialogueAction`. It will
instead take a neutral `ChoiceDialogueData` (prompt, image, time limit, option texts, and
select/timeout callbacks). `ShowBranchingDialogueAction` builds one of these, so the existing
action keeps working unchanged. `DialoguePanel` already takes neutral `LinearDialogueData`.

## Editor side (slice 2, built)
- **Create** a graph with *Assets → Create → ST3E2 → Node Graph Script*, and double-click it to open the
  Graph Toolkit window. Add nodes from the item library. It lists nodes by bare class name, which is why
  the editor classes live in namespace `NodeGraphEditor` with short names like `Branch` and `Wait`.
- Code: `Assets/Source/NodeGraph/Editor/`. `NodeGraphAsset` is the graph type. `NodeGraphImporter` is a
  `ScriptedImporter`. `NodeGraphBuilder` does the compiling, and live validation in the window uses the
  same builder, so it shows what an import would report. Editor nodes are in `Editor/Nodes/`.
- **Adding a node type**: write a runtime `FlowNode`/`ValueNode` in `NodeGraph/Nodes/`, then an editor
  `ScriptNode` whose `OnDefinePorts` declares ports and whose `Build()` maps them with
  `builder.Flow(this, port)` / `builder.Data(this, port)`. A `ScriptContextNode` declares its own ports in
  `DefineContextPorts` instead (its `OnDefinePorts` is sealed for the workaround below). Blocks still use
  `OnDefinePorts`.
- **Wires need exact types** (Graph Toolkit uses `IsAssignableFrom`), so int doesn't connect to float.
  `Compare` has a *Type* option, and `GetTransform` / `GetGameObject` convert between the two object types.
- **The blackboard only offers types some node port uses.** That's why `PlayAudioClip` (AudioClip,
  Transform) and the GameObject/Transform converters exist. A new scene-input type needs a node that
  consumes it.
- **Variables**: *Input* = scene input. *Local* = a named constant (its default value). *Output* isn't
  supported; use Exit nodes.
- **Constants** come from Graph Toolkit's built-in constant nodes, or from a port's inline value.
- **Fan-out**: wiring one flow output to several nodes compiles to an implicit Sequence (wire order), so
  there's no Sequence editor node.
- **Stable IDs**: Graph Toolkit 0.4 doesn't expose variable GUIDs publicly. `GraphToolkitIds` reads the
  internal `Model.Guid` by reflection, and falls back to the name (with a warning) if a package update
  breaks that. **Exit IDs are their names**: renaming an exit orphans its inspector binding, which shows
  as orphaned for re-wiring.
- **Run Graph Script**: its *Script* option takes a `.nodegraph`. Ports are generated from the child's
  inputs (port name = input ID) and exits (`exit:<name>`). The importer declares an artifact dependency
  on the child, so changing the child re-imports the parent. Ports in an *open* window refresh when the
  node is redefined, e.g. when the Script option changes or the graph reopens. Self-reference is an import
  error, and deeper recursion is caught at runtime.
- **Dialogue nodes (slice 4)** will be *context nodes*. Show Linear Dialogue holds Line blocks and Show
  Branching Dialogue holds Option blocks (max 4, validated), which is how Graph Toolkit does lists.

## Bridge action (slice 3, built)
- `ExecuteNodeGraphScriptAction` (`Monobehaviours/Actions/`). Drag a `.nodegraph` into **Script**, and the
  inspector lists **Scene Inputs** and **Exits**. Each `Initiate()` starts an independent run.
  `Stop()` / `StopNodeGraphScriptAction(Target, NextAction)` cancels every run that component started.
  Destroying the component (a scene unload) stops its runs too.
- **Input values**: object types (GameObject, Transform, Sprite, AudioClip) use the graph default while
  unassigned. Value types show the graph default, greyed out, until their **Override** box is ticked. So
  changing a default in the graph reaches every scene that didn't override it.
- **Keeping in step**: bindings sync when the inspector opens, when Script changes, and in `OnValidate`.
  Renaming an input keeps its value (stable ID). A removed input, a renamed exit, or a type change (the
  value is reset) leaves a greyed **(missing)** entry until *Clean Up Orphaned Entries*. At runtime,
  unknown or missing bindings fall back to graph defaults. An exit with no binding logs a warning.
- In play mode the inspector has **Run** / **Stop** buttons and a Running/Idle indicator.
- Binding logic: `NodeGraph/Core/NodeGraphBindings.cs`. Tests: `Editor/Tests/ExecuteNodeGraphScriptActionTests.cs`.

## Dialogue nodes (slice 4, built)
- **ShowLinearDialogue** (context) + **DialogueLine** blocks (Text, Icon, Show Delay, Show Duration).
  Ports: Lock Movement, flow outputs On Start and On Complete.
- **ShowBranchingDialogue** (context) + **DialogueChoice** blocks (Option Text, flow output On Selected).
  Ports: Prompt, Profile Image, Show Delay, Time Limit, flow output On Time Ran Out. Up to 4 choices,
  mapped to thumbstick up/right/down/left in block order. More is an error. The block is called
  `DialogueChoice` because the global `DialogueOption` class already belongs to ShowBranchingDialogueAction.
- Runtime: `NodeGraph/Nodes/DialogueNodes.cs`. Same events, timing and input handling as the
  CustomActions, and the same HUD panels. Every field is a port, read fresh each time a line or choice
  is shown.
- **Differences from the actions**, both bug fixes: (1) the first line's delay applies to single-line
  dialogues, a fix also made to the action; (2) a second trigger press during the gap before a delayed
  line doesn't skip ahead twice. That fix is in the node only, and the action still has the bug.
- `MultiDialoguePanel` now takes a neutral `ChoiceDialogueData` cookie (prompt, image, time limit,
  option texts, and select/timeout callbacks). `ShowBranchingDialogueAction` builds one, so it works
  unchanged.
- Dialogue nodes get input through `DialogueControls.Current` (default: `Service.Controls`). Tests swap
  in a fake, because touching `ControlsManager` in edit mode spawns an "Engine" GameObject in the open scene.
- Verified in play mode (Shuttlebay): two lines, then a choice, then the selected exit's CustomAction ran.
  **Placement note**: in the shuttle intro pose, the world-space HUDCanvas (0.6 m ahead) is hidden behind
  the console mesh. This affects legacy dialogue there too, so it isn't specific to graphs.
- **Rule for new nodes**: runtime node classes (`FlowNode`/`ValueNode`) must live **outside** any
  `Editor` folder (e.g. `NodeGraph/Nodes/`). Editor-folder code isn't in player builds, so a graph that
  uses an editor-only runtime node would lose it in the build.

## Node appearance in the graph window
Two editor-only attributes, applied by `NodeGraphViewStyler` (`NodeGraph/Editor/NodeGraphViewStyler.cs`):
- `[MultilinePorts("Text")]` on a node or block class makes those string ports' inline values wrapping,
  auto-growing multi-line text boxes. Enter inserts a line break, which the dialogue panel shows. Used on
  DialogueLine.Text, ShowBranchingDialogue.Prompt and DialogueChoice.OptionText.
- `[NodeWidth(460)]` sets a node's width, and lifts Graph Toolkit's 70 px cap on port labels so
  "On Complete" isn't truncated. Used on both dialogue nodes.

Graph Toolkit 0.4 has no public hook for port or node UI. The styler finds open graph windows (polled
once a second) and re-styles matching elements every 250 ms, because Graph Toolkit rebuilds port UI
whenever a node is redefined. Ports and nodes are matched through the public `IPort`/`Node` API; only the
window type name and the views' `PortModel`/`Model` properties are looked up by name. If a package update
renames those, styling silently stops and nothing else breaks.

## Graph Toolkit 0.4.0-exp.2 workarounds
**Duplicating or pasting a context node** (Cmd+D on ShowLinearDialogue / ShowBranchingDialogue).
`UserContextNodeModelImp.OnDefineNode` overrides `ContextNodeModel.OnDefineNode` without calling base,
and the base method is what re-parents and defines a context's blocks. Without the workaround:
- the copy's blocks have no ports. Import reports `Internal: port 'Text' not found on DialogueLine`.
  Ports added to a block class in code also never reach existing blocks;
- the copy's blocks still belong to the clone's temporary context. Deleting the copy throws
  `NullReferenceException` in `ContextNodeModel.InsertNullReferencesWhileHasMissingTypes`, or
  `ArgumentException: blockNodeModel`.

`ScriptContextNode.OnDefinePorts` does the base method's job. For each block it calls
`GraphToolkitWorkarounds.ReparentBlock` (sets the block model's `m_ContextNodeModel` by reflection) and
then `block.DefineNode()`. Graphs saved with a broken copy repair themselves on load. **When upgrading
Graph Toolkit**, check whether the package fixed this (duplicate a dialogue node, then delete the copy),
then remove the workaround. If the internals move, it logs one warning and does nothing.

## Deferred to v2
- Highlighting the active node in the editor during play mode.
- Graphs running without a scene owner (open-world NPC conversations via
  `CharacterConversationData`).
- Any bridge for calling `CustomAction` chains mid-graph and waiting for them.

## Build order
1. Runtime: `NodeGraphScript` data, runner, Start/Exit/Branch/Wait/stat/event/constant nodes, tests.
2. Editor: install Graph Toolkit, the graph and node definitions, the importer.
3. `ExecuteNodeGraphScriptAction` + custom inspector (dynamic inputs/exits, orphans) + Stop action.
4. Dialogue nodes + the `MultiDialoguePanel` refactor. Verify in the Shuttlebay intro.
5. Run Graph Script (subgraphs).
