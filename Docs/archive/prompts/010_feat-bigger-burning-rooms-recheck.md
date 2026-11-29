# 010 — повторне рев’ю `feat/bigger-burning-rooms` (`021b176`)

- **Дата** — 2026-11-28
- **Гілка / коміт** — `feat/bigger-burning-rooms` (`021b176`, від `main` `e60e6f3`)
- **Роль** — рев’юер (`unity-gamejam-reviewer`)
- **Вердикт** — `REQUEST CHANGES` (`2 BLOCKER`, `2 MAJOR`, `3 MINOR`)

---

## 1. Що виправлено після рев’ю `009`

- Компіляція чиста: `unity recompile` — 0 помилок, `MainSceneBuilderWindow.BuildAndValidate()` — 0 помилок Zenject, `build run --dry-run` — `valid: true`. `MainGameScene.unity` перезібрано без `BreakableFloorSection`/`ChopableBarricade`.
- `Mat_BreakableWood.mat` тепер має `_EMISSION`, а `FireConfig.asset` зберігає нові поля поширення вогню.
- У `Wall_North` і `Fence_North` зроблено проходи. `Loft_Mezzanine_Rail` звільнив верх `Loft_Access_Ramp`. `BreakableFloor_StudyToBoiler` перенесено в проріз `Floor2_NorthWing`.
- Відповідність `.meta` — `missing: 0`, `orphaned: 0`.

---

## 2. Проблеми, що залишилися (`REQUEST CHANGES`)

### BLOCKER
1. **Два невдалі PlayMode-тести у `VerticalSlicePlayModeTests.cs` (`14 / 16 Passed, 2 Failed`).**
   - `WaterSpray_BuildsPressure_AppliesRecoil_And_ExtinguishesFire` (`VerticalSlicePlayModeTests.cs:100-132`). Вибір `FireNode` з `x > 2 && x < 6` потрапляє на `DormantFireSocket_3` (вже `IsExtinguished == true`). Цикл завершується до подачі струменя (`CurrentPressure == 0f`). Крім того, з тесту видалено `Assert.IsTrue(sawRecoil)`.
   - `HydroJump_ReachesSecondFloorHeight_WithoutFallDamage` (`VerticalSlicePlayModeTests.cs:395`). На старті стабільно з’являється `$15` збитків (`Expected: 0, But was: 15`) через падіння об’єктів під час появи.
2. **`Study_Monitor` висить у повітрі, що спричиняє хибні `$15` збитків. У стіні `Z = 9.75` є наскрізні отвори в кутах (`MainSceneBuilderWindow.cs`).**
   - `Study_Monitor` (`(2.5, 4.95, 15.2)`, висота `0.55`) висить на `0.675 м` над підлогою `Floor2_NorthWing_W` (`Y = 4.0`) без стола. Через `0.371 с` (`> 0.35 с` порога в `PropImpactReporter`) він падає на підлогу й завдає `$15+` збитків на старті. `LivingRoom_TV` теж висить на `0.40 м` без тумби.
   - `Wall_North_1F_W` / `Wall_North_2F_W` закінчуються на `X = -9.8..-9.75`, а `Wall_North_1F_E` / `Wall_North_2F_E` — на `X = +11.75..+11.8`. До `Wall_NorthWing_W` (`X = -12.0`) і `Wall_NorthWing_E` (`X = +14.0`) лишаються отвори надвір завширшки `2.2 м`.

### MAJOR
1. **Тест `ControlledFireSpread_...` не перевіряє фактичне обмеження `maxActiveFires`** (`VerticalSlicePlayModeTests.cs`). Перевіряється лише `7 <= 12`. Кількість осередків треба довести до межі й перевірити, що `ApplyHeat` не запалює нову точку.
2. **Незакомічені зміни в `Docs/` (`GDD.md` і `TDD.md`) і змінений `URP.png`** залишаються в робочому дереві.

### MINOR
1. Будинок за `X` займає `-12..+14` за орієнтира `X ~ -16..+16.5` у чеклісті.
2. `FireNode.OnWaterHit()` вмикає `steamParticles` навіть для холодних осередків `Dormant`/`Extinguished`.
3. Старі символи `Teammate` залишаються в `GameLayers.cs` і `HydrantConfig.cs`.
