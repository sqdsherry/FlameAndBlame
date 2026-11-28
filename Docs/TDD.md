# Flame and Blame — Technical Design Document (TDD)

> **Владелец документа:** Архитектор (`unity-gamejam-architect`).
> Архитектор обновляет этот документ при каждом проектировании или изменении модулей, Zenject-биндингов, физических слоёв и контрактов.

---

## 1. Стек и DI-каркас
- **Unity:** `6000.3.25f1`, URP `17.3.0`, New Input System `1.20.0` (`activeInputHandler: 1` в `ProjectSettings.asset`), `com.unity.ugui` `2.0.0`, `com.unity.pipeline` `1.0.1`.
- **DI:** Extenject / Zenject (`com.svermeulen.extenject`), ровно **1 `SceneContext`** на `MainGameScene.unity`:
  - `GameConfigsInstaller` (`ScriptableObjectInstaller`) — биндит `PlayerMovementConfig`, `HydrantConfig`, `FireConfig`, `JuiceConfig`, `RescueConfig`, `AxeConfig`, `InputActionAsset`.
  - `GameSceneInstaller` (`MonoInstaller`) — поднимает `SignalBusInstaller`, объявляет сигналы `GameSignals`, биндит чистые C#-сервисы (`PlayerInputReader`, `FireRegistry`, `RescueRegistry`, `BlameService`, `GameLoopService`, `ProceduralSoundBank`, `JuiceFeedbackService`) и уникальные сценовые `MonoBehaviour`.
- **Сборки (`.asmdef`):** `FlameAndBlame.Runtime`, `FlameAndBlame.Editor`, `FlameAndBlame.PlayModeTests`.

---

## 2. Базовые модули в `main` (после Ветки 3 `3219cd6`)

| Папка | Классы / Интерфейсы | Роль и DI-связи |
| :--- | :--- | :--- |
| `Core/` | `GameLayers`, `GameplayContracts`, `GameSignals`, `Configs`, `FireConfig`, `HydrantConfig`, `JuiceConfig`, `RescueConfig`, `AxeConfig`, `PhysicsRagdollRig`, `BlameService`, `GameLoopService`, `GameSceneInstaller`, `GameConfigsInstaller` | Контракты (`IWaterInteractable`, `IChoppable`, `IBlameTrackerService`, `IDamageService`), слои `6..11`, единый рэгдолл `PhysicsRagdollRig`, учёт инцидентов вины (`Blame`), цикл сцены (`R`, `Esc`, победа). |
| `Player/` | `PlayerInputReader : IInputReader`, `FirstPersonMotor : IKnockbackReceiver`, `HoseInteractor`, `PlayerInteractionController`, `PlayerToolSwitcher` | Передвижение + Hydro-Jump + лазание по лестнице + safe respawn (`Y < -5`), переключение инструментов (`1`/`2`), перенос/бросок спасаемых (`E`), защита от подбора сквозь стены (`Linecast`). |
| `Hydrant/` | `HydrantNozzle : IInteractable`, `WaterStreamEmitter`, `RogueHoseThruster`, `HoseVisualTether` | Двухпроходный `SphereCast` воды, реактивная отдача, `SetStowed`, сброс в `DroppedRogue` (`G`), визуал шланга. |
| `Tools/` | `FireAxeTool` | Пожарный топор (`2`): сфера-удар `IChoppable`, проломы, баллоны, рэгдолл-бонк по спасаемым, анимация замаха. |
| `Fire/` | `FireNode : IWaterInteractable, IFireTarget`, `FireRegistry : IFireRegistry` | Очаги огня, тушение водой, пар, счётчик активных очагов. |
| `Props/` | `PropImpactReporter`, `GasCanisterProp`, `TrampolineBouncePad`, `BreakableFloorSection`, `ChopableBarricade`, `ClimbableLadder`, `TriggerZoneRelay` | Динамическая мебель с `Blame`-метками, баллоны, батут, проломные секции, водостойкие баррикады, лестница. |
| `Rescue/` | `RescueTarget`, `RescueRegistry : IRescueRegistry`, `RescueTargetHighlighter`, `RescueHighlightTracker`, `EvacuationZonePad` | Коты/дети/взрослые с `PhysicsRagdollRig`, R.E.P.O.-подсветка в поле зрения, эвакуация у пожарной машины. |
| `Juice/` | `ProceduralSoundBank`, `CameraJuiceController`, `JuiceFeedbackService`, `FireTruckBeaconFlasher` | Процедурные `AudioClip`, скриншейк, landing dip, FOV boost, мигалки машины. |
| `UI/` | `GameHudPresenter` | HUD: `Fires Left`, `Rescued`, `Damage`, живые Blame-тосты, R.E.P.O.-рамки, финальный **Blame Receipt**. |
| `Editor/` | `MainSceneBuilderWindow` | Меню `Tools/FlameAndBlame/Build MainGameScene`: настройка слоёв/конфигов/URP-материалов, сборка сцены, `SceneContext`, `EditorBuildSettings`. |
| `Tests/` | `VerticalSlicePlayModeTests` | 13 PlayMode-тестов (ядро, шланг, топор, батут, проломы, Hydro-Jump, R.E.P.O., Blame, границы/стены). |

---

## 3. Архитектура Ветки 4 (`feat/bigger-burning-rooms`)

### 3.1 Расширенный 2-этажный дом (~в 2 раза больше) с изолированными комнатами
1. **Масштаб и границы безопасности:**
   - **Дом:** `X = -16.0 .. +16.5`, `Z = -6.0 .. +18.0` (1-й этаж `Y = 0..4.0`, 2-й этаж `Y = 4.0..8.0`, боковой чердак/антресоль `Y = 6.2..9.6` над Котельной/Гаражом).
   - **Двор:** `X = -22 .. +22`, `Z = -24 .. -6` + боковые проходы вдоль дома. `SafetyBoundaries` (`BoxCollider` высотой `18 м`) и out-of-bounds respawn в `FirstPersonMotor`, `HydrantNozzle`, `RescueTarget` обновляются под единые расширенные границы (`GameLayers.PlayableMinBounds / PlayableMaxBounds` или общие константы: `|X| > 24f`, `Z < -26f`, `Z > 22f`, `Y < -5f`), чтобы игрока не телепортировало из дальних северных комнат.
2. **Изолированные комнаты, коридоры и дверные проёмы (ширина коридоров `>= 2.6 м`, проёмов `>= 1.8 м` для свободного прохода `CharacterController`):**
   - **1-й этаж (`Y = 0..4.0`):**
     - **Прихожая и Двусветный Атриум (`Entry Hall`):** `X = -4.5 .. +4.5, Z = -6.0 .. +4.5` — вход со двора, колонны, вид на мостик-галерею 2-го этажа.
     - **Просторная Кухня-столовая (`Kitchen & Dining`):** `X = -16.0 .. -4.5, Z = +1.5 .. +18.0` (+ западный эркер-пристройка с плоской террасой наверху `X = -19.0 .. -16.0`). Отделена перегородками с проёмами и прогораемой дверью/завалом.
     - **Гостиная (`Living Room`):** `X = -16.0 .. -4.5, Z = -6.0 .. +1.5` — отделена перегородками от Прихожей и Кухни; диван, ТВ, журнальный столик, книжный шкаф.
     - **Котельная / Гараж-кладовая + Лестничный узел (`Boiler / Utility & Stairwell`):** `X = +4.5 .. +16.5, Z = -2.0 .. +18.0` — котёл, стеллажи, газовые баллоны, проход к внутренней лестнице, заблокированный прогораемым завалом/дверью.
   - **2-й этаж (`Y = 4.0..8.0`) + Боковая чердачная зона:**
     - **Коридор-галерея с мостиком (`Gallery Bridge`):** центральный мостик над атриумом из прогораемых блоков, ведущий на **Южный балкон** (`Z = -8.5 .. -6.0`) прямо над уличным батутом (`TrampolineBouncePad`).
     - **Главная спальня (`Master Bedroom`):** Юг-Восток 2-го этажа с выходом на балкон, большой кроватью, шкафом, тумбами и проломной секцией.
     - **Детская (`Kids Room`):** Запад 2-го этажа над Гостиной/Кухней, с выходом на Западную террасу (где приставная `ClimbableLadder`) и южным окном; кровать, шкаф, стол.
     - **Кабинет + Боковой чердак/антресоль (`Home Office & Side Loft`):** Север 2-го этажа с переходом на приподнятую чердачную/антресольную площадку (`Y = 6.2..9.6`) над Котельной.
3. **Прятки спасаемых целей (`RescueTarget`: 7–8 целей):**
   - Цели (`Cat`, `Child`, `Adult`) рассажены **вглубь комнат за перегородками, углами и дверями** (Кухня за островом, Гостиная за шкафом, Котельная за стеллажом, Детская, Спальня, Кабинет, Чердак), чтобы со двора/порога они не были видны — для работы паники поиска, топора и R.E.P.O.-подсветки сквозь дым и проёмы.
   - При возможности используются CC0 low-poly меши из `Assets/_Project/Art/` через резолвер `MainSceneBuilderWindow` с многодетальным URP-фоллбеком.

### 3.2 Унифицированная система прогораемых конструкций (`BurnableStructureBlock`)
- **Каркас vs Горючие блоки:**
  - Внешние стены, фундамент, колонны, оконные рамы (под батут и лестницу) и сама рампа внутренней лестницы — **неразрушимые** (`Environment`).
  - Все внутренние проломные перекрытия, прогораемые перегородки, деревянные двери/завалы и секция мостика 2-го этажа строятся на едином компоненте **`Props/BurnableStructureBlock.cs`** (реализующем `IChoppable`, `IWaterInteractable`, `IHeatReceiver`, `IImpactBreakable`):
- **Контракт `IHeatReceiver` (`Core/GameplayContracts.cs`):**
  - `void ApplyHeat(float heatAmount, Vector3 sourcePos);`
- **3 стадии `BurnableStructureBlock`:**
  1. **`Intact` (Целый):** держит коллайдер, принимает удары топора (`IChoppable`), нагрев от огня (`ApplyHeat`) и охлаждение водой (`OnWaterHit`). *(Флаг `canBreakFromStrongWaterWhenIntact` оставляется `true` только для проломных полов/мостика, чтобы сохранить Hydro-Parkour пробитие пола, а двери/перегородки в стадии `Intact` водой только остужаются и требуют топора или прогорания!)*
  2. **`CharredFragile` (Нагревается / Обугленный-хрупкий):** при `heat >= 1.0f` темнеет, начинает краснеть углями (`_EmissionColor` через `MaterialPropertyBlock`), выпускает предупреждающий дым `charSmokeParticles` и становится **крайне хрупким** (`fragileHealth = 1` условная единица): ломается **с 1 удара топора**, **короткой сильной струи воды (`~0.35 с`)**, **взрыва баллона** или **тяжёлого падения игрока/пропа (`impactSpeed > 4.5f`)**.
  3. **`Collapsed` (Обрушение):** отключает основной `Collider` и целые `MeshRenderer`ы, гасит дым, сталкивает стоящих сверху/рядом `RescueTarget` в `RagdollTumbling` (`OverlapBoxNonAlloc`), включает дочерние физические обломки (до `4` кусков на блок, с **авто-деактивацией/очисткой через `8 с`**, чтобы не проседал FPS), записывает инцидент в `IBlameTrackerService` и шлёт `FloorBreachedSignal` / `StructureCollapsedSignal`.
- *(Для чистой обратной совместимости `BreakableFloorSection` и `ChopableBarricade` либо переводятся на общую базу / делегируют `BurnableStructureBlock`, либо сохраняются в проектах/тестах через интерфейс `IChoppable` / `IImpactBreakable` — без дублирования логики нагрева, обломков и Blame!)*

### 3.3 Контролируемое распространение огня (`FireNode`, `FireRegistry`, `FireConfig`)
- **Состояния `FireNode` (`FireNodeState { Dormant, HeatingUp, Burning, Extinguished }`):**
  - На сцене заранее размещаются ~7–8 стартовых **`Burning`** очагов + ~8–10 **`Dormant`** сокетов (`startsDormant = true`) по комнатам, перегородкам и мостику (**ноль `Object.Instantiate` в рантайме**).
  - **`Dormant` / `HeatingUp` сокеты не считаются горящими** для условия победы: победа засчитывается, когда потушены все очаги, которые уже разгорелись (`ActiveFireCount == 0`).
- **Механика передачи жара (`FireConfig`):**
  - `maxActiveFires = 12` (жёсткий потолок одновременно горящих очагов).
  - `heatTransferRadius = 4.2f`, `heatTransferInterval = 0.6f`, `heatPerSecondToNeighbors = 0.22f`, `waterCoolingRate = 0.9f`, `passiveCoolingRate = 0.06f`, `extinguishedImmunityDuration = 40f`.
  - Активный `Burning` `FireNode` периодически (`OverlapSphereNonAlloc` по `FireMask | EnvironmentMask`) передаёт жар (`IHeatReceiver.ApplyHeat`) соседним `BurnableStructureBlock` и `Dormant`/`HeatingUp` `FireNode`.
  - **Нагрев и предупреждение (`HeatingUp`):** у спящего очага растёт `_heat (0..1)` и включается густой **предупреждающий дым**; игрок может залить его водой (`OnWaterHit` остужает `_heat` с паром обратно до `0`!). Если не остудить и `FireRegistry.ActiveFireCount < maxActiveFires`, сокет вспыхивает (`Burning`)!
  - **Защита от бесконечного самовозгорания:** полностью потушенные игроком очаги (`Extinguished`) получают длительный иммунитет (`extinguishedImmunityDuration`), поэтому зачищенные комнаты не вспыхивают заново бесконечно, и сцену можно честно потушить и выиграть.

### 3.4 Бюджет источников света и производительность
- **PointLight-бюджет в URP:**
  - `Dormant` сокеты создаются **без `Light` компонента** (визуал нагрева — дым + опциональные угольки, а при возгорании достаточно пламени/общего света комнаты; real-time `PointLight` с `Shadows = None` вешается только на основные стартовые очаги `6–7 шт.` и 5–6 комнатных потолочных ламп).
  - Все `Physics.*NonAlloc` буферы кэшируются на компоненте; обломки от `BurnableStructureBlock` ограничены 3–4 штуками и автоматически деактивируются через `8 с`.

---

## 4. Физические слои и матрица коллизий
- Слои `6..11` сохраняются: `Environment=6`, `Player=7`, `Reserved=8`, `InteractableProp=9`, `Fire=10`, `WaterIgnore=11`.
- Прогораемые стены/двери/полы `BurnableStructureBlock` пока `Intact` / `CharredFragile` находятся на `Environment (6)` (блокируют движение и подбор предметов сквозь стены!), а их обломки — на `InteractableProp (9)`.
- Спящие и горящие `FireNode` находятся на `Fire (10)` (`isTrigger = true`); передача жара через `OverlapSphereNonAlloc` опрашивает `FireMask | EnvironmentMask`.
