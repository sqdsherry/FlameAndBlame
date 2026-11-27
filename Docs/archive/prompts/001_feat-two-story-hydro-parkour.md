# Archive 001 — `feat/two-story-hydro-parkour`

- **Date:** 2026-11-27
- **Branch:** `feat/two-story-hydro-parkour` → `main`
- **Verdict:** `APPROVE`

## Summary of Scope & Commits
1. **`49faa28`** — `Update agent skills, docs, and 2-floor vertical slice mechanics`
   - Added `Docs/GDD.md`, `Docs/TDD.md`, `Docs/REVIEW_LOG.md`, updated `.agents/skills/` (`unity-gamejam-architect`, `unity-gamejam-reviewer`).
   - Added `BreakableFloorSection`, `ClimbableLadder`, `TrampolineBouncePad`, `TriggerZoneRelay`.
   - Extended `FirstPersonMotor` (Hydro-Jump impulse damping, `LaunchExternal`, ladder climbing, `PlayerLandedSignal` with zero fall damage, `BreakableFloorSection` impact damage), `TeammatePhysicsHybrid` (ground-loss tumble detection over breached floors, 12m recovery raycast), `TeammateAIController` (reachable-first `NavMesh.CalculatePath` target selection), `JuiceFeedbackService` / `ProceduralSoundBank` / `CameraJuiceController` (landing dip, boing/wood-break/hard-land procedural clips + `Dispose`), `MainSceneBuilderWindow`, and `VerticalSlicePlayModeTests`.
2. **`2104a77`** — `Rebuild MainGameScene with 2-floor parkour materials and assets`
   - Rebuilt `Assets/_Project/Scenes/MainGameScene.unity`, added 5 URP materials (`Mat_Asphalt`, `Mat_BeaconBlue`, `Mat_BreakableWood`, `Mat_EvacPadYellow`, `Mat_TrampolineBlue`) + `.meta`, updated `Assets/Settings/Mobile_RPAsset.asset`.
3. **`9aab04d`** — `Fix NavMeshPath field initializer in TeammateAIController`
   - Fix for runtime crash reported from Unity Console:
     - `UnityException: InitializeNavMeshPath is not allowed to be called from a MonoBehaviour constructor (or instance field initializer), call it in Awake or Start instead. Called from MonoBehaviour 'TeammateAIController' on game object 'Teammate_Bob'.`
     - `NullReferenceException` in `TeammateAIController.PickTarget()` (`NavMesh.CalculatePath`).
   - Moved `new NavMeshPath()` initialization from field initializer to `Awake()` with `_pathCache ??= new NavMeshPath()` guard in `PickTarget()`.
4. **Review & Merge Prep (`Docs/GDD.md`, `Docs/REVIEW_LOG.md`, `Docs/archive/prompts/001_feat-two-story-hydro-parkour.md`)**
   - Committed user's `Docs/GDD.md` update (`EvacuationZonePad`, asymmetric 2-story house, rescue targets overview), updated review ledger, and merged `--no-ff` into `main`.

## Verification Results
- **`.meta` parity (`Assets/`):** 0 missing, 0 orphan `.meta` files.
- **Compilation (`dotnet build --no-dependencies`):** `FlameAndBlame.Runtime.csproj`, `FlameAndBlame.Editor.csproj`, `FlameAndBlame.PlayModeTests.csproj` — 0 warnings, 0 errors.
- **Zenject / Physics / Build:** All 3 new signals (`PlayerLandedSignal`, `TrampolineBounceSignal`, `FloorBreachedSignal`) declared in `GameSceneInstaller` and unsubscribed in `JuiceFeedbackService.Dispose()`; 3 new `AudioClip`s destroyed in `ProceduralSoundBank.Dispose()`; `NonAlloc` buffers used in `BreakableFloorSection` and `TrampolineBouncePad`; `MainGameScene.unity` enabled at index `0` in `EditorBuildSettings.asset`.
- **Unity Editor / MCP:** Unavailable (`ECONNREFUSED localhost:6400`) during final merge; live Play Mode re-run after `9aab04d` pending in Unity Editor.
