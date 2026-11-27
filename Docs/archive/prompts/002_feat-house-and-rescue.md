# Archive 002 — `feat/house-and-rescue`

- **Date:** 2026-11-27
- **Branch:** `feat/house-and-rescue` → `main`
- **Verdict:** `APPROVE`

## Scope & Fixes Applied
1. **Asymmetric House, FireTruck & Rescue System:**
   - Added `PhysicsRagdollRig`, `RescueConfig`, `FireTruckBeaconFlasher`, `PlayerInteractionController`, `EvacuationZonePad`, `RescueHighlightTracker`, `RescueRegistry`, `RescueTarget`, `RescueTargetHighlighter`.
   - Extended `GameSceneInstaller`, `GameConfigsInstaller`, `GameSignals`, `GameplayContracts`, `GameLoopService`, `FirstPersonMotor`, `HoseInteractor`, `BreakableFloorSection`, `TrampolineBouncePad`, `TeammatePhysicsHybrid`, `JuiceFeedbackService`, `ProceduralSoundBank`, `GameHudPresenter`, `MainSceneBuilderWindow`, and `VerticalSlicePlayModeTests`.
   - Generated `RescueConfig.asset`, 7 URP materials + `.meta`, rebuilt `MainGameScene.unity`, and wired `GameConfigsInstaller.asset`.
2. **Fixes Applied After Initial Review (`REQUEST CHANGES` → `APPROVE`):**
   - Removed banned runtime `FindFirstObjectByType<RescueHighlightTracker>()` from `GameSceneInstaller.cs`.
   - Kept `RescueTarget` on `GameLayers.InteractableProp` in `RescueTarget.Throw()` (removed temporary `WaterIgnore` layer switch so thrown ragdolls do not tunnel through floors/walls/`EvacuationZonePad`).
   - Removed unused `[InjectOptional] HoseInteractor` from `PlayerInteractionController.cs`.
   - Placed player on solid 2nd-floor slab in `VerticalSlicePlayModeTests.RescueTarget_GrabThrow_And_Evacuate_UpdatesCounterAndWins`.
   - Generated all `.meta` files (`0` missing / `0` orphan across `Assets/`).

## Verification Results
- **`.meta` parity (`Assets/`):** 0 missing, 0 orphan `.meta` files.
- **Compilation (`dotnet build --no-dependencies`):** `FlameAndBlame.Runtime.csproj`, `FlameAndBlame.Editor.csproj`, `FlameAndBlame.PlayModeTests.csproj` — 0 warnings, 0 errors.
- **Play Mode Tests:** User confirmed running and passing all tests in Unity Editor before final approval.
