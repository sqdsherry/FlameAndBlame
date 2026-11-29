# 012 — рев’ю `feat/chain-fire-burnable-grid` (`3ed073c`)

- **Дата** — 2026-11-29
- **Гілка / коміт** — `feat/chain-fire-burnable-grid` (`3ed073c`, від `main` `22e612b`)
- **Роль** — рев’юер (`unity-gamejam-reviewer`)
- **Вердикт** — `REQUEST CHANGES` (`1 BLOCKER`, `1 MAJOR`, `1 MINOR`)

---

## 1. Що пройшло перевірку

- **Git і `.meta`.** Гілку створено від актуальної `main` (`22e612b`), у коміті `3ed073c` немає змін до `Docs/`. Відповідність `.meta` в `Assets/` — `missing: 0`, `orphaned: 0`.
- **Архітектура ланцюгової пожежі й сітки (`BurnableStructureBlock : IFireTarget`).**
  - `BurnableStructureBlock` реєструється в `IFireRegistry`, використовує статичний `HeatOverlapBuffer` і `Physics.OverlapSphereNonAlloc` (0 виділень пам’яті в часто виконуваній ділянці), дотримується `maxActiveFires = 14` і `extinguishedImmunityDuration = 40 с`, не має зайвих `PointLight` й обмежує кількість уламків до `3` (`maxParticles = 36`).
  - Під час гасіння блока водою спершу гасне полум’я без миттєвого обвалу в тому самому кадрі. Під час обвалу від сокири (`firebreak`) вогонь одразу знімається з `IFireRegistry`.
  - Несучий каркас балок `Floor2_Beam_*` запобігає блокуванню проходження під час обвалу модульних панелей другого поверху.
- **Unity CLI (`6000.3.25f1`).** `unity recompile` — `0` помилок, `BuildAndValidate()` — `0` помилок Zenject, `build run --target StandaloneWindows64 --dry-run` — `valid: true`, `groundTruth.consoleErrors: 0`.

---

## 2. Виявлені проблеми (`REQUEST CHANGES`)

### BLOCKER
1. **Не проходить PlayMode-тест `WaterSpray_BuildsPressure_AppliesRecoil_And_ExtinguishesFire` (`17 / 18 Passed, 1 Failed` і `0 / 1` в ізольованому прогоні).**
   - `VerticalSlicePlayModeTests.cs:100-106`. `Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None).FirstOrDefault(f => f.IsBurning && f.Position.y < 1.5f)` після перезбирання сцени вибирає `FireNode_3` (`(7.5, 0.45, 12.2)` у котельні). Розрахунок `playerPos = targetFire.Position - Vector3.forward * 2.5f + Vector3.up * 0.9f` ставить гравця в `(7.5, 1.35, 9.7)` усередині колайдера стіни `Wall_North_1F_E` (`X = 7.2..14.0, Z = 9.525..9.975`), яка блокує струмінь.

### MAJOR
1. **У робочому дереві залишаються незакомічені `Docs/TDD.md`, `.idea/` і `Assets/TutorialInfo/Icons/URP.png`.** Виключити `.idea/` і `URP.png` із комітів. Узгодити з користувачем, де зафіксувати оновлення `Docs/TDD.md`.

### MINOR
1. У `VerticalSlicePlayModeTests.cs:669` тест `WaterSpray_BuildsPressure_AppliesRecoil_And_ExtinguishesFire` перевіряє `Count(f => f.IsBurning)` лише для `FireNode`. За вибору відкритого `FireNode_1` (`name == "FireNode_1"`) це не заважає перевірці.
