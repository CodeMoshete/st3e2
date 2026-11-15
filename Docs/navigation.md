# Node-Based Navigation

Source: `Monobehaviours/Navigation/`, `CharacterBehavior/Systems/NodeNavigationSystem.cs`,
`CharacterBehavior/Components/NodeNavigationComponent.cs`, `PersistentServices/NavWorldManager.cs`.

## Data model

```
NavWorld (WorldID: NavWorldID)                    e.g. Resources/NavWorlds/MonitorNavigation.prefab
 └ NavNetwork (NetworkName)                       e.g. MonitorDeck1 / MonitorDeck2 / MonitorDeck3
    └ NavNode (GameObject name = node id)
        Links: List<NavNodeLink{DestinationNode}>  (directed! add links both ways for two-way travel)
        TriggerRadius         arrival radius for intermediate nodes (the final node uses 0.1 sq. units)
        ExitNodeTag           non-empty = an exit/portal node linking to other networks (e.g. "LeftTurbolift")
        ArrivalAction         CustomAction run when an NPC reaches this node
        PerformActionsOnlyIfFinalDestination
        CaptureCharactersForAction   enqueue the arriving NPC in CharactersInQueue (MUST be released later)
        DisableNavigationOnArrival   stop the NPC (navigation is re-enabled by an action later)
        IsSingleOccupant      NPCs queue to use this node
        Attributes: List<{Name, bool Value}>   runtime flags such as "occupied" / "ElevatorUp"
```

- Node identity is the **GameObject name**, and lookups are by name within a network. Names must be
  unique per network.
- Node children usually hold that node's ArrivalAction tree, such as sit → animate → wait → release.

## Runtime ownership

- `NavWorldManager` (Resources prefab, DontDestroyOnLoad) loads a world prefab from
  `NavIdPrefabMap` (`Monitor → "NavWorlds/MonitorNavigation"`). Adding a new location means adding a
  `NavWorldID` enum value and a map entry.
- `NavWorld.SetActiveNetworkByName` deactivates the old network GameObject, activates the new one, and
  fires `CurrentNavNetworkChanged(networkGOName)`.
  - Heads-up: it sends `ActiveNetwork.name` (the **GameObject** name), while
    `NodeNavigationSystem.OnNavNetworkChanged` compares that against `NavComponent.CurrentNavNetwork`
    (the **NetworkName**). They currently match (`MonitorDeckN`). Keep them identical.
- Networks that aren't active are `SetActive(false)`, but their nodes are still used for off-screen
  simulation, since positions are just transforms.

## Pathfinding: `NavNetwork.Navigate(source, dest)`

A recursive, exhaustive, depth-first search with path duplication and pruning. Paths longer than the
current best are pruned, and so are paths that reach an already-seen node with a longer length. It
returns `Queue<NavNode>` including the source. Distances are **squared** link lengths, so the cost
metric isn't true distance and it favours many short hops. Fine for current network sizes (56–114
nodes), but it's not A*.

Cross-network: `NavWorld.Navigate(srcNet, srcNode, dstNet, dstNode)`
1. path from the source to the **closest exit node** in the source network,
2. take that exit node's `ExitNodeTag`,
3. path from the exit node with the **same tag** in the destination network to the destination,
4. concatenate.

So turbolifts on different decks are paired by tag (`LeftTurbolift` ↔ `LeftTurbolift`). Only
single-hop network transitions are supported. Deck1 → Deck3 works because every deck has both tags
and the trip teleports straight there.

## NodeNavigationSystem (per frame, per character)

- It needs `IsNavigationEnabled && FinalDestination != null`.
- When the NPC reaches the queue head, it dequeues and runs the `ArrivalAction` (subject to flags). It
  may capture the NPC or disable its navigation.
- At an exit→exit transition, it teleports the NPC to the next network's exit node, switches
  `CurrentNavNetwork`, and re-evaluates view visibility. This is how NPCs ride turbolifts between
  decks.
- Movement:
  - **View visible** (the NPC is on the player's deck): it turns toward the target at `TurnRate`
    (70°/s), walks forward at `WalkRate` (1 m/s) scaled by facing, sets the `walking` anim bool, and
    snaps Y to the ground with a raycast on layer `Teleport`.
  - **Not visible**: it moves in a straight line, with no animation and no raycast.
- On arrival at the final node: `FinalDestination = null`, `walking = false`, the
  `OnFinalDestinationReached` callback fires once.

## Authoring tips

- Gizmos: red lines are links, green circles are TriggerRadius (`NavNetwork.OnDrawGizmos`).
- The `MonitorNavigation` prefab is edited through its instance in each deck scene, which is kept
  there for editing and gizmos. **Apply overrides to the prefab**, because the game spawns its own
  copy from Resources at runtime and unapplied scene edits are ignored.
- Debug: `CharacterEntity` has inspector toggles `CalculateNewPath` + `DestNetworkName`/`DestNodeName`,
  `EvaluateDirectives`, and `ShowView`.
- Node naming: purposeful nodes use `MD<deck>_<area>_<thing>`, e.g. `MD2_mh_center_seat (2)`,
  `MD1_br_helm`. Corridor and waypoint nodes are `Node (N)`. See [scenes-and-content.md](scenes-and-content.md).
