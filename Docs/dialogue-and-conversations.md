# Dialogue & Conversations

## What works today (Episode 1-style scripted dialogue)

### `ShowLinearDialogueAction`
- `Dialogues[]` entries `{CharacterIcon (Sprite), DialogueText, ShowDelay, ShowDuration}`.
- Each line is sent as `EventId.ShowDialogueText` with a `LinearDialogueData` cookie, and
  `DialoguePanel` (on HUDCanvas) displays it with a TextReveal typewriter, the icon and a ping effect.
- It advances on a `ShowDuration` timer, or on a trigger press when `ShowDuration <= 0`.
- The first line's `ShowDelay` is honoured even for single-line dialogues. Before the fix on
  2026-11-16 it was skipped, which changed the timing of 36 Episode 1 dialogues.
- `LockMovement` registers an empty touchpad observer, which swallows thumbstick input.
- When done it sends `DialogueTextDismissed` (unless `OnComplete` is another linear dialogue, so the
  panel stays up) and then calls `OnComplete`.
- There's no speaker name, voice audio, NPC animation or look-at hook. Those would be separate actions.

### `ShowBranchingDialogueAction` + `MultiDialoguePanel`
- `Prompt`, `ProfileImage`, `Options[] {OptionText, OnSelected}`, an optional `TimeLimit` +
  `OnTimeRanOut`, and `ShowDelay`.
- `MultiDialoguePanel` maps up to 4 options to the thumbstick up/right/down/left. A hold fills a
  selection meter (`SELECT_FILL_TIME` 1 s), and it supports a countdown timer.
- On select: `ChoiceDialogueDismissed`, then `Options[i].OnSelected.Initiate()`.
- Branch consequences are just more actions, typically `SetPlayerStatAction`, which is how Ep1 did
  "choices matter".

### Node graph dialogue
The graph nodes **ShowLinearDialogue** and **ShowBranchingDialogue** do the same as the two actions, through the same
panels. See [node-graph-scripting.md](node-graph-scripting.md). `MultiDialoguePanel` takes a `ChoiceDialogueData` cookie.

### UI
`Resources/HUDCanvas.prefab` = `HUDLogic` (trigger prompt, prompt text, debug panel) + `DialoguePanel` +
`MultiDialoguePanel` + `HUDBehavior`. It uses legacy `UnityEngine.UI.Text`, not TextMeshPro.

## Unfinished: the NPC conversation system (Dec 2024 skeleton)

Files: `CharacterBehavior/CharacterConversations/ConversationCondition.cs`,
`CharacterConversation.cs` (an empty MonoBehaviour), `Components/CharacterConversationComponent.cs`,
`Systems/CharacterConversationSystem.cs`, `ScriptableObjects/.../CharacterConversationData.cs`, and the
empty folder `Resources/Conversations/Captain/`.

```
CharacterConversationData (SO)
  Conditions: ConversationCondition[]
     AndWithPrevious, OrWithPrevious, ConditionGroup (unused), Category (PlayerStat|CurrentArea|TimeOfDay),
     Comparison (Equals|GreaterThan|GreaterThanEqualTo|LessThan|LessThanEqualTo), Key, Value (string)
  InitiationType: Player | Npc
  ConversationResourceName   presumably a Resources prefab holding the dialogue action tree
```

`CharacterConversationSystem`:
- `AddCharacter` evaluates `AllConversations` against the conditions and splits them into
  `PlayerInitiatedConversations` / `NpcInitiatedConversations`. **But `AllConversations` is never
  populated.** `CharacterEntity` has no serialized conversation list, so both lists are always empty.
- Conditions are evaluated **once, at spawn**. They're never re-evaluated as stats or time change.
- `Update`: for visible NPCs with `IsConversationsActive`, it toggles `IsInRange` when the squared
  distance to `OVRPlayerController` is ≤ 2.4 (about 1.55 m). It only logs. There's no prompt, no
  facing check and no start.
- `CurrentArea` compares the **NavWorld ID** (e.g. "Monitor") rather than a deck or room.
- It caches the player `Transform` once at system creation, so it goes stale after a scene load.
  See known-issues.

## Gaps relative to the Episode 2 goals
1. No way for the player to initiate a conversation. That needs proximity + gaze detection on an
   NPC's view collider (cf. `LookAtObjectTrigger`), a HUD prompt, and an "interact" input.
2. No conversation runtime: start or stop, pausing the NPC's directive and navigation, facing the
   player, resuming afterwards.
3. No dialogue data format beyond inspector action chains, and no node-graph editor.
4. No relationship/approval model. Player stats are a flat `string→int` bag.
5. Conditions are evaluated once and support only stat, world and time.

Design direction and open questions: [roadmap.md](roadmap.md).
