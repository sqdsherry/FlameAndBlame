# 009 — рев’ю `feat/bigger-burning-rooms`

- **Дата** — 2026-11-28
- **Гілка** — `feat/bigger-burning-rooms` (від `e60e6f3`, зміни в робочому дереві без коміту)
- **Роль** — рев’юер (`unity-gamejam-reviewer`)
- **Вердикт** — `REQUEST CHANGES` (`4 BLOCKER`, `4 MAJOR`, `3 MINOR`)

---

## 1. Запит користувача (чекліст для рев’юера)

> Чекліст для рев’юера (feat/bigger-burning-rooms)
>
> Рев’юер має провести перевірку за SKILL.md і такими критеріями.
>
> Git, .meta й Zenject
>  Гілку feat/bigger-burning-rooms створено від main. У Assets/TutorialInfo/Icons/URP.png немає випадкових змін. Кодер залишив папку Docs/ без змін.
>  Старі класи, що дублюють логіку (BreakableFloorSection.cs, ChopableBarricade.cs), видалено разом із .meta або об’єднано без дублювання. Непарних .meta немає.
>  Нуль синглтонів Instance, нуль static event, нуль FindObjectsByType під час виконання.
>  Нові сигнали (StructureCharredSignal, StructureCollapsedSignal, FireIgnitedSignal) оголошено в GameSceneInstaller. Усі підписки й процедурні кліпи очищаються в Dispose()/OnDestroy().
> Більший будинок, окремі кімнати й пошук тих, кого треба врятувати
>  Будинок став істотно більшим (X ~ -16..+16.5, Z ~ -6..+18) і поділений на відокремлені кімнати з дверними прорізами й коридорами (ширина коридорів >= 2.6 м, прорізів >= 1.8 м, без застрягання CharacterController). Є бічна горищна антресоль, місток-галерея, південний балкон над батутом і західна тераса з драбиною.
>  Цілі порятунку (7+) розміщено в глибині кімнат, за стінами, дверима й кутами. З порога їх усіх не видно. Працюють підсвічування в диму в дусі R.E.P.O. й перевірка стіни під час підбирання (Linecast).
>  GameLayers.IsOutOfPlayableBounds відповідає розширеним будинку й двору. Перебування в північних кімнатах на Z = +15 не телепортує гравця у двір.
> Конструкції, що прогорають (BurnableStructureBlock), і контрольована пожежа
>  Несучий каркас (зовнішні стіни, фундамент, колони, вікна для батута й драбини, пандус сходів) не руйнується.
>  BurnableStructureBlock проходить 3 стадії (Intact → CharredFragile з потемнінням, тлінням _EmissionColor і димом → Collapsed після 1 удару сокирою, сильного струменя води, вибуху чи удару згори).
>  Для цілих перегородок і дверей (waterCanBreakIntact == false) у стадії Intact вода лише охолоджує. Під час обвалу кількість уламків обмежена (3–4 на блок), вони автоматично вимикаються за таймером (~8 с), а подія потрапляє в IBlameTrackerService.
>  Контрольоване поширення вогню. FireNode зі startsDormant враховуються як активні лише після займання. Нагрівання викликає дим HeatingUp, вода охолоджує назад до Dormant. Дотримано жорсткого ліміту maxActiveFires у FireConfig. Загашені гравцем осередки отримують імунітет extinguishedImmunityDuration, тож сцену можна загасити й перемогти.
> Продуктивність, unity CLI й тести
>  Неактивні точки Dormant не мають зайвих PointLight. Загальна кількість активних джерел світла помірна, осередки не відкидають тіней у реальному часі. У часто виконуваних ділянках використовуються лише *NonAlloc і кешовані буфери.
>  Перевірку через unity CLI у під’єднаному редакторі пройдено: unity recompile (0 помилок), MainSceneBuilderWindow.BuildAndValidate() (0 помилок Zenject), unity command test run --mode playmode (100% тестів, зокрема 3 стадії BurnableStructureBlock, контрольоване поширення й охолодження вогню та розширені межі), unity command console get --level error (0 помилок), unity command build run --dry-run (OK).

---

## 2. Виявлені проблеми (`REQUEST CHANGES`)

### BLOCKER
1. **Проєкт не компілюється (`unity recompile` → 400 Bad Request, 4 помилки в Runtime й 1 прихована в Editor).**
   - `FireAxeTool.cs:145` — `CS0246`. Залишилося посилання на видалений `BreakableFloorSection`, яке потрібно замінити на `IImpactBreakable`.
   - `BurnableStructureBlock.cs:274` — `CS7036`. `new FloorBreachedSignal(transform.position)` викликається без другого параметра `int damageDollars`.
   - `BurnableStructureBlock.cs:312` — `CS0122`. `RescueTarget.EnterRagdollTumbling(Vector3)` оголошено як `private`. Зробити `public` або викликати `ApplyImpulse`.
   - `MainSceneBuilderWindow.cs` (`Loft_Access_Ramp`) передає шостий аргумент `Quaternion.Euler(0f, 0f, 34f)` у `CreateStaticBox(...)` із п’ятьма аргументами (рядок `964`).
2. **`MainGameScene.unity` ще не перезібрана для нових конструкцій і пожежі.**
   - У сцені досі серіалізовано видалені `ChopableBarricade` (x2) і `BreakableFloorSection` (x3). `BurnableStructureBlock`, північне крило й `DormantFireSocket` відсутні.
3. **Північне крило перекрито старою стіною й парканом. У `MainSceneBuilderWindow.cs` є помилки геометрії.**
   - `Wall_North` (`MainSceneBuilderWindow.cs:518`, `Z=9.75`, `21.5x8.0m`) повністю перекриває прохід з основного будинку в `Floor1_NorthWing`/`Floor2_NorthWing` (`Z=9.5..17.5`) і накладається на `BurnableDoor_Study` (`Z=9.75`).
   - `Fence_North` (`MainSceneBuilderWindow.cs:491`, `Z=10.2`, `28.5m`) проходить крізь перший поверх північного крила й `BurnableDoor_Boiler` (`Z=10.2`).
   - `Loft_Mezzanine_Rail` (`X=7.5, Z=14.5, size Z=5.2`) перекриває верх пандуса `Loft_Access_Ramp` (`Z=15.6`).
   - `BreakableFloor_StudyToBoiler` (`X=9.0, Z=13.5`) висить у порожнечі поза `Floor2_NorthWing` (`X=-10..+7`).
   - Будинок поки займає `X = -12..+14` за орієнтира `X ~ -16..+16.5` у чеклісті. У прорізах біля `BurnablePartition_LivingRoom` є шпарини `1.3–1.4 м` (< `1.8 м`).
4. **Перевірки через `unity CLI` у під’єднаному редакторі (`BuildAndValidate()`, `PlayMode`, `build --dry-run`) заблоковані помилками компіляції.**

### MAJOR
1. **`Mat_BreakableWood.mat` без `_EMISSION`.** `MainSceneBuilderWindow.cs:237` створює `BreakableWood` через `CreateOrLoadLitMatWithSmoothness` без `EnableKeyword("_EMISSION")`, тому тліючий `_EmissionColor` у `BurnableStructureBlock.UpdateVisualTint()` не світитиметься.
2. **`FireConfig.asset` не позначається через `SetDirty` у `CreateOrLoadConfigs()`** (`MainSceneBuilderWindow.cs:181`). Тому нові поля `Controlled Fire Spread` ще не збережено у `.asset`.
3. **Зміни в `Docs/` і змінений `URP.png`.** У робочому дереві змінено `Docs/GDD.md` і `Docs/TDD.md` та позначено `M Assets/TutorialInfo/Icons/URP.png`.
4. **Неповні тести пожежі й `BurnableStructureBlock` у `VerticalSlicePlayModeTests.cs`.** Тест `ControlledFireSpread_...` не перевіряє заборону займання за `ActiveFireCount >= maxActiveFires` та імунітет `extinguishedImmunityDuration`. Тест `BurnableStructureBlock_ThreeStages_...` не перевіряє, що вода не руйнує перегородку `Intact`, а уламки деактивуються автоматично.

### MINOR
1. `FireNode.OnWaterHit()` програє `steamParticles` навіть для точок `Dormant`/`Extinguished` без нагрівання.
2. У коді досі є старі `GameLayers.Teammate` / `HydrantConfig.teammateImpulse`, успадковані з попередньої гілки.
3. `BurnableStructureBlock` перевіряє падіння цілей, які стоять на блоці, лише в `DropStandingRescueTargets()`. У `Awake` він деактивує `debrisPieces` без скидання `isKinematic` перед запуском. Це працює, якщо `isKinematic = false` на префабі генератора.
