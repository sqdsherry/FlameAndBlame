# Flame and Blame — Technical Design Document (TDD)

> **Владелец документа:** Архитектор (`unity-gamejam-architect`).
> Архитектор обновляет этот документ при каждом проектировании или изменении модулей, Zenject-биндингов, физических слоёв и контрактов.

---

## 1. Стек и DI-каркас
- **Unity:** `6000.3.25f1`, URP `17.3.0`, New Input System `1.20.0` (`activeInputHandler: 1` в `ProjectSettings.asset`), `com.unity.ai.navigation` `2.0.14`, `com.unity.ugui` `2.0.0`.
- **DI:** Extenject / Zenject (`com.svermeulen.extenject`), ровно **1 `SceneContext`** на `MainGameScene.unity`:
  - `GameConfigsInstaller` (`ScriptableObjectInstaller`) — биндит `PlayerMovementConfig`, `HydrantConfig`, `FireConfig`, `TeammateConfig`, `JuiceConfig`, `InputActionAsset`.
  - `GameSceneInstaller` (`MonoInstaller`) — поднимает `SignalBusInstaller`, объявляет сигналы `GameSignals`, биндит чистые C#-сервисы (`.AsSingle()`) и уникальные сценовые `MonoBehaviour` (`.FromInstance(...)`).
- **Сборки (`.asmdef`):** `FlameAndBlame.Runtime`, `FlameAndBlame.Editor`, `FlameAndBlame.PlayModeTests`.

---

## 2. Базовые модули в `main` (`181c9d0`)

| Папка | Классы / Интерфейсы | Роль и DI-связи |
| :--- | :--- | :--- |
| `Core/` | `GameLayers`, `GameplayContracts` (`WaterHitInfo`, `IWaterInteractable`, `IKnockbackReceiver`, `IInteractable`, `IInputReader`, `IGameLoopService`, `IDamageService`, `IFireTarget`, `IFireRegistry`), `GameSignals`, `Configs` (`PlayerMovementConfig`, `HydrantConfig`, `FireConfig`, `TeammateConfig`, `JuiceConfig`), `DamageService`, `GameLoopService`, `GameSceneInstaller`, `GameConfigsInstaller` | Контракты, физические слои `6..11`, матрица коллизий, сигнальная шина `SignalBus`, учёт ущерба `$`, цикл сцены (курсор, рестарт `R`, победа). |
| `Player/` | `PlayerInputReader : IInputReader`, `FirstPersonMotor : IKnockbackReceiver`, `HoseInteractor` | Чтение Input System (`Move`, `Look`, `Attack`, `Jump`, `Interact`, `Sprint`, `G`, `R`, `Esc`), `CharacterController` + затухающее `_externalVelocity`, подбор/сброс шланга. |
| `Hydrant/` | `HydrantNozzle : IInteractable`, `WaterStreamEmitter`, `RogueHoseThruster`, `HoseVisualTether` | Двухпроходный `SphereCast` воды (твёрдые тела + `Fire`-триггеры через `SphereCastNonAlloc`), реактивная отдача, перегрев давления, срыв/полёт брошенного шланга, визуал шланга. |
| `Fire/` | `FireNode : IWaterInteractable, IFireTarget`, `FireRegistry : IFireRegistry` | Регистрация очагов в `FireRegistry` в `Start()`/`OnDestroy()`, тушение водой + пар, разгорание недотушенных очагов, распространение через `OverlapSphereNonAlloc`. |
| `Props/` | `PropImpactReporter`, `GasCanisterProp : IWaterInteractable` | Динамические `Rigidbody`-пропы, расчёт `$`-ущерба в `IDamageService` при ударах, взрыв газовых баллонов. |
| `Teammate/` | `TeammatePhysicsHybrid : IKnockbackReceiver`, `TeammateAIController` | Локальный физический напарник ("Bob"), переключение `Walking` (`NavMeshAgent`) ↔ `Tumbling` (`Rigidbody`) ↔ `Recovering` (`Raycast` + `NavMesh.SamplePosition` + `agent.Warp`). |
| `Juice/` | `ProceduralSoundBank`, `CameraJuiceController`, `JuiceFeedbackService` | Генерация `AudioClip` через `AudioClip.Create` (и очистка в `Dispose`), trauma-скриншейк и FOV boost по сигналам `SignalBus`. |
| `UI/` | `GameHudPresenter` | uGUI HUD (`LegacyRuntime.ttf`): счётчик огня, `$`-ущерб, полоска `Pressure`, подсказка `[E]`, баннер победы. |
| `Editor/` | `MainSceneBuilderWindow` | Меню `Tools/FlameAndBlame/Build MainGameScene`: настройка слоёв/матрицы, генерация SO-конфигов и URP-материалов, сборка сцены, запекание `NavMeshSurface`, привязка `SceneContext` и `EditorBuildSettings`. |
| `Tests/` | `VerticalSlicePlayModeTests` | PlayMode-тесты бута Zenject, тушения/отдачи, сброса/подбора шланга, кувырка тиммейта, взрыва баллона и рестарта `R`. |

---

## 3. Архитектура Ветки 1 (`feat/two-story-hydro-parkour`)

### 3.1 Локация `MainGameScene.unity`: Двор + 2-этажный дом
1. **Двор и пожарная машина (стартовая база):**
   - Пожарная машина (`FireTruck`) на улице перед фасадом дома (`Z < -5`); к ней крепится якорь `HoseVisualTether` (с увеличенной длиной/провисом для 2 этажей) и разметка будущей зоны эвакуации (`EvacuationZonePad` — визуальный маркер без геймплейной логики в этой ветке).
   - Игрок стартует во дворе лицом к фасаду: в кадре сразу горящий дом, открытые окна 2-го этажа, **приставная лестница** слева, **уличный батут** справа, заваленный огнём вход/лестница и тиммейт.
2. **2-этажный дом (`Floor 1: Y=0`, `Floor 2: Y=4.0`, `Roof: Y=8.0`):**
   - Внутренняя лестница (проходной уклон ~38°–42° на слое `Environment`), заставленная горящими очагами (`FireNode`) и физическими ящиками/баррикадами.
   - Открытые окна на 2-м этаже над уличным батутом и у вершины приставной лестницы (через них можно залетать внутрь, сбрасывать пропы и тиммейта).
   - **2–3 разрушаемые секции перекрытия (`BreakableFloorSection`)**, встроенные в реальные проёмы плит 2-го этажа.

### 3.2 Новые и доработанные компоненты

#### `Player/FirstPersonMotor.cs` + `Configs/` (Hydro-Jump & Zero Fall Damage)
- **Исправление непрерывного вертикального импульса (`ApplyImpulse`):**
  - В `main` отрицательная `_verticalVelocity` сбрасывалась только при `impulse.y > 1.5f`, из-за чего непрерывная тяга струи за кадр (`FixedUpdate`) плохо гасила падение.
  - Новое правило: при `!IsGrounded && impulse.y > 0.05f && _verticalVelocity < 0f` отрицательная скорость падения плавно гасится (`_verticalVelocity = Mathf.MoveTowards(_verticalVelocity, 0f, impulse.y * 2.5f)`), чтобы выстрел вниз подбрасывал и вытягивал игрока на высоту **~4.0–4.8 м**.
- **Чистый вертикальный запуск (`LaunchExternal(Vector3 velocity)`):** для батута — обнуляет `_verticalVelocity` и задаёт стабильную скорость подброса независимо от скорости падения до контакта.
- **Тюнинг конфигов:**
  - `PlayerMovementConfig`: добавить `climbSpeed = 5.5f`, `hardLandingSpeedThreshold = 9.5f`; уменьшить `airDrag` (`~0.85f`) для управляемого перелёта провалов.
  - `HydrantConfig`: `playerRecoilAccel ~ 18.5f`, `airRecoilMultiplier ~ 2.4f`, `maxUpwardRecoilSpeed ~ 13.5f`, `pressureBuildSpeed ~ 0.18f` (~5.5с до перегрева срыва, чтобы уверенно хватать на Hydro-Jump).
- **Отсутствие урона от падения + Landing Juice:**
  - В `FixedUpdate` фиксируется переход `!_wasGrounded -> IsGrounded` и минимальная вертикальная скорость в воздухе; при падении быстрее `hardLandingSpeedThreshold` отправляется `PlayerLandedSignal(fallSpeed, transform.position)` → лёгкий camera squash/дип (`CameraJuiceController.AddLandingDip`) + глухой звук приземления, **без какого-либо урона здоровью**.
- **Лазание по лестнице (`EnterLadder` / `ExitLadder`):**
  - Лёгкий режим `IsClimbing`: отключает гравитацию, `MoveInput.y` двигает вверх/вниз по лестнице, `Jump` отталкивает вверх-назад, а начало стрельбы (`IsAttackHeld`) срывает игрока с лестницы реактивной отдачей.

#### `Props/TrampolineBouncePad.cs` (`IWaterInteractable`)
- Размещается во дворе под окном 2-го этажа. Содержит триггер-зону `BounceTrigger` (`isTrigger = true`, слой `Default`) и визуал полотна (анимация squash/stretch при отскоке и попадании воды).
- Инжектит `SignalBus` (`[Inject] Construct`). Использует безаллокационный буфер/словарь cooldown (`0.25s` по `instanceId`), чтобы исключить двойные отскоки.
- Подбрасывает:
  - `FirstPersonMotor` -> `LaunchExternal(Vector3.up * playerBounceSpeed + ...)` (усиленный буст при зажатом прыжке/выстреле вниз — закидывает в окно 2-го этажа).
  - `TeammatePhysicsHybrid` (`IKnockbackReceiver`) -> `ApplyImpulse(Vector3.up * teammateBounceImpulse + slightXZ)` (переводит в `Tumbling` и отправляет в полёт).
  - Любой динамический `Rigidbody` (`InteractableProp`, брошенный шланг) -> сброс отрицательной `linearVelocity.y` + `AddForce(..., ForceMode.VelocityChange)`.
- При `OnWaterHit`: полотно пружинит, отыгрывается брызг/пружинный отклик; публикуется `TrampolineBounceSignal`.

#### `Props/BreakableFloorSection.cs` (`IWaterInteractable`)
- Стартует на слое `Environment` (solid `BoxCollider`), чтобы `NavMeshSurface` запекал поверхность по умолчанию.
- Содержит заранее собранных дочерних обломков (`Rigidbody`, слой `InteractableProp`, неактивны на старте и **не имеют `[Inject]`**, чтобы не требовать `IInstantiator`), `NavMeshObstacle` (`carving = true`, изначально выключен) и `ParticleSystem` щепок/пыли.
- Инжектит `IDamageService` и `SignalBus` (`[Inject] Construct`).
- Ломается от:
  - непрерывного напора воды (`OnWaterHit`: урон пропорционален `hitInfo.DeltaTime`);
  - тяжёлого удара пропа/баллона/тиммейта (`OnCollisionEnter` > порога скорости);
  - жёсткого приземления/прыжка игрока сверху (`OnControllerColliderHit` в `FirstPersonMotor` при скорости вниз/удара > порога вызывает `BreakableFloorSection.ApplyImpactDamage(...)`).
- При разрушении:
  1. Отключает основной коллайдер и рендерер панели.
  2. Включает `NavMeshObstacle` (`carving = true`) — дыра вырезается из `NavMesh` в реальном времени.
  3. Проверяет `OverlapBoxNonAlloc` (`TeammateMask`) над панелью — если тиммейт стоял сверху, пинает его в `Tumbling` вниз сквозь пролом.
  4. Отсоединяет и активирует дочерние обломки с физическим разлётом.
  5. Начисляет `$`-ущерб в `IDamageService` и шлёт `FloorBreachedSignal`.

#### `Props/ClimbableLadder.cs` (`IWaterInteractable`)
- Приставная лестница к окну 2-го этажа: физические перекладины на `Environment`, триггер-объём захвата на `Default` (`isTrigger = true`).
- При входе/выходе `FirstPersonMotor` вызывает `EnterLadder` / `ExitLadder`.

#### Новые сигналы (`Core/GameSignals.cs` + `GameSceneInstaller.cs`)
- `PlayerLandedSignal(float FallSpeed, Vector3 WorldPos)`
- `TrampolineBounceSignal(Vector3 WorldPos, float LaunchSpeed, bool IsPlayer)`
- `FloorBreachedSignal(Vector3 WorldPos, int DamageDollars)`

#### Juice (`ProceduralSoundBank`, `JuiceFeedbackService`, `CameraJuiceController`)
- `ProceduralSoundBank`: добавить синтез `TrampolineBoingClip`, `WoodBreakClip`, `HardLandClip` (и очистку в `Dispose()`).
- `CameraJuiceController`: добавить `AddLandingDip(float amount)` для вертикальной пружинной просадки камеры при приземлении с 2-го этажа.
- `JuiceFeedbackService`: подписка (и отписка в `Dispose()`) на `PlayerLandedSignal`, `TrampolineBounceSignal`, `FloorBreachedSignal`.

### 3.3 NavMesh и AI-тиммейт на 2 этажах с проломами
1. **Запекание `NavMeshSurface`:**
   - Слой запекания остаётся `GameLayers.EnvironmentMask` (`agentSlope = 45`). Внутренняя лестница и все `BreakableFloorSection` (пока целые) принадлежат `Environment`, поэтому `NavMeshSurface.BuildNavMesh()` строит связную сетку между двором, 1-м и 2-м этажами.
2. **Защита от зависания в воздухе над проломом (`TeammatePhysicsHybrid`):**
   - В состоянии `Walking` выполняется лёгкий raycast вниз (`1.45 м`, `EnvironmentMask`): если под Бобби внезапно пропала опора (сломался пол или он соскользнул с края), он немедленно переходит в `Tumbling` (падает под гравитацией вниз).
   - В `BeginRecovery()` дальность raycast вниз увеличена до `12.0 м` (для безопасного поиска пола после падения со 2-го этажа или подброса с батута).
   - В `FinishRecovery()` `NavMesh.SamplePosition` находит ближайшую точку на том этаже, куда он упал (fallback — безопасная точка двора/1-го этажа).
3. **Выбор маршрута (`TeammateAIController`):**
   - `PickTarget()` использует кэшированный `NavMeshPath` + `NavMesh.CalculatePath`, отдавая приоритет достижимым (`PathComplete`) активным очагам (чтобы Боб не упирался бесконечно в стену под огнём 2-го этажа при заваленной лестнице).

---

## 4. Точки расширения под Ветку 2 (`Tab`-переключение ролей + Эвакуация)

Чтобы в Ветке 2 без переписывания ядра подключить **переключение двух ролей по `Tab`**, **топор/разбор завалов** и **эвакуацию к пожарной машине**, в Ветке 1 сохраняются следующие строгие границы:
1. **`IInputReader` и `PlayerInputReader`:**
   - Движение, камера и базовое взаимодействие (`Move`, `Look`, `Jump`, `Interact`) остаются независимыми от роли. Слот под `<Keyboard>/tab` (`OnSwitchRolePressed`) добавится в `IInputReader` в Ветке 2 без ломки `FirstPersonMotor`.
2. **`FirstPersonMotor`:**
   - Не содержит ссылок на `HydrantNozzle`, `HoseInteractor` или будущий топор/переноску — только локомоция, лестницы, `IKnockbackReceiver`, `LaunchExternal` и `PlayerLandedSignal`. В Ветке 2 можно переключать `enabled`/камеру между двумя персонажами-ролями (`IRoleControllable`) или менять экипировку.
3. **`GameSceneInstaller`:**
   - Биндит сценовые сервисы (`IGameLoopService`, `IFireRegistry`, `IDamageService`, `IInputReader`, `JuiceFeedbackService`, `GameHudPresenter`) независимо от конкретной роли. Прямая привязка `FirstPersonMotor` остаётся изолированной в `GameSceneInstaller`, чтобы в Ветке 2 легко заменить её на `IRoleManager` / active motor binding.
4. **Физические заделы на карте (`MainSceneBuilderWindow`):**
   - Зона у пожарной машины (`EvacuationZonePad`) уже заложена во дворе как чистый маркер без логики.
   - Внутренняя лестница завалена физическими ящиками/досками (`InteractableProp`), часть которых в Ветке 2 получит компонент разрушаемого завала под топор.
5. **Динамический спавн с `[Inject]`:**
   - Все новые сущности Ветки 1 (`TrampolineBouncePad`, `BreakableFloorSection`, `ClimbableLadder`) размещаются в сцене при сборке `MainSceneBuilderWindow` (авто-инъекция `SceneContext`), а обломки пола не используют `[Inject]`. При необходимости спавна новых интерактивных объектов в Ветке 2 использовать `IInstantiator` / `PlaceholderFactory`.

---

## 5. Физические слои и матрица коллизий (актуально для Ветки 1)
Слои `6..11` из `GameLayers` не меняются:
- `Environment (6)` ↔ `Environment, Player, Teammate, InteractableProp` (включая целые `BreakableFloorSection` и перекладины `ClimbableLadder`).
- `Default (0)` ↔ `BounceTrigger` батута и триггер захвата `ClimbableLadder` (`isTrigger = true`) — срабатывают для `Player` и `InteractableProp`/`Teammate`, не блокируя движение.
- `Fire (10)` и `WaterIgnore (11)` полностью игнорируются физической матрицей и обрабатываются исключительно через `WaterStreamEmitter`.
