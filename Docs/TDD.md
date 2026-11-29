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

## 2. Базовые модули в `main`

| Папка | Классы / Интерфейсы | Роль и DI-связи |
| :--- | :--- | :--- |
| `Core/` | `GameLayers`, `GameplayContracts`, `GameSignals`, `Configs`, `FireConfig`, `HydrantConfig`, `JuiceConfig`, `RescueConfig`, `AxeConfig`, `PhysicsRagdollRig`, `BlameService`, `GameLoopService`, `GameSceneInstaller`, `GameConfigsInstaller` | Контракты (`IWaterInteractable`, `IChoppable`, `IHeatReceiver`, `IImpactBreakable`, `IFireTarget`, `IFireRegistry`, `IBlameTrackerService`, `IDamageService`), слои `6..11`, единый рэгдолл `PhysicsRagdollRig`, учёт вины (`Blame`), цикл сцены (`R`, `Esc`, победа). |
| `Player/` | `PlayerInputReader : IInputReader`, `FirstPersonMotor : IKnockbackReceiver`, `HoseInteractor`, `PlayerInteractionController`, `PlayerToolSwitcher` | Передвижение + Hydro-Jump + лазание по лестнице + safe respawn под расширенные границы, переключение инструментов (`1`/`2`), перенос/бросок спасаемых (`E`), защита от подбора сквозь стены (`Linecast`). |
| `Hydrant/` | `HydrantNozzle : IInteractable`, `WaterStreamEmitter`, `RogueHoseThruster`, `HoseVisualTether` | Двухпроходный `SphereCast` воды, реактивная отдача, `SetStowed`, сброс в `DroppedRogue` (`G`), визуал шланга. |
| `Tools/` | `FireAxeTool` | Пожарный топор (`2`): сфера-удар `IChoppable`, проломы/вырубка противопожарных разрывов (`firebreak`), баллоны, рэгдолл-бонк по спасаемым. |
| `Fire/` | `FireNode : IWaterInteractable, IFireTarget, IHeatReceiver`, `FireRegistry : IFireRegistry` | Стартовые очаги + спящие сокеты (`DormantFireSocket`), цепной нагрев через `OverlapSphereNonAlloc`, тушение, иммунитет, подсчёт `ActiveFireCount` / `TotalFireCount`. |
| `Props/` | `BurnableStructureBlock : IChoppable, IWaterInteractable, IHeatReceiver, IImpactBreakable, IFireTarget`, `PropImpactReporter`, `GasCanisterProp`, `TrampolineBouncePad`, `BreakableFloorSection`, `ChopableBarricade`, `ClimbableLadder`, `TriggerZoneRelay` | Единый прогораемый строительный блок (полы, мостик, внутренние стены/перегородки, двери, баррикады) + динамическая мебель, баллоны, батут, лестница. |
| `Rescue/` | `RescueTarget`, `RescueRegistry : IRescueRegistry`, `RescueTargetHighlighter`, `RescueHighlightTracker`, `EvacuationZonePad` | 7–8 целей (`Cat`, `Child`, `Adult`) с `PhysicsRagdollRig` в глубине комнат, R.E.P.O.-подсветка, эвакуация к пожарной машине. |
| `Juice/` | `ProceduralSoundBank`, `CameraJuiceController`, `JuiceFeedbackService`, `FireTruckBeaconFlasher` | Процедурные `AudioClip`, скриншейк, landing dip, FOV boost, мигалки машины. |
| `UI/` | `GameHudPresenter` | HUD: `Fires Left`, `Rescued`, `Damage`, Blame-тосты, R.E.P.O.-рамки, **Blame Receipt**. |
| `Editor/` | `MainSceneBuilderWindow` | `Tools/FlameAndBlame/Build MainGameScene`: слои, `FireConfig` и прочие конфиги, URP-материалы (`_EMISSION`), несгораемая рама + модульная сетка `BurnableStructureBlock`, очаги, `SceneContext`, `EditorBuildSettings`. |
| `Tests/` | `VerticalSlicePlayModeTests` | Автотесты PlayMode (включая цепное распространение огня, противопожарный разрыв и победу без софтлока). |

---

## 3. Архитектура Ветки 5 (`feat/chain-fire-burnable-grid`)

### 3.1 Несгораемая рама + модульная сетка прогораемых блоков (`MainSceneBuilderWindow`)
Чтобы огонь реально прожигал перегородки и перекрытия между комнатами вместо статичной «коробки», дом разделяется на **два слоя геометрии**:

1. **Несгораемый конструкционный каркас (`Environment`, статичные `BoxCollider` без `BurnableStructureBlock`):**
   - **Фундамент и полы 1-го этажа** (`Floor1_Main`, `Floor1_NorthWing`), **крыша** (`Roof_*`), **внешние несущие стены с окнами/проёмами** (`Wall_South_*`, `Wall_West_*`, `Wall_EastWing_*`, `Wall_NorthWing_N/W/E`), **колонны и несущие столбы**.
   - **Сетка несущих балок 2-го этажа (`Floor2_Beam_*`)**: узкие (`~0.25–0.30 м` шириной, верх `Y = 4.0`) балки по осям пролётов и проёмов, **внутренняя лестница и её площадки** (`InteriorStairsRamp`, `Floor2_EastWing_Landing`), **южный балкон**, **антресоль** (`Loft_Mezzanine_Slab`, `Loft_Access_Ramp`). Наличие балок гарантирует, что даже после обрушения горючих плит игрок не попадает в софтлок на 2-м этаже и может двигаться по балкам / лестнице / спускаться вниз.
2. **Модульная сетка прогораемых блоков (`BurnableStructureBlock`, ~28–38 блоков шагом `2.5–3.2 м`):**
   - **Все внутренние межкомнатные стены и перегородки (`PartitionWall`)**:
     - Все прежние статичные `Wall_1F_KitchenNorth`, `Wall_1F_KitchenSouth`, `Wall_1F_StairWest`, `Wall_1F_BoilerWest`, `Wall_2F_BedroomEast`, `Wall_2F_OfficeWest`, а также ненесущие простенки между основным объёмом и Северным крылом (`Wall_North_1F_Mid` / `Wall_North_2F_*` вне дверных проёмов и колонн) разбиваются на модульные секции `2.5–3.2 м` на базе `BurnableStructureBlock`.
   - **Двери и проходные завалы (`WoodenDoor`, `Barricade`)**: прогораемые преграды в дверных проёмах.
   - **Большинство плит 2-го этажа и мостик (`FloorPanel`, `BridgePlank`)**:
     - Вместо монолитных статичных плит `Floor2_South`, `Floor2_Mid_*`, `Floor2_AtriumWalk_*`, `Floor2_North`, `Floor2_EastWing_HoleS/HoleN`, `Floor2_NorthWing_W` перекрытия 2-го этажа между балками набираются из модульных `BurnableStructureBlock` (`FloorPanel`, размер `~2.5–3.2 × 0.2 × 2.5–3.2 м`) с `waterCanBreakIntact = true` (для Hydro-Parkour пролома), сохраняя зазоры/проходы над лестницей и существующими люками.

### 3.2 Цепное распространение огня блок-к-блоку (`BurnableStructureBlock` + `FireNode` + `FireRegistry`)
1. **Единый контракт `IFireTarget` (`Core/GameplayContracts.cs`):**
   - Добавить `bool HasEverBurned { get; }` в `IFireTarget`.
   - `FireRegistry.RecalculateCounts()` считает `ActiveFireCount` по `target.IsBurning` и `TotalFireCount` по `target.HasEverBurned` единообразно без приведений к конкретным типам.
   - `Dormant` сокеты и целые, ещё не загоревшиеся `BurnableStructureBlock` имеют `IsBurning == false` и `HasEverBurned == false` — они **не увеличивают** `ActiveFireCount` / `TotalFireCount` до момента реального возгорания.
2. **Жизненный цикл горения `BurnableStructureBlock` (`Intact -> CharredFragile (+ Burning) -> Collapsed`):**
   - **`ApplyHeat(float heatAmount, Vector3 sourcePos)`:**
     - Нагревает `_heat` (`0..1`), если блок не находится на перезарядке иммунитета (`_fireImmuneUntil`). Начиная с `_heat >= 0.4f`, усиливается свечение углей (`_EmissionColor` через `MaterialPropertyBlock` — материал `Mat_BreakableWood` гарантированно с `EnableKeyword("_EMISSION")`) и включается предупреждающий дым `charSmokeParticles`.
     - При `_heat >= heatThreshold (1.0f)` блок переходит в `CharredFragile` (`_health = 1`, ломается с 1 удара топора).
     - Если блок ещё не горит, не имеет иммунитета после тушения и `(_fireRegistry == null || _fireRegistry.CanIgniteMoreFires)`, блок **воспламеняется**: `_isBurning = true`, `HasEverBurned = true`, `_fireIntensity = 0.75f`, включается облегчённый `blockFireParticles` (**0 `PointLight`**), и блок регистрируется / обновляется через `_fireRegistry.NotifyFireStateChanged(this, extinguishedNow: false)`.
   - **Передача жара в цепи (`TransferHeatToNeighbors`):**
     - Пока `_isBurning == true`, `BurnableStructureBlock` (как и активный `FireNode`) раз в `FireConfig.heatTransferInterval` (`0.5 с`) вызывает `Physics.OverlapSphereNonAlloc(BoundsCenter, effectiveRadius, _heatBuffer, GameLayers.FireMask | GameLayers.EnvironmentMask, QueryTriggerInteraction.Collide)` и передаёт `heatPerSecondToNeighbors * dt` всем соседним `IHeatReceiver` (другим `BurnableStructureBlock` и `FireNode`), кроме себя.
     - Эффективный радиус от центра блока: `Mathf.Max(fireConfig.heatTransferRadius, halfMaxExtent + 2.8f)` — это гарантирует, что `3`-метровая плита/стена надёжно достаёт до центров/коллайдеров соседних модулей в цепи и соседних `DormantFireSocket`.
   - **Взаимодействие с водой (`OnWaterHit`):**
     - Если блок горит (`_isBurning`), вода сначала тушит пламя (`_fireIntensity -= fireExtinguishRate * dt`) и охлаждает `_heat` (`waterCoolingRate * dt`), выпуская пар и выставляя `_fireImmuneUntil = Time.time + extinguishedImmunityDuration` с вызовом `_fireRegistry.NotifyFireStateChanged(this, extinguishedNow: true)` — это позволяет игроку спасать горящие перегородки, не разрушая их случайно.
     - Пролом водой: `FloorPanel` / `BridgePlank` (`waterCanBreakIntact == true`) по-прежнему могут пробиваться сильной струёй даже в состоянии `Intact`; стены/двери/баррикады (`PartitionWall`, `WoodenDoor`, `Barricade`) водой в состоянии `Intact` не ломаются, а в `CharredFragile` разрушаются водой только **после** подавления огня и удержания струи.
   - **Противопожарный разрыв (`OnAxeChop`) и безопасное обрушение (`Collapse`):**
     - Удар топора (`1` удар по `CharredFragile`, `2–3` удара по `Intact`) разрушает блок (`Collapsed`), физически **разрывая цепь огня** (`firebreak`) и роняя спасаемых, стоящих на перекрытии.
     - **Гарантия отсутствия софтлока победы:** при любом переходе в `Collapsed` (от топора, воды или удара/баллона) активное пламя блока **немедленно тушится** (`_isBurning = false`, `_fireIntensity = 0f`, `NotifyFireStateChanged(this, extinguishedNow: true)`), чтобы разрушенный блок никогда не оставлял «невидимый очаг», блокирующий победу.

### 3.3 Настройка темпа цепного распространения (`FireConfig` + `MainSceneBuilderWindow`)
- `MainSceneBuilderWindow.CreateOrLoadConfigs()` явно синхронизирует `FireConfig.asset` и сохраняет `EditorUtility.SetDirty(fireCfg)`:
  - `maxActiveFires = 14` (безопасный потолок одновременных горящих точек на сцене)
  - `heatTransferRadius = 5.2f` (достаёт соседние 3м блоки и ближайшие `DormantFireSocket`)
  - `heatTransferInterval = 0.5f`
  - `heatPerSecondToNeighbors = 0.28f` (~4–5 с на разогрев соседа; заметный визуальный эффект дыма/углей/воспламенения по цепочке за **8–15 с**)
  - `waterCoolingRate = 1.0f`
  - `passiveCoolingRate = 0.05f`
  - `extinguishedImmunityDuration = 40f`
- В `BuildFires()` стартовые 6–7 `FireNode` и `DormantFireSocket` размещаются рядом (`<= 3.8 м`) с узловыми прогораемыми стенами, полами и перегородками так, чтобы цепь огня жила естественным путём через комнаты 1-го и 2-го этажей, но сдерживалась `maxActiveFires`, водой и вырубкой разрывов топором.

### 3.4 Бюджет производительности и URP-безопасность
- **`PointLight` бюджет:** `BurnableStructureBlock` **не создаёт `Light`** (`0 PointLight` на блок). Освещение обеспечивают только 6–7 стартовых `FireNode` и потолочные лампы (`Shadows = None`).
- **Агрегация и Early-Out:** `BurnableStructureBlock.Update()` делает мгновенный `return`, если блок `Collapsed` без активных обломков или `_heat <= 0f && !_isBurning && !_debrisActive`.
- **NonAlloc & Лимиты частиц/обломков:** у `BurnableStructureBlock` общий кэшированный/статический `Collider[32]` буфер под `OverlapSphereNonAlloc`, до `3` обломков на блок (отключаются через `8 с`), и урезанный `maxParticles = 36` для `blockFireParticles` / `charSmokeParticles`.

---

## 4. Физические слои и матрица коллизий
- Слои `6..11` сохраняются: `Environment=6`, `Player=7`, `Reserved=8`, `InteractableProp=9`, `Fire=10`, `WaterIgnore=11`.
- Все `BurnableStructureBlock` в состояниях `Intact` / `CharredFragile` находятся на `Environment (6)` (блокируют движение, `Linecast` подбора и участвуют в `OverlapSphereNonAlloc` по `FireMask | EnvironmentMask`), а их временные обломки после `Collapse` — на `InteractableProp (9)`.
- Спящие и горящие `FireNode` находятся на `Fire (10)` (`isTrigger = true`).
