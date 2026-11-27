# Flame and Blame — Technical Design Document (TDD)

> **Владелец документа:** Архитектор (`unity-gamejam-architect`).
> Архитектор обновляет этот документ при каждом проектировании или изменении модулей, Zenject-биндингов, физических слоёв и контрактов.

---

## 1. Стек и DI-каркас
- **Unity:** `6000.3.25f1`, URP `17.3.0`, New Input System `1.20.0` (`activeInputHandler: 1` в `ProjectSettings.asset`), `com.unity.ai.navigation` `2.0.14`, `com.unity.ugui` `2.0.0`.
- **DI:** Extenject / Zenject (`com.svermeulen.extenject`), ровно **1 `SceneContext`** на `MainGameScene.unity`:
  - `GameConfigsInstaller` (`ScriptableObjectInstaller`) — биндит `PlayerMovementConfig`, `HydrantConfig`, `FireConfig`, `TeammateConfig`, `JuiceConfig`, `RescueConfig` (с Ветки 2), `InputActionAsset`.
  - `GameSceneInstaller` (`MonoInstaller`) — поднимает `SignalBusInstaller`, объявляет сигналы `GameSignals`, биндит чистые C#-сервисы (`.AsSingle()`) и уникальные сценовые `MonoBehaviour` (`.FromInstance(...)`).
- **Сборки (`.asmdef`):** `FlameAndBlame.Runtime`, `FlameAndBlame.Editor`, `FlameAndBlame.PlayModeTests`.

---

## 2. Базовые модули в `main` (после Ветки 1 `d85625b`)

| Папка | Классы / Интерфейсы | Роль и DI-связи |
| :--- | :--- | :--- |
| `Core/` | `GameLayers`, `GameplayContracts`, `GameSignals`, `Configs`, `FireConfig`, `HydrantConfig`, `JuiceConfig`, `TeammateConfig`, `DamageService`, `GameLoopService`, `GameSceneInstaller`, `GameConfigsInstaller` | Контракты, слои `6..11`, матрица коллизий, сигнальная шина `SignalBus`, учёт `$`-ущерба, цикл сцены (курсор, рестарт `R`, победа). |
| `Player/` | `PlayerInputReader : IInputReader`, `FirstPersonMotor : IKnockbackReceiver`, `HoseInteractor` | Чтение Input System, `CharacterController` + `_externalVelocity`, Hydro-Jump, лазание по лестнице, сброс/подбор шланга. |
| `Hydrant/` | `HydrantNozzle : IInteractable`, `WaterStreamEmitter`, `RogueHoseThruster`, `HoseVisualTether` | Двухпроходный `SphereCast` воды, реактивная отдача, перегрев давления, срыв/полёт брошенного шланга, визуал шланга. |
| `Fire/` | `FireNode : IWaterInteractable, IFireTarget`, `FireRegistry : IFireRegistry` | Регистрация очагов в `FireRegistry`, тушение водой + пар, разгорание, распространение через `OverlapSphereNonAlloc`. |
| `Props/` | `PropImpactReporter`, `GasCanisterProp`, `TrampolineBouncePad`, `BreakableFloorSection`, `ClimbableLadder`, `TriggerZoneRelay` | Динамические пропы и `$`-ущерб, взрыв баллонов, уличный батут, проломные секции перекрытий с `NavMeshObstacle (carving)`, приставная лестница. |
| `Teammate/` | `TeammatePhysicsHybrid : IKnockbackReceiver`, `TeammateAIController` | Локальный AI-напарник ("Bob"), `Walking` ↔ `Tumbling` ↔ `Recovering`, контроль провала пола, выбор достижимых очагов. |
| `Juice/` | `ProceduralSoundBank`, `CameraJuiceController`, `JuiceFeedbackService` | Синтез и очистка `AudioClip`, trauma-скриншейк, landing dip и FOV boost по сигналам `SignalBus`. |
| `UI/` | `GameHudPresenter` | uGUI HUD (`LegacyRuntime.ttf`): счётчик огня, `$`-ущерб, давление, подсказка `[E]`, баннер победы. |
| `Editor/` | `MainSceneBuilderWindow` | Меню `Tools/FlameAndBlame/Build MainGameScene`: слои/матрица, SO-конфиги, URP-материалы, сборка сцены, запекание `NavMeshSurface`, `SceneContext`, `EditorBuildSettings`. |
| `Tests/` | `VerticalSlicePlayModeTests` | PlayMode-тесты бута Zenject, тушения/отдачи, шланга, тиммейта, батута, пролома пола, Hydro-Jump и рестарта `R`. |

---

## 3. Архитектура Ветки 2 (`feat/house-and-rescue`)

### 3.1 Переработка локации (`MainSceneBuilderWindow`): Не-коробочный 2-этажный дом + атмосфера
1. **Асимметричная геометрия (без коробочности и без мелкого бытового шума):**
   - **Основное крыло (Холл + Кухня, 2 этажа):** `X = -9.5 .. +5.5, Z = -5.0 .. +9.5`.
   - **Выступающее Восточное крыло (Лестничная клетка и боковой зал):** `X = +5.5 .. +11.5, Z = -2.0 .. +9.5` (ступенчатый асимметричный фасад).
   - **Западная 1-этажная пристройка-эркер с плоской террасой:** `X = -12.0 .. -9.5, Z = 0.0 .. +6.5, Y = 0..4.0` (крыша террасы доступна через боковое окно 2-го этажа и Hydro-Jump).
   - **Двусветный атриум и подвесной мостик/галерея (`Y = 3.9`):** в центре дома проём на всю высоту 2 этажей с арочными проходами, опорными колоннами, полуперегородками и **мостиком 2-го этажа**, на котором находится 1 из проломных секций (`BreakableFloor_Bridge`).
   - **Выступающий Южный балкон/козырёк (`Y = 3.9`):** `X = +1.8 .. +6.6, Z = -7.2 .. -5.0` над входом/двором — принимает прыжки с **уличного батута** (`X = +4.2, Z = -8.8`).
   - **Внешняя приставная лестница (`ClimbableLadder`)** к западному окну 2-го этажа и **заваленная огнём/баррикадами внутренняя лестница** в Восточном крыле.
   - **3 проломные секции (`BreakableFloorSection`):** `BreakableFloor_Bridge`, `BreakableFloor_West`, `BreakableFloor_East` (в реальных проёмах перекрытий).
   - **Крупные пропы и баллоны:** минимум мелкого мусора — только крупные читаемые акценты (столы/диван/шкафы/баррикады на лестнице + 3–4 `GasCanisterProp`), чтобы освободить пространство для гидро-паркура, рэгдолл-полётов и эвакуации.
2. **Вечерне-пожарная атмосфера и мигалки:**
   - Сумеречный двор (`ambientLight` тёмно-синий, приглушённый лунный `Directional Light`), умеренный `RenderSettings.fog` (`ExponentialSquared`, плотность `~0.014–0.018` для дымовой глубины без потери читаемости).
   - Внутри дома — тёплое оранжевое освещение очагов и аварийных ламп.
   - На `FireTruck`: компонент **`FireTruckBeaconFlasher`** (чередование красного и синего `Point Light` + emission-материала через `MaterialPropertyBlock`).

### 3.2 Единый физический Ragdoll (`Core/PhysicsRagdollRig.cs`)
Используется **и для `RescueTarget` (коты, дети, взрослые), и для `TeammatePhysicsHybrid` (AI-пожарный Боб)** при падениях/нокбэках:
- **Иерархия частей тела (безопасная против взрыва солвера):**
  - У гуманоидов (`Adult`, `Child`, `Teammate_Bob`): 5 физических сегментов (`Torso` — корень физики, `Head`, `Arm_L`, `Arm_R`, `Legs`), соединённых `CharacterJoint` к `Torso`.
  - У котов (`Cat`): 3 физических сегмента (`Torso`, `Head`, `Tail`), соединённых `CharacterJoint` к `Torso`.
- **Правила стабильности PhysX (Unity 6):**
  - Зазоры `0.03–0.05 м` между коллайдерами в bind-позе + в `Awake()` вызывается `Physics.IgnoreCollision(colA, colB, true)` между **всеми** парами коллайдеров одного рига.
  - На каждом `CharacterJoint`: `enableProjection = true`, `projectionDistance = 0.05f`, `projectionAngle = 10f`, `enablePreprocessing = false`, жёсткие угловые лимиты (`±35°..65°`).
  - На каждом `Rigidbody` рэгдолла: `solverIterations = 8`, `maxDepenetrationVelocity = 8f`, `angularDamping = 1.2f`, `collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic` (при активном рэгдолле), входящая скорость ограничивается (`ClampMagnitude(..., 22f)`).
- **Переключение режимов (`SetRagdollActive(bool active, Vector3 inheritVelocity)`):**
  - `active = false`: рэгдолл-`Rigidbody` становятся кинематическими, их коллайдеры выключаются, работает единый корневой `Collider` (для `NavMeshAgent` или переноски); локальные позы возвращаются в `bindLocalPos/bindLocalRot`.
  - `active = true`: корневой `Collider` выключается, рэгдолл-коллайдеры и `Rigidbody` включаются с наследованием `inheritVelocity` и целевым импульсом в `Torso`/ближайшую часть.
- **Восстановление в `TeammatePhysicsHybrid`:** в `BeginRecovery()` позиция берётся с `Torso.position`, делается `Raycast` вниз (`14 м`, `EnvironmentMask`), root переносится на пол под `Torso`, затем за `recoverDuration` все кости плавно интерполируются к `bindLocalPos/bindLocalRot`, и в `FinishRecovery()` выполняется `NavMesh.SamplePosition` + `agent.Warp`.

### 3.3 Спасаемые цели (`Rescue/`) и система взаимодействия
- **Конфиг `RescueConfig`** (`Core/RescueConfig.cs`, забинжен в `GameConfigsInstaller`):
  - Массы и сила броска по типам (`Cat` ~4.5 кг / дальний бросок `14 м/с` / скорость ходьбы `1.0x`; `Child` ~18 кг / бросок `10 м/с` / `0.88x`; `Adult` ~42 кг / бросок `6.5 м/с` / `0.72x`).
  - Радиус и угол/порог для R.E.P.O.-подсветки (`maxHighlightDistance = 24f`, `highlightFadeSpeed = 8f`, цвета подсветки и маркера).
- **Интерфейсы и реестр (`Core/GameplayContracts.cs`, `Rescue/RescueRegistry.cs`):**
  - `RescueTargetKind { Cat, Child, Adult }`
  - `IRescueTarget`: `RescueTargetKind Kind`, `string DisplayName`, `float MassKg`, `bool IsRescued`, `bool IsCarried`, `Bounds HighlightBounds`, `Vector3 CenterPosition`, `void SetHighlightWeight(float weight01)`, `void MarkRescued(Vector3 padPos)`.
  - `IRescueRegistry`: `int RescuedCount`, `int TotalCount`, `IReadOnlyList<IRescueTarget> Targets`, `void Register(IRescueTarget target)`, `void Unregister(IRescueTarget target)`, `void NotifyRescued(IRescueTarget target)`.
- **Компонент `RescueTarget.cs` (`IInteractable`, `IWaterInteractable`, `IKnockbackReceiver`, `IRescueTarget`):**
  - Состояния: `Waiting` → `RagdollTumbling` ↔ `Carried` → `Rescued`.
  - В `Waiting`: мягко стоит/дрожит на месте (при проломе пола под ним или попадании воды/толчка/батута сразу переходит в `RagdollTumbling`!).
  - В `RagdollTumbling`: летит/кувыркается под физикой; может быть отбит водой, подброшен батутом (`TrampolineBouncePad` проверяет `RescueTarget` / `PhysicsRagdollRig`!), провален через `BreakableFloorSection` или подобран игроком на `E`.
  - В `Carried`: прикрепляется к `CarryHoldPivot` игрока (слой временно `WaterIgnore`, при броске с задержкой `0.12с` возвращается в `InteractableProp`).
  - В `Rescued`: при попадании на `EvacuationZonePad` (даже если донесли в руках или смыли струёй/закинули через окно!) фиксируется на площадке у пожарной машины, переводится в безопасную сидячую позу, стреляет `RescueCountChangedSignal` и `RescueTargetSavedSignal`.
- **Единый ввод взаимодействия (`Player/PlayerInteractionController.cs`) и `HoseInteractor.cs`:**
  - `HoseInteractor` отвечает только за `HydrantNozzle` (`AttachNozzle`, `ForceDetachNozzle`, `G` — сброс шланга).
  - `PlayerInteractionController` обрабатывает клавишу `E` (`OnInteractPressed`) и `Update`-подсказку:
    - Приоритет 1: если игрок **несёт** `RescueTarget` — по нажатию `E` (если не наведён на брошенный шланг, а лучше: повторное `E` бросает спасаемого вперёд с силой по его массе, а если смотрим на `HydrantNozzle`, то тоже можно сначала бросить спасаемого по `E` и следующим `E` схватить шланг!).
    - Приоритет 2: Raycast (`3.5 м`, `InteractableMask`) находит `IInteractable` (`HydrantNozzle` или `RescueTarget`), показывает `InteractionPromptSignal`, по `E` вызывает `Interact`.
  - Модификатор скорости переноски передаётся в `FirstPersonMotor.SetCarrySpeedMultiplier(float mult)`.
- **`EvacuationZonePad.cs` (`Rescue/`):**
  - Триггерная зона у `FireTruck` (`isTrigger = true`, слой `Default`, `TriggerZoneRelay`).
  - Принимает как свободных/летящих `RescueTarget`, так и переносимого игрока с `RescueTarget` в руках (автоматически снимает с рук и спасает!).

### 3.4 R.E.P.O.-подсветка в поле зрения (`RescueTargetHighlighter.cs` + `RescueHighlightTracker.cs` + HUD)
- **URP-совместимый контур и свечение (`RescueTargetHighlighter.cs`):**
  - Для каждой визуальной части цели при сборке сцены в `MainSceneBuilderWindow` создаётся тонкая инвертированная оболочка (`OutlineShell`, масштаб `1.07x`, `Material` на `Universal Render Pipeline/Unlit` с `_Cull = 1` (Front-face culling) и ярким цветом без теней) **плюс** на основных рендерерах включается `_EMISSION` и через `MaterialPropertyBlock` плавно управляется `_EmissionColor`.
  - Никакого хрупкого RenderGraph/RendererFeature и никаких розовых шейдеров.
- **Трекер видимости (`RescueHighlightTracker.cs` на камере, 0 аллокаций):**
  - В `LateUpdate`: `GeometryUtility.CalculateFrustumPlanes(_camera, _frustumPlanes)` (кэшированный `Plane[6]`).
  - Для каждой цели из `IRescueRegistry`: проверяет дистанцию, `TestPlanesAABB`, и `Physics.Linecast(camPos, target.CenterPosition, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore)` (сквозь глухие стены не подсвечивается, но через проёмы, окна, балконы и дым — мгновенно!).
  - Передаёт плавный `weight01` в `RescueTargetHighlighter` и обновляет **пул из 8 экранных R.E.P.O.-рамок (corner brackets + имя/масса цели)** в `GameHudPresenter`.

### 3.5 Сигналы, цикл победы и сок (Juice)
- **Новые сигналы (`GameSignals.cs` + `GameSceneInstaller.cs`):**
  - `RescueCountChangedSignal(int Rescued, int Total)`
  - `RescueTargetSavedSignal(RescueTargetKind Kind, Vector3 WorldPos)`
  - `RescueHitSignal(RescueTargetKind Kind, Vector3 WorldPos)`
  - `AllObjectivesCompletedSignal` (смена завершена: **и** `ActiveFireCount == 0`, **и** `RescuedCount == TotalRescueCount`)
- **Условие победы (`GameLoopService`):**
  - `HasWon` становится `true`, когда **все очаги потушены И все спасаемые эвакуированы** (`FireRegistry.ActiveFireCount == 0 && RescueRegistry.RescuedCount == RescueRegistry.TotalCount`).
  - `GameHudPresenter` показывает `Fires Left: X / Y`, `Rescued: A / B`, `Damage: $X,XXX` и экранные R.E.P.O.-рамки.
- **Новые звуки (`ProceduralSoundBank` + `JuiceFeedbackService`):**
  - `CatMeowClip` (комедийный мяу-писк при попадании воды/броске), `RescueSavedClip` (радостный двойной аккорд при эвакуации на площадку), `RagdollThudClip` (мягкий комичный шлепок при падении тела), с обязательным `Destroy` в `Dispose()`.

---

## 4. Точки расширения под Ветку 3 (`Tab`-роли + Топор) и Ветку 4 (Мегафон + Зеваки)
1. **Разделение рук и локомоции (`PlayerInteractionController` vs `HoseInteractor`):** в Ветке 3 Роль 2 (Спасатель с топором) получает `FirstPersonMotor` + `PlayerInteractionController` (переноска спасаемых), но без `HoseInteractor`/`HydrantNozzle`, а вместо шланга — `AxeTool`.
2. **`IInputReader`:** готовые слоты для `<Keyboard>/tab` (переключение ролей в Ветке 3) и `<Keyboard>/q` (мегафон в Ветке 4) без переписывания `FirstPersonMotor`.
3. **`PhysicsRagdollRig` и `IKnockbackReceiver`:** в Ветке 4 зеваки во дворе используют тот же `PhysicsRagdollRig` + `IKnockbackReceiver` для разлёта от звуковой волны мегафона.
4. **Лестничный завал:** деревянные ящики/доски на внутренней лестнице Восточного крыла уже отделяют 1-й этаж от 2-го и готовы к замене/дополнению на `AxeBreakableBarricade` в Ветке 3.
5. **Динамический спавн с `[Inject]`:** при необходимости спавнить новые объекты в рантайме использовать `IInstantiator` / `PlaceholderFactory`, а не голый `Object.Instantiate`.

---

## 5. Физические слои и матрица коллизий
- Слои `6..11` сохраняются (`Environment=6`, `Player=7`, `Teammate=8`, `InteractableProp=9`, `Fire=10`, `WaterIgnore=11`).
- `RescueTarget` в состоянии `Waiting` и `RagdollTumbling` находится на слое `InteractableProp (9)` (толкается водой, сталкивается со стенами/полом/батутом, подбирается лучом `PlayerInteractionController` по `InteractableMask`); в состоянии `Carried` временно переводится на `WaterIgnore (11)`, чтобы не ловить струю игрока и не толкать самого игрока.
- Оболочки `OutlineShell` создаются без `Collider` (слой `WaterIgnore`), поэтому не влияют на физику и raycast'ы.
