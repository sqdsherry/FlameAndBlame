# 009 — Review of `feat/bigger-burning-rooms`

- **Дата:** 2026-11-28
- **Ветка:** `feat/bigger-burning-rooms` (от `e60e6f3`, изменения в рабочем дереве, не закоммичены)
- **Роль:** Reviewer (`unity-gamejam-reviewer`)
- **Вердикт:** `REQUEST CHANGES` (`4 BLOCKER`, `4 MAJOR`, `3 MINOR`)

---

## 1. Запрос пользователя (Чек-лист для Ревьюера)

> Чек-лист для Ревьюера (feat/bigger-burning-rooms)
>
> Ревьюер должен провести проверку по SKILL.md и следующим критериям:
>
> Гит, .meta и Zenject-гигиена
>  Ветка feat/bigger-burning-rooms отведена от main, случайный Assets/TutorialInfo/Icons/URP.png не висит грязным, папка Docs/ не тронута Кодером.
>  Старые дублирующие классы (BreakableFloorSection.cs, ChopableBarricade.cs) чисто удалены вместе с .meta (или сведены без дублирования), нет осиротевших .meta.
>  Ноль Instance-синглтонов, ноль static event, ноль FindObjectsByType в рантайме.
>  Новые сигналы (StructureCharredSignal, StructureCollapsedSignal, FireIgnitedSignal) объявлены в GameSceneInstaller, все подписки и процедурные клипы очищаются в Dispose()/OnDestroy().
> Расширенный дом, комнаты и прятки спасаемых
>  Дом стал существенно больше (X ~ -16..+16.5, Z ~ -6..+18) и реально разбит на изолированные комнаты с дверными проёмами и коридорами (ширина коридоров >= 2.6 м, проёмов >= 1.8 м, без застреваний CharacterController), включая боковую чердачную антресоль/уровень, мостик-галерею, южный балкон над батутом и западную террасу с лестницей.
>  Спасаемые (7+ целей) спрятаны вглубь комнат за стенами/дверями/углами и не видны все сразу с порога; работают R.E.P.O.-подсветка в дыму и подбор без пробивания стен (Linecast).
>  GameLayers.IsOutOfPlayableBounds согласован с расширенным домом и двором (нахождение в северных комнатах Z = +15 не телепортирует игрока во двор).
> Прогораемые конструкции (BurnableStructureBlock) и контролируемый пожар
>  Несущий каркас (внешние стены, фундамент, колонны, окна под батут/лестницу, лестничная рампа) неразрушим.
>  BurnableStructureBlock честно проходит 3 стадии (Intact → CharredFragile с потемнением, тлеющим _EmissionColor и дымом → Collapsed с 1 удара топора/сильной струи воды/взрыва/удара сверху).
>  Целые перегородки/двери (waterCanBreakIntact == false) не ломаются водой в стадии Intact, а только остужаются; при обрушении обломки ограничены (3–4 на блок) и автоматически деактивируются по таймеру (~8 с), а событие попадает в IBlameTrackerService.
>  Контролируемое распространение огня: FireNode с startsDormant не учитываются как активные до возгорания; нагрев вызывает дым HeatingUp, вода остужает обратно в Dormant; жёсткий лимит maxActiveFires в FireConfig соблюдается; потушенные игроком очаги имеют иммунитет extinguishedImmunityDuration (сцену можно честно потушить и выиграть).
> Производительность, unity CLI и тесты
>  У Dormant сокетов нет лишних PointLight (всего активных источников света умеренное количество, без real-time теней на очагах); в горячих путях используются только *NonAlloc и кэшированные буферы.
>  Живая проверка через unity CLI пройдена: unity recompile (0 ошибок), MainSceneBuilderWindow.BuildAndValidate() (0 ошибок Zenject), unity command test run --mode playmode (100% зелёных тестов включая 3 стадии BurnableStructureBlock, контролируемое распространение/остужение огня и расширенные границы), unity command console get --level error (0 ошибок), unity command build run --dry-run (OK).

---

## 2. Найденные проблемы (`REQUEST CHANGES`)

### BLOCKER
1. **Проект НЕ компилируется (`unity recompile` → 400 Bad Request, 4 ошибки в Runtime + 1 скрытая в Editor):**
   - `FireAxeTool.cs:145` — `CS0246`: осталась ссылка на удалённый `BreakableFloorSection` (нужно заменить на `IImpactBreakable`).
   - `BurnableStructureBlock.cs:274` — `CS7036`: `new FloorBreachedSignal(transform.position)` без второго параметра `int damageDollars`.
   - `BurnableStructureBlock.cs:312` — `CS0122`: `RescueTarget.EnterRagdollTumbling(Vector3)` объявлен `private` (сделать `public` или вызывать `ApplyImpulse`).
   - `MainSceneBuilderWindow.cs` (`Loft_Access_Ramp`) — передаёт 6-й аргумент `Quaternion.Euler(0f, 0f, 34f)` в 5-аргументный `CreateStaticBox(...)` (строка `964`).
2. **`MainGameScene.unity` не пересобрана под новые структуры и пожар:**
   - В сцене до сих пор сериализованы удалённые `ChopableBarricade` (x2) и `BreakableFloorSection` (x3), нет `BurnableStructureBlock`, нет северного крыла и `DormantFireSocket`.
3. **Северное крыло замуровано старой стеной и забором + ошибки геометрии в `MainSceneBuilderWindow.cs`:**
   - `Wall_North` (`MainSceneBuilderWindow.cs:518`, `Z=9.75`, `21.5x8.0m`) полностью перекрывает проход из основного дома в `Floor1_NorthWing`/`Floor2_NorthWing` (`Z=9.5..17.5`) и накладывается на `BurnableDoor_Study` (`Z=9.75`).
   - `Fence_North` (`MainSceneBuilderWindow.cs:491`, `Z=10.2`, `28.5m`) проходит сквозь 1-й этаж северного крыла и `BurnableDoor_Boiler` (`Z=10.2`).
   - `Loft_Mezzanine_Rail` (`X=7.5, Z=14.5, size Z=5.2`) перекрывает верх рампы `Loft_Access_Ramp` (`Z=15.6`).
   - `BreakableFloor_StudyToBoiler` (`X=9.0, Z=13.5`) стоит в пустоте вне `Floor2_NorthWing` (`X=-10..+7`).
   - Дом пока занимает `X = -12..+14` (а не `X ~ -16..+16.5` по чек-листу), а проёмы у `BurnablePartition_LivingRoom` дают щели `1.3–1.4 м` (< `1.8 м`).
4. **Невозможны живые проверки `unity CLI` (`BuildAndValidate()`, `PlayMode`, `build --dry-run`)** из-за ошибок компиляции.

### MAJOR
1. **`Mat_BreakableWood.mat` без `_EMISSION`:** `MainSceneBuilderWindow.cs:237` создаёт `BreakableWood` через `CreateOrLoadLitMatWithSmoothness` без `EnableKeyword("_EMISSION")`, поэтому тлеющий `_EmissionColor` в `BurnableStructureBlock.UpdateVisualTint()` не будет светиться.
2. **`FireConfig.asset` не помечается `SetDirty` в `CreateOrLoadConfigs()`** (`MainSceneBuilderWindow.cs:181`), поэтому новые поля `Controlled Fire Spread` ещё не сохранены в `.asset`.
3. **Изменения в `Docs/` и `.agents/` + грязный `URP.png`:** в рабочем дереве изменены `Docs/GDD.md`, `Docs/TDD.md`, создан `Docs/TRAILER_DOC.md`, изменена `.agents/skills/unity-trailer-director/SKILL.md`, и висит `M Assets/TutorialInfo/Icons/URP.png`.
4. **Неполные тесты пожара и `BurnableStructureBlock` в `VerticalSlicePlayModeTests.cs`:** тест `ControlledFireSpread_...` не проверяет запрет возгорания при `ActiveFireCount >= maxActiveFires` и иммунитет `extinguishedImmunityDuration`, а тест `BurnableStructureBlock_ThreeStages_...` не проверяет неразрушимость `Intact` перегородки водой и авто-деактивацию обломков.

### MINOR
1. `FireNode.OnWaterHit()` проигрывает `steamParticles` даже для `Dormant`/`Extinguished` сокетов без нагрева.
2. В коде всё ещё остаётся старый `GameLayers.Teammate` / `HydrantConfig.teammateImpulse` (наследуется с прошлой ветки).
3. `BurnableStructureBlock` проверяет обрушение стоящих спасаемых только в `DropStandingRescueTargets()`, но при `Awake` деактивирует `debrisPieces` без сброса `isKinematic` перед запуском (нормально при `isKinematic = false` на префабе-генераторе).
