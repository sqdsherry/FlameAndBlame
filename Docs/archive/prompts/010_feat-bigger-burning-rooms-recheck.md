# 010 — Re-review of `feat/bigger-burning-rooms` (`021b176`)

- **Дата:** 2026-11-28
- **Ветка / Коммит:** `feat/bigger-burning-rooms` (`021b176`, от `main` `e60e6f3`)
- **Роль:** Reviewer (`unity-gamejam-reviewer`)
- **Вердикт:** `REQUEST CHANGES` (`2 BLOCKER`, `2 MAJOR`, `3 MINOR`)

---

## 1. Что исправлено с ревью `009`

- Компиляция чистая (`unity recompile` — 0 ошибок, `MainSceneBuilderWindow.BuildAndValidate()` — 0 ошибок Zenject, `build run --dry-run` — `valid: true`, `MainGameScene.unity` пересобрана без `BreakableFloorSection`/`ChopableBarricade`).
- `Mat_BreakableWood.mat` теперь с `_EMISSION`, `FireConfig.asset` сохраняет новые поля распространения огня.
- `Wall_North` и `Fence_North` переделаны с проходами; `Loft_Mezzanine_Rail` освободил верх `Loft_Access_Ramp`; `BreakableFloor_StudyToBoiler` перенесён в проём `Floor2_NorthWing`.
- `.meta`-целостность: `missing: 0`, `orphaned: 0`.

---

## 2. Оставшиеся проблемы (`REQUEST CHANGES`)

### BLOCKER
1. **2 упавших PlayMode-теста в `VerticalSlicePlayModeTests.cs` (`14 / 16 Passed, 2 Failed`):**
   - `WaterSpray_BuildsPressure_AppliesRecoil_And_ExtinguishesFire` (`VerticalSlicePlayModeTests.cs:100-132`): выбор `FireNode` с `x > 2 && x < 6` попадает на `DormantFireSocket_3` (уже `IsExtinguished == true`), цикл выходит до выстрела (`CurrentPressure == 0f`). Кроме того, из теста удалён `Assert.IsTrue(sawRecoil)`.
   - `HydroJump_ReachesSecondFloorHeight_WithoutFallDamage` (`VerticalSlicePlayModeTests.cs:395`): на старте сцены стабильно появляется `$15` ущерба (`Expected: 0, But was: 15`) из-за падения пропов при спавне.
2. **Висящий `Study_Monitor` (причина фантомного `$15` урона) и угловые дыры в стене `Z = 9.75` (`MainSceneBuilderWindow.cs`):**
   - `Study_Monitor` (`(2.5, 4.95, 15.2)`, высота `0.55`) висит на `0.675 м` выше пола `Floor2_NorthWing_W` (`Y = 4.0`) без стола, падает на пол через `0.371 с` (`> 0.35 с` порога в `PropImpactReporter`) и наносит `$15+` ущерба при старте сцены. (`LivingRoom_TV` тоже висит на `0.40 м` без тумбы.)
   - `Wall_North_1F_W` / `Wall_North_2F_W` заканчиваются на `X = -9.8..-9.75`, а `Wall_North_1F_E` / `Wall_North_2F_E` на `X = +11.75..+11.8`, оставляя уличные дыры шириной `2.2 м` до `Wall_NorthWing_W` (`X = -12.0`) и `Wall_NorthWing_E` (`X = +14.0`).

### MAJOR
1. **Тест `ControlledFireSpread_...` не проверяет реальный блок по `maxActiveFires`** (`VerticalSlicePlayModeTests.cs`): проверяется только `7 <= 12`, без доведения активных очагов до капа и проверки отказа `ApplyHeat` разжигать новый сокет.
2. **Внекоммитные правки в `Docs/` (`GDD.md`, `TDD.md`, `TRAILER_DOC.md`), `.agents/` и грязный `URP.png`** остаются в рабочем дереве.

### MINOR
1. Дом по `X` занимает `-12..+14` (при ориентире `X ~ -16..+16.5` в чек-листе).
2. `FireNode.OnWaterHit()` включает `steamParticles` даже для холодных `Dormant`/`Extinguished` очагов.
3. Остаются старые символы `Teammate` в `GameLayers.cs` и `HydrantConfig.cs`.
