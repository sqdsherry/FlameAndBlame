# Архів 004 — `main` (Unity CLI Pipeline, URP Global Volume і пробудження реґдолу)

- **Дата** — 2026-11-27
- **Гілка** — `main` (незакомічене робоче дерево після `20e2835`)
- **Вердикт** — `REQUEST CHANGES` (0 блокувальних, 1 суттєве й 1 дрібне зауваження)

## Перевірка через Unity CLI у під’єднаному редакторі
- `unity status --format json` — `state: "ready"` (Unity `6000.3.25f1`, порт `7800`).
- `unity recompile` — 0 помилок компіляції (`groundTruth.compilationFailed: false`, `consoleErrors: 0`).
- `MainSceneBuilderWindow.BuildAndValidate()` пройшла, валідація сцени Zenject дала 0 помилок.
- `unity command test run --mode playmode` — **пройшли 11 / 11** (`17.39s`).

## Зауваження
1. **MAJOR.** `Assets/_Project/Scripts/Editor/MainSceneBuilderWindow.cs:973-1012` (`CreateGlobalPostProcessVolume`) додає `Bloom`, `Tonemapping` і `Vignette` через `profile.Add<T>(true)` без збереження як вкладених ресурсів (`AssetDatabase.AddObjectToAsset(comp, profile)`) та видалення записів `null` з `profile.components`. У результаті `Assets/_Project/ScriptableObjects/MainGameVolumeProfile.asset:15-18` зберігає `components: [{fileID: 0}, {fileID: 0}, {fileID: 0}]`. Bloom, ACES Tonemapping і Vignette втрачаються після перезавантаження чи збірки.
2. **MINOR.** У робочому дереві ще є стороння невідстежувана папка `Assets/Tests/` (`NewTestScript.cs`) і позначка LFS для `Assets/TutorialInfo/Icons/URP.png`. Виключити їх із коміту.
