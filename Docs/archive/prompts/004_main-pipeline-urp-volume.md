# Archive 004 — `main` (Unity CLI Pipeline + URP Global Volume + Ragdoll WakeUp)

- **Date:** 2026-11-27
- **Branch:** `main` (uncommitted working tree after `20e2835`)
- **Verdict:** `REQUEST CHANGES` (0 Blockers, 1 Major, 1 Minor)

## Live Unity CLI Verification
- `unity status --format json`: `state: "ready"` (Unity `6000.3.25f1`, port `7800`)
- `unity recompile`: 0 compile errors (`groundTruth.compilationFailed: false`, `consoleErrors: 0`)
- `MainSceneBuilderWindow.BuildAndValidate()`: passed (Zenject scene validation 0 errors)
- `unity command test run --mode playmode`: **11 / 11 Passed** (`17.39s`)

## Findings
1. **MAJOR:** `Assets/_Project/Scripts/Editor/MainSceneBuilderWindow.cs:973-1012` (`CreateGlobalPostProcessVolume`) adds `Bloom`, `Tonemapping`, and `Vignette` via `profile.Add<T>(true)` without persisting them as sub-assets (`AssetDatabase.AddObjectToAsset(comp, profile)`) and without pruning `null` entries from `profile.components`. As a result, `Assets/_Project/ScriptableObjects/MainGameVolumeProfile.asset:15-18` saves `components: [{fileID: 0}, {fileID: 0}, {fileID: 0}]`, so Bloom/ACES Tonemapping/Vignette are lost on reload/build.
2. **MINOR:** Working tree still contains unrelated untracked `Assets/Tests/` (`NewTestScript.cs`) and `Assets/TutorialInfo/Icons/URP.png` LFS flag; exclude them from commit.
