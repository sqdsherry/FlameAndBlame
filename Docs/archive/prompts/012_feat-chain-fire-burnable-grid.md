# 012 — Review of `feat/chain-fire-burnable-grid` (`3ed073c`)

- **Дата:** 2026-11-29
- **Ветка / Коммит:** `feat/chain-fire-burnable-grid` (`3ed073c`, от `main` `22e612b`)
- **Роль:** Reviewer (`unity-gamejam-reviewer`)
- **Вердикт:** `REQUEST CHANGES` (`1 BLOCKER`, `1 MAJOR`, `1 MINOR`)

---

## 1. Что проверено и прошло

- **Гит и `.meta`:** ветка отведена от актуального `main` (`22e612b`), в коммите `3ed073c` нет правок `Docs/`. `.meta`-целостность по `Assets/` — `missing: 0`, `orphaned: 0`.
- **Архитектура цепного пожара и сетки (`BurnableStructureBlock : IFireTarget`):**
  - `BurnableStructureBlock` регистрируется в `IFireRegistry`, использует статический `HeatOverlapBuffer` и `Physics.OverlapSphereNonAlloc` (0 аллокаций в hot path), уважает `maxActiveFires = 14` и `extinguishedImmunityDuration = 40 с`, не имеет лишних `PointLight` и ограничивает обломки до `3` штук (`maxParticles = 36`).
  - При тушении горящего блока водой сначала гасится пламя без мгновенного обрушения на том же кадре; при обрушении топором (`firebreak`) огонь сразу снимается с `IFireRegistry`.
  - Несущий каркас балок `Floor2_Beam_*` не даёт софтлока при обрушении модульных панелей 2-го этажа.
- **Unity CLI (`6000.3.25f1`):** `unity recompile` — `0` ошибок, `BuildAndValidate()` — `0` ошибок Zenject, `build run --target StandaloneWindows64 --dry-run` — `valid: true`, `groundTruth.consoleErrors: 0`.

---

## 2. Найденные проблемы (`REQUEST CHANGES`)

### BLOCKER
1. **Падает PlayMode-тест `WaterSpray_BuildsPressure_AppliesRecoil_And_ExtinguishesFire` (`17 / 18 Passed, 1 Failed`, и `0 / 1` в изолированном прогоне):**
   - `VerticalSlicePlayModeTests.cs:100-106`: `Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None).FirstOrDefault(f => f.IsBurning && f.Position.y < 1.5f)` после пересборки сцены выбирает `FireNode_3` (`(7.5, 0.45, 12.2)` в котельной), а расчёт `playerPos = targetFire.Position - Vector3.forward * 2.5f + Vector3.up * 0.9f` ставит игрока в `(7.5, 1.35, 9.7)` — внутрь коллайдера стены `Wall_North_1F_E` (`X = 7.2..14.0, Z = 9.525..9.975`), которая блокирует струю воды.

### MAJOR
1. **В рабочем дереве остаются незакоммиченные `Docs/TDD.md`, `.idea/` и `Assets/TutorialInfo/Icons/URP.png`:** не включать `.idea/` и `URP.png` в коммиты; решить с пользователем, куда фиксировать обновление `Docs/TDD.md`.

### MINOR
1. В `VerticalSlicePlayModeTests.cs:669` `WaterSpray_BuildsPressure_AppliesRecoil_And_ExtinguishesFire` проверяет `Count(f => f.IsBurning)` только по `FireNode`, но при выборе открытого `FireNode_1` (`name == "FireNode_1"`) это не мешает.
