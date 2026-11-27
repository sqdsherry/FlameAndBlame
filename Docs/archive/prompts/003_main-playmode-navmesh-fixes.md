# Archive 003 — `main` (PlayMode & NavMesh Fixes)

- **Date:** 2026-11-27
- **Branch:** `main` (uncommitted working tree after `5dbbc34`)
- **Verdict:** `APPROVE` (pending human Play Mode playthrough; automated PlayMode 11/11 passed)

## Summary of Coder Fixes Reviewed
1. `Assets/_Project/Scripts/Rescue/RescueTargetHighlighter.cs`: added idempotent `EnsureInitialized()` called from both `Awake()` and `SetHighlight(...)` (fixes `ArgumentNullException: Parameter name: dest` when called from `RescueTarget.Awake()`).
2. `Assets/_Project/Scripts/Editor/MainSceneBuilderWindow.cs`:
   - `BakeNavMesh` now creates/updates `Assets/_Project/Scenes/MainGameScene/NavMesh-Environment.asset` (+ `.meta`) and binds `m_NavMeshData` via `SerializedObject` (fixes missing NavMesh in `PlayerWithTests`).
   - `PlayerInteractionController` references serialized via `SerializedObject` + `EditorUtility.SetDirty`.
   - `Crate_Stair_1..3` moved onto flat landings at bottom/top of East Wing stairs (removes $76 false damage at startup).
3. `Assets/_Project/Scripts/Player/FirstPersonMotor.cs`: added finite-guarded `SetLookDirection(Vector3 worldForward)`.
4. `Assets/_Project/Scripts/Player/PlayerInteractionController.cs`: added `GetComponentInChildren<Camera>()` fallback in `Awake()`.
5. `Assets/_Project/Scripts/Core/PhysicsRagdollRig.cs`: `ApplyRagdollImpulse` updates `torsoBody.linearVelocity` directly clamped to `MaxSafeSpeed` (`22f`).
6. `Assets/_Project/Scripts/Rescue/RescueTarget.cs`: `LaunchFromTrampoline` checks `!ragdollRig.IsRagdollActive`; `Throw` keeps `GameLayers.InteractableProp`.
7. `Assets/_Project/Tests/VerticalSlicePlayModeTests.cs`: updated camera aiming via `SetLookDirection` and valid line-of-sight/placement in `WaterSpray_*`, `DropHose_*`, `RescueTarget_GrabThrow_*`, `RepoHighlight_*`.

## Verification Results
- **`.meta` parity (`Assets/`):** 0 missing, 0 orphan `.meta` files.
- **Compilation (`dotnet build --no-dependencies`):** `FlameAndBlame.Runtime.csproj`, `FlameAndBlame.Editor.csproj`, `FlameAndBlame.PlayModeTests.csproj` — 0 warnings, 0 errors.
- **Unity Validation & Automated PlayMode (`TestResults.xml`):**
  - `Edit -> Zenject -> Validate Current Scene`: reported 0 errors by Coder.
  - `VerticalSlicePlayModeTests`: **11 / 11 Passed** (`16.44s`, 0 Failed).
- **Human Play Mode Test:** Pending (user noted they have not manually played the rebuilt scene yet).
- **Working Tree Cleanup Note:** Exclude/revert Unity UI side-effects before commit (`ProjectSettings/ProjectSettings.asset`, `Assets/Tests/`, `Assets/TutorialInfo/Icons/URP.png`).
