# Unity Workflow (CLI, Editor driving, builds)

## Environment
- Unity **6000.3.11f1**, Built-in Render Pipeline, Linear color, active build target **Android**
  (Quest). Product "Star Trek 3 Episode 2", bundle `com.Longview.StarTrek2`.
- Packages: `com.meta.xr.sdk.all` 71.0.0, `com.unity.xr.oculus` 4.5.2, XR Management, Post Processing
  v2, Timeline, uGUI, Test Framework (no tests exist), **`com.unity.pipeline`** (lets the CLI drive the
  Editor).
- Legacy input (`UnityEngine.Input`) + `OVRInput`. `RuntimeActionBindings.json` is Meta-generated.
- **Asset serialization: Force Text** (switched from ForceBinary on 2026-11-15, commit "Switch asset
  serialization to Force Text"). Scenes, prefabs and ScriptableObjects are YAML and can be grepped and
  diffed. Exceptions: `LightingData.asset` (always binary), the JSON XR settings, the obsolete
  `NetworkManager.asset`, and two prefabs that can't save because of missing scripts (see
  known-issues). Reserializing in Unity 6 also split each scene's lighting settings into
  `Assets/Scenes/<Scene>Settings.lighting`.
- YAML is readable, but still prefer editing through the Editor. fileIDs and GUIDs are easy to get
  wrong by hand, and an open Editor won't see raw-file edits until it reimports.

## The `unity` CLI (installed at `~/.unity/bin/unity`, v1.0.0)
```bash
unity status                                   # Editor connected? state "ready"
unity command                                  # list the Editor's Pipeline commands
unity command console status --caller plugin --skill unity-cli   # compile state + error/warn counts
unity command console get --caller plugin --skill unity-cli
unity command script eval --caller plugin --skill unity-cli 'return 1+1;'
unity recompile                                # report compile errors after C# edits
```
- `script eval` runs arbitrary C# in the Editor with `UnityEditor` available. Return a string to read
  results. Game types like `NavWorld` and `CustomAction` are accessible (Assembly-CSharp).
- If the Editor is in **Safe Mode** (compile errors), `unity status` lists the errors. Fix them in C#
  first.

## Inspecting binary assets (recipes)
- **Dump a scene's action graph**: run `Docs/tools/dump-actions.cs`. Replace `ROOTFILTER` with a
  predicate on root `r`, e.g. `r.name.StartsWith("Actions")`. It prints the hierarchy, each
  MonoBehaviour and its non-default serialized fields, with object refs shown by name.
  ```bash
  sed 's/ROOTFILTER/r.name.StartsWith("Actions")/' Docs/tools/dump-actions.cs > /tmp/d.cs   # use your scratch dir
  unity command script eval --caller plugin --skill unity-cli "$(cat /tmp/d.cs)"
  ```
- **Prefabs / ScriptableObjects**: load with `AssetDatabase.LoadAssetAtPath` and iterate a
  `SerializedObject`. The same field-dumper works.
- **Other scenes**: check `SceneManager.GetActiveScene().isDirty` first, then
  `EditorSceneManager.OpenScene(path)`, inspect, and **reopen the original scene**.
- **Editing**: prefer `SerializedObject` + `ApplyModifiedProperties` or direct component edits,
  then `EditorSceneManager.MarkSceneDirty` + `SaveScene`, or `PrefabUtility.SavePrefabAsset`. Tell the
  user before saving scenes or prefabs, and review the YAML diff afterwards.

## Desktop play-testing
Enter Play mode in a deck scene (`unity command editor.playmode start`, or the Editor). Keys: WASD
move, right-mouse look, `I` trigger, `T` teleport, `Esc` back, `U` debug console, `J` toggle jobs. Jump
the clock via `Engine.OverrideTimeOfDay` + `SetTimeOfDay`. Logs are chatty: nav, directive and time
logs every in-game minute.

## Builds
Android/Quest via the Editor build settings, or `unity build <project> --target Android ...` (no build
script `executeMethod` exists yet). No CI.

## Git
- Branch `unity6` (Unity 6 upgrade); `master` is the default.
- `.gitignore` covers Library/Temp/Logs/Builds, `*.csproj` and `*.sln`. `.DS_Store` and `UserSettings/`
  are **not** ignored and show up as noise. `ST3E2-Unity.slnx` and `UserSettings/Search.index` are untracked.
- There's no Git LFS. Large binaries (FBX, PSD, textures) are committed directly.
