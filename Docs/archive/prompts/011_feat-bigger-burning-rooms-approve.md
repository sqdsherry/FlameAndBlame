# 011 — схвалення `feat/bigger-burning-rooms` (`2d0d432`)

- **Дата** — 2026-11-28
- **Гілка / коміт** — `feat/bigger-burning-rooms` (`2d0d432`, від `main` `e60e6f3`)
- **Роль** — рев’юер (`unity-gamejam-reviewer`)
- **Вердикт** — `APPROVE` (ручна перевірка користувачем у Play Mode у Unity Editor ще попереду)

---

## 1. Підтверджені виправлення й перевірки

1. **Git і `.meta`**
   - Гілку `feat/bigger-burning-rooms` створено від актуальної `main` (`e60e6f3`), коміти `021b176` і `2d0d432` не містять змін до `Docs/`.
   - `BreakableFloorSection.cs` і `ChopableBarricade.cs` разом із `.meta` видалено. Відповідність `.meta` в `Assets/` — `missing: 0`, `orphaned: 0`.
2. **Zenject і часто виконувані ділянки коду**
   - `0` синглтонів `Instance`, `static event`, `FindObjectOfType`/`FindObjectsByType`, `GameObject.Find`, `Camera.main`, `using UnityEditor`, `System.Linq` і викликів `Overlap*`/`*All` із виділенням пам’яті під час виконання.
   - `StructureCharredSignal`, `StructureCollapsedSignal` і `FireIgnitedSignal` оголошено в `GameSceneInstaller`, відписка відбувається в `JuiceFeedbackService.Dispose()`.
3. **Розширений будинок, `BurnableStructureBlock` і контрольована пожежа**
   - Отвори в кутах біля `Wall_North_1F_W/E` і `Wall_North_2F_W/E` закрито до `X = -12.0..+14.0`. Меблі поставлено рівно на підлогу та на новий `Desk_Study` (`LivingRoom_TV`, `MasterBedroom_Bed`, `Study_Monitor`). Хибні `$15` збитків на старті усунено.
   - `BurnableStructureBlock` (3 стадії, тління `_EmissionColor` на `Mat_BreakableWood`, 4 уламки з автоматичним вимкненням за `8 с`, запис у `IBlameTrackerService`) і контрольована пожежа (`startsDormant`, `HeatingUp`, охолодження водою, `maxActiveFires = 12`, `extinguishedImmunityDuration = 40 с`, 0 `PointLight` на неактивних точках) працюють штатно.
   - `7` цілей порятунку заховано в кімнатах за перегородками й дверима. `GameLayers.IsOutOfPlayableBounds` відповідає межам `48x47 м`.
4. **Unity CLI в під’єднаному редакторі (`6000.3.25f1`)**
   - `unity recompile` — `0` помилок.
   - `MainSceneBuilderWindow.BuildAndValidate()` — `0` помилок Zenject.
   - `unity command build run --target StandaloneWindows64 --output-path Builds/FlameAndBlame.exe --dry-run` — `valid: true`.
   - `FlameAndBlame.PlayModeTests` — **пройшли 16 / 16** (`18.06s`, `0` невдалих, `0` пропущених), `groundTruth.consoleErrors: 0`. Відновлено перевірку `Assert.IsTrue(sawRecoil)` і додано перевірку ліміту `maxActiveFires`.

---

## 2. Зауваження, що не блокують схвалення

- У робочому дереві залишаються незакомічені файли користувача й рев’юера: `Docs/GDD.md`, `Docs/TDD.md`, `Docs/REVIEW_LOG.md`, `Docs/archive/prompts/009..011` та артефакт LFS `Assets/TutorialInfo/Icons/URP.png`, який слід виключити з індексу.
- Ручна перевірка сцени користувачем у Play Mode у Unity Editor ще попереду.
