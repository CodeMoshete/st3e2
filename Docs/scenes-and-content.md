# Scenes & Content Inventory

## Build scenes (EditorBuildSettings order)
| # | Scene | Role |
|---|---|---|
| 0 | `MainMenuScene` | Start menu. `LoadNextSceneAction` → `"IntroScene"`, which is **not in the build list** (Ep1 leftover? see roadmap questions) |
| 1 | `MonitorBridgeScene` | **Deck 1**: bridge, conference room, captain's ready room/side computers (`MD1_br_*`, `MD1_conf_*`, `MD1_cc_*`) |
| 2 | `MonitorCrewDeckScene` | **Deck 2**: crew quarters ×8 (`MD2_br_*` = bedroom), mess hall (`mh`), sickbay (`sb`), transporter (`tp`), bathrooms, holodeck, security, armory |
| 3 | `MonitorShuttlebayScene` | **Deck 3**: engineering upper/lower (`MD3_eng_*`), shuttle bay (`MD3_sb_*`), engineering lift, ladder |

Other scenes in `Assets/Scenes/` that aren't in the build: `IntroScene`, `EndScene`, `Main`,
`AirlockScene`, `QuartersScene`, `ShuttleScene`, `ShuttlePilotingScene`, `FleetTestingScene`,
`3DImageViewer`, `HolodeckWallBaking`, and `TestScene/`. These are mostly Ep1 or test scenes.

## Common root objects in a deck scene
`Engine` (Engine + UpdateManager), `OVRPlayerController` (Meta rig, `CenterEyeAnchor` carries
`OVRScreenFade`), `HUDCanvas`, `LevelContent` (`InteractiveLevelContent`), `Actions*` (story/boot
scripts), `Interactions` (turbolifts, ladders, lifts, doors), `MonitorNavigation` (a nav prefab
instance), plus lighting, audio and geometry.

## Nav networks (in `Resources/NavWorlds/MonitorNavigation.prefab`)
| Network | Nodes | Named nodes | Links | Nodes with ArrivalAction | Exit nodes |
|---|---|---|---|---|---|
| MonitorDeck1 | 56 | 22 | 121 | 22 | Node (24) RightTurbolift, Node (25) LeftTurbolift |
| MonitorDeck2 | 114 | 75 | 238 | 55 | Node (30) RightTurbolift, Node (31) LeftTurbolift |
| MonitorDeck3 | 83 | 27 | 193 | 39 | Node (42) RightTurbolift, Node (43) LeftTurbolift |

Action types inside the nav prefab: SetNpcAnimationState 121, AlignNpcWithNode 106,
ReleaseCurrentCharacter 21, SetNavNodeAttribute 16, SetGameObjectActiveByName 16,
SetNpcComponentsActive 12, WaitAction 11, CheckNavNodeAttribute 10, InterpolateObjectByName 8,
MoveNpcOverTime 6, AdvanceNavigationQueue 6, NavigateToNode 5.

## Player turbolift convention
Each deck has `Turbolift1` and `Turbolift2` interaction areas. Using one sets the
`lastTurbolift` stat to 1 or 2. The destination scene's `StartActions` moves the player to its
`Turbolift1`/`Turbolift2` marker. This is separate from the NPC turbolift pairing by `ExitNodeTag`.

## Directive assets
- Per character (`MonitorCharacterDirectives/`): Captain, Commander, ChiefEngineer, Doctor.
- Shared (`SubDirectives/`): `MessHallMorningShift1` (everyone), `BridgeSecondaryDayActions` (Captain,
  Commander. Note `NavWorld=None` on this one, which is harmless as a shared set),
  `EngineeringDayDutyDirectives` (ChiefEngineer), `SickbayDayShift` + `BathroomActions` (Doctor).
- Example: ChiefEngineer sleeps at `MD2_br_bed (1)` 0:00–6:59 and 22:00–23:59, uses
  `MD2_br_computer` 21:00–21:59, …

## Art pipeline
`BlenderSource/*.blend` → FBX in `Assets/Models`. Textures come from `TextureSource/` PSDs, and
`ReferenceSource/` holds reference images per area (bridge, engineering, mess hall, …).
`ReferenceSource/Lunar/` and the portrait PSD template are new and uncommitted.
