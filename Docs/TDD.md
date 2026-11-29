# Flame and Blame — документ технічного дизайну (TDD)

> **Власник документа** — архітектор (`unity-gamejam-architect`).
> Архітектор оновлює документ під час проєктування або зміни модулів, прив’язок Zenject, фізичних шарів і контрактів.

> Звірено з кодом `main` на `312c797` 29 листопада 2026 року. Розділи 1–5 описують реалізацію й результати перевірок. Розділ 6 визначає технічні зміни до подання.
> Підтверджений користувачем термін подання — **29 листопада 2026 року, 23:59, Europe/Kiev**.

---

## 1. Стек і каркас DI
- **Unity** — `6000.3.25f1`, URP `17.3.0`, New Input System `1.20.0` (`activeInputHandler: 1` у `ProjectSettings.asset`), `com.unity.ugui` `2.0.0`, `com.unity.pipeline` `1.0.1`.
- **DI** — Extenject / Zenject (`com.svermeulen.extenject`), рівно **1 `SceneContext`** у `MainGameScene.unity`.
  - `GameConfigsInstaller` (`ScriptableObjectInstaller`) реєструє прив’язки `PlayerMovementConfig`, `HydrantConfig`, `FireConfig`, `JuiceConfig`, `RescueConfig`, `AxeConfig`, `InputActionAsset`.
  - `GameSceneInstaller` (`MonoInstaller`) запускає `SignalBusInstaller`, оголошує сигнали `GameSignals` і реєструє прив’язки чистих C#-сервісів (`PlayerInputReader`, `FireRegistry`, `RescueRegistry`, `BlameService`, `GameLoopService`, `ProceduralSoundBank`, `JuiceFeedbackService`) та унікальних `MonoBehaviour` сцени.
- **Збірки (`.asmdef`)** — `FlameAndBlame.Runtime`, `FlameAndBlame.Editor`, `FlameAndBlame.PlayModeTests`.

---

## 2. Базові модулі в `main`

| Папка | Класи / інтерфейси | Роль і зв’язки DI |
| :--- | :--- | :--- |
| `Core/` | `GameLayers`, `GameplayContracts`, `GameSignals`, `Configs`, `FireConfig`, `HydrantConfig`, `JuiceConfig`, `RescueConfig`, `AxeConfig`, `PhysicsRagdollRig`, `BlameService`, `GameLoopService`, `GameSceneInstaller`, `GameConfigsInstaller` | Контракти (`IWaterInteractable`, `IChoppable`, `IHeatReceiver`, `IImpactBreakable`, `IFireTarget`, `IFireRegistry`, `IBlameTrackerService`, `IDamageService`), шари `6..11`, спільний реґдол `PhysicsRagdollRig`, облік провини (`Blame`), цикл сцени (`R`, `Esc`, перемога). |
| `Player/` | `PlayerInputReader : IInputReader`, `FirstPersonMotor : IKnockbackReceiver`, `HoseInteractor`, `PlayerInteractionController`, `PlayerToolSwitcher` | Пересування, Hydro-Jump, підйом драбиною, безпечне повернення з урахуванням розширених меж, перемикання інструментів (`1`/`2`), перенесення й кидання постраждалих (`E`), захист від підбирання крізь стіни (`Linecast`). |
| `Hydrant/` | `HydrantNozzle : IInteractable`, `WaterStreamEmitter`, `RogueHoseThruster`, `HoseVisualTether` | Двопрохідний `SphereCast` для води, реактивна віддача, `SetStowed`, скидання в `DroppedRogue` (`G`), візуальне відображення шланга. |
| `Tools/` | `FireAxeTool` | Пожежна сокира (`2`), сферична перевірка удару по `IChoppable`, проломи в блоках, вплив на балони та удар по рятованих із переходом у реґдол. Палаючі жарини далі передають жар. |
| `Fire/` | `FireNode : IWaterInteractable, IFireTarget, IHeatReceiver`, `FireRegistry : IFireRegistry` | Початкові осередки й неактивні точки (`DormantFireSocket`), ланцюгове нагрівання через `OverlapSphereNonAlloc`, гасіння, імунітет, підрахунок `ActiveFireCount` / `TotalFireCount`. |
| `Props/` | `BurnableStructureBlock : IChoppable, IWaterInteractable, IHeatReceiver, IImpactBreakable, IFireTarget`, `PropImpactReporter`, `GasCanisterProp`, `TrampolineBouncePad`, `ClimbableLadder`, `TriggerZoneRelay` | Універсальний будівельний блок, що прогорає (підлоги, місток, внутрішні стіни й перегородки, двері, барикади), а також динамічні меблі, балони, батут і драбина. |
| `Rescue/` | `RescueTarget`, `RescueRegistry : IRescueRegistry`, `RescueTargetHighlighter`, `RescueHighlightTracker`, `EvacuationZonePad` | 7 цілей (`Cat`, `Child`, `Adult`) із `PhysicsRagdollRig` у глибині кімнат, підсвічування в дусі R.E.P.O. та евакуація до пожежної машини. |
| `Juice/` | `ProceduralSoundBank`, `CameraJuiceController`, `JuiceFeedbackService`, `FireTruckBeaconFlasher` | Процедурні `AudioClip`, тряска камери, її опускання під час приземлення, розширення поля зору, маячки машини. |
| `UI/` | `GameHudPresenter` | HUD із `Fires Left`, `Rescued` і `PAYCHECK`, спливні повідомлення Blame, рамки R.E.P.O. та **Blame Receipt**. |
| `Editor/` | `MainSceneBuilderWindow` | `Tools/FlameAndBlame/Build MainGameScene` налаштовує шари, `FireConfig` та інші конфігурації, матеріали URP (`_EMISSION`), негорючий каркас і модульну сітку `BurnableStructureBlock`, осередки, `SceneContext` та `EditorBuildSettings`. |
| `Tests/` | `VerticalSlicePlayModeTests` | 19 PlayMode-тестів, зокрема ланцюгове поширення вогню, гасіння жарин, перемога, зарплата й F9. Прямі виклики методів потребують додаткової перевірки через ігрове керування. |

---

## 3. Поточна реалізація будинку, що прогорає

### 3.1 Негорючий каркас і модульна сітка блоків, що прогорають (`MainSceneBuilderWindow`)
Будинок поділено на **два шари геометрії**, щоб вогонь міг пропалювати перегородки й перекриття між кімнатами.

1. **Негорючий несучий каркас (`Environment`, статичні `BoxCollider` без `BurnableStructureBlock`).**
   - **Фундамент і підлоги першого поверху** (`Floor1_Main`, `Floor1_NorthWing`), **дах** (`Roof_*`), **зовнішні несучі стіни з вікнами та прорізами** (`Wall_South_*`, `Wall_West_*`, `Wall_EastWing_*`, `Wall_NorthWing_N/W/E`), **колони й несучі стовпи**.
   - **Сітка несучих балок другого поверху (`Floor2_Beam_*`)** складається з вузьких балок уздовж осей прольотів і прорізів (завширшки `~0.25–0.30 м`, верх на Y = 3.80 у Floor2_Beam_SouthEdge). До каркаса також належать **внутрішні сходи та їхні майданчики** (`InteriorStairsRamp`, `Floor2_EastWing_Landing`), **південний балкон** і **антресоль** (`Loft_Mezzanine_Slab`, `Loft_Access_Ramp`). Балки й сходи зберігають шляхи пересування після обвалу плит. Доступність усіх маршрутів потребує ігрової перевірки.
2. **Модульна сітка блоків, що прогорають (`BurnableStructureBlock`, 45 блоків — 23 плити, 17 перегородок, 1 місток, 1 барикада, 3 дверей).**
   - **Усі внутрішні міжкімнатні стіни й перегородки (`PartitionWall`).**
     - Попередні статичні `Wall_1F_KitchenNorth`, `Wall_1F_KitchenSouth`, `Wall_1F_StairWest`, `Wall_1F_BoilerWest`, `Wall_2F_BedroomEast`, `Wall_2F_OfficeWest` і ненесучі простінки між основним об’ємом і північним крилом (`Wall_North_1F_Mid` / `Wall_North_2F_*` поза дверними прорізами й колонами) поділяються на модульні секції `2.5–3.2 м` на основі `BurnableStructureBlock`.
   - **Двері й завали в проходах (`WoodenDoor`, `Barricade`)** утворюють перешкоди в дверних прорізах, які можуть прогоріти.
   - **Більшість плит другого поверху й місток (`FloorPanel`, `BridgePlank`).**
     - Перекриття другого поверху між балками зібрані з модульних `BurnableStructureBlock` (`FloorPanel`, розміри залежать від прольоту) замість монолітних статичних плит `Floor2_South`, `Floor2_Mid_*`, `Floor2_AtriumWalk_*`, `Floor2_North`, `Floor2_EastWing_HoleS/HoleN`, `Floor2_NorthWing_W`. Для всіх 23 плит waterCanBreakIntact = false. Прапорець true встановлено лише для BreakableBridge_Atrium. Проходи над сходами й наявні люки збережено.

### 3.2 Ланцюгове поширення вогню між блоками (`BurnableStructureBlock` + `FireNode` + `FireRegistry`)
1. **Спільний контракт `IFireTarget` (`Core/GameplayContracts.cs`).**
   - IFireTarget містить bool HasEverBurned { get; }.
   - `FireRegistry.RecalculateCounts()` однаково обчислює `ActiveFireCount` за `target.IsBurning` і `TotalFireCount` за `target.HasEverBurned` без приведення до конкретних типів.
   - Неактивні точки `Dormant` і цілі `BurnableStructureBlock`, які ще не загорілися, мають `IsBurning == false` та `HasEverBurned == false`. До фактичного займання вони не збільшують `ActiveFireCount` / `TotalFireCount`.
2. **Цикл горіння `BurnableStructureBlock` (`Intact -> CharredFragile (+ Burning) -> Collapsed`).**
   - **`ApplyHeat(float heatAmount, Vector3 sourcePos)`.**
     - Збільшує `_heat` (`0..1`), якщо період імунітету вже минув (`_fireImmuneUntil`). Починаючи з `_heat >= 0.4f` посилюється світіння вуглинок (`_EmissionColor` через `MaterialPropertyBlock`, матеріали Mat_BurnableWall, Mat_BurnableFloor і Mat_BreakableWood створюються з _EMISSION) і вмикається попереджувальний дим `charSmokeParticles`.
     - Коли нагрів досягає heatThreshold = 1.0, блок може зайнятися й залишитися в стані Intact. Через 16 с горіння він переходить у CharredFragile з 35 HP. Ще 6 с горіння спричиняють самовільний обвал. Сокира валить крихкий блок з одного удару через окрему гілку логіки.
     - Якщо блок ще не горить, імунітет після гасіння минув і `(_fireRegistry == null || _fireRegistry.CanIgniteMoreFires)`, блок **займається**. Встановлюються `_isBurning = true`, `HasEverBurned = true` і `_fireIntensity = 0.75f`, вмикається полегшений ефект `blockFireParticles` (**0 `PointLight`**), а блок реєструється або оновлюється через `_fireRegistry.NotifyFireStateChanged(this, extinguishedNow: false)`.
   - **Передача жару в ланцюгу (`TransferHeatToNeighbors`).**
     - Поки `_isBurning == true`, `BurnableStructureBlock`, як і активний `FireNode`, раз на `FireConfig.heatTransferInterval` (0.75 с) викликає `Physics.OverlapSphereNonAlloc(BoundsCenter, effectiveRadius, _heatBuffer, GameLayers.FireMask | GameLayers.EnvironmentMask, QueryTriggerInteraction.Collide)` і передає `heatPerSecondToNeighbors * dt` усім сусіднім `IHeatReceiver` (іншим `BurnableStructureBlock` і `FireNode`), крім себе.
     - Ефективний радіус від центра блока — `Mathf.Max(fireConfig.heatTransferRadius, halfMaxExtent + 2.8f)`. Він збільшується з урахуванням розміру блока. Переповнення буфера може виключити частину сусідів з обробки. Пряма видимість не перевіряється.
   - **Взаємодія з водою (`OnWaterHit`).**
     - Якщо блок горить (`_isBurning`), вода спершу гасить полум’я (ExtinguishPower * DeltaTime / defaultExtinguishHealth) й охолоджує `_heat` (`waterCoolingRate * dt`). З’являється пара, встановлюється `_fireImmuneUntil = Time.time + extinguishedImmunityDuration` і викликається `_fireRegistry.NotifyFireStateChanged(this, extinguishedNow: true)`. Так можна врятувати палаючу перегородку від випадкового руйнування.
     - Проламування цілого блока водою дозволяє прапорець waterCanBreakIntact. У поточній сцені його ввімкнено лише для містка. Стіни, двері й барикади (`PartitionWall`, `WoodenDoor`, `Barricade`) вода не руйнує у стані `Intact`. У `CharredFragile` воду потрібно утримувати **після** гасіння полум’я, щоб зруйнувати блок.
   - **Обвал і палаючі жарини**
     - Крихкий блок руйнується з одного удару. Цілі стіни й плити мають 220 HP, двері, барикада й місток — 110 HP. За шкоди від сокири 55 це 4 й 2 удари відповідно.
     - Під час обвалу палаючого блока з fallenEmberPile полум’я зберігається. Купа жарин переноситься вниз за результатом Raycast, залишається активним осередком і далі передає жар. Вода гасить її через тригер шару Fire. За відсутності купи горіння припиняється одразу.
     - Фізичні уламки вимикаються через 8 с. Купа жарин має окремий життєвий цикл. Сам обвал палаючого блока не гарантує протипожежного розриву.
     - ApplyImpactDamage валить крихкий блок за швидкості понад 4.5. Постійне навантаження вагою та зіткнення динамічних об’єктів, що падають, окремо не обробляються.

### 3.3 Налаштування темпу ланцюгового поширення (`FireConfig` + `MainSceneBuilderWindow`)
- `MainSceneBuilderWindow.CreateOrLoadConfigs()` явно синхронізує `FireConfig.asset` і позначає зміни до збереження через `EditorUtility.SetDirty(fireCfg)`.
  - `maxActiveFires = 14` (безпечна верхня межа кількості осередків, що горять одночасно)
  - heatTransferRadius = 4.6f
  - heatTransferInterval = 0.75f
  - heatPerSecondToNeighbors = 0.11f. Темп залежить від кількості джерел, інтенсивності й результатів вибірки колайдерів.
  - `waterCoolingRate = 1.0f`
  - passiveCoolingRate = 0.04f
  - `extinguishedImmunityDuration = 40f`
- BuildFires створює 3 початкові активні осередки й 4 неактивні точки. Вони прикріплені до меблів, зокрема до динамічних Rigidbody. Ліміт 14 діє під час займання від нагрівання. FireNode.Reignite самостійно ліміт не перевіряє.

### 3.4 Бюджет продуктивності й обмеження URP
- **Бюджет освітлення.** BurnableStructureBlock не створює Light. Сім об’єктів FireNode, зокрема неактивні точки, мають прив’язані джерела світла. Додаткове освітлення дають лампи й маячки машини.
- **Достроковий вихід.** Update спочатку обробляє таймер уламків. Холодний блок, який не горить і не має уламків, пропускає решту обробки, крім стану CharredFragile. Обвалений блок пропускає її за відсутності активної купи жарин. Палаючі жарини далі оновлюються.
- **Буфери й ефекти.** Спільний Collider[32] для передачі жару блоками, окремий Collider[16] у FireNode. По 3 фізичні уламки на блок із вимкненням через 8 с. maxParticles = 48 для полум’я блока і 36 для попереджувального диму.

---

## 4. Фізичні шари й матриця зіткнень
- `GameLayers.ApplyCollisionMatrix()` вмикає взаємні зіткнення шарів `Default=0`, `Environment=6`, `Player=7`, `Teammate=8` (історичний слот), `InteractableProp=9`. `Fire=10` і `WaterIgnore=11` виключено з матриці контактів. Фізичні запити використовують явні маски.
- Усі `BurnableStructureBlock` у станах `Intact` / `CharredFragile` належать до `Environment (6)`. Вони блокують рух, `Linecast` під час підбирання й беруть участь в `OverlapSphereNonAlloc` за маскою `FireMask | EnvironmentMask`. Їхні тимчасові уламки після `Collapse` переходять до `InteractableProp (9)`.
- Неактивні й палаючі `FireNode` належать до `Fire (10)` (`isTrigger = true`).

## 5. Відкриті ризики й межі перевірки станом на 29 листопада 2026 року

Аудит 015 виконано на `312c797`. Повторне звіряння підтвердило той самий HEAD і відсутність локальних змін у `Assets/_Project`, `Packages` і `ProjectSettings` на момент архітектурної перевірки.

- **Вогонь за межами рівня.** `MainSceneBuilderWindow.AttachFireNodeToProp` прикріплює осередки до динамічних меблів. `FireNode.Update` не повертає їх у доступну зону. Діагностичний повтор із `Kitchen_Island` залишив `FireNode_2` на Y = −2171,83 із `ActiveFireCount = 1`, `Rescued = 7/7` і `HasWon = false`. Повернення меблів у тесті й гасіння через `OnWaterHit` дали `0`, `7/7` і `HasWon = true`, включно з останньою премією $150. Виштовхнути меблі в порожнечу звичайним керуванням не вдалося.
- **Чек після перемоги.** Діагностика обох порядків підтвердила `6/7` за останнього порятунку та `7/7` за останнього гасіння. Останні премії становили $500 і $150. Тестовий штраф у тому самому кадрі й наступний вибух змінили показаний баланс в обох порядках. Виведення обмежене вісьмома групами, довгий текст виходить за межі панелі.
- **Підбирання шланга.** Перший повний прогін аудиту дав 18/19 із помилкою `DropHose` на рядку 185. Повторні повні прогони пройшли. Діагностика з `G` і `E` через Input System відтворила промах по брандспойту після кроку фізики. За `CanInteract == true` промінь із `Main Camera` промахнувся, а промінь із `CameraPivot` влучив. `CameraJuiceController.LateUpdate` змінює локальну позицію камери після фіксації тестової пози. Промах повторився навіть із зафіксованим `Rigidbody` та вимкненою інтерполяцією. Після усунення зміщення камери контрольний прогін дав змогу підібрати рухомий брандспойт через `E` за активної реактивної тяги. Ручна перевірка в Player залишається частиною приймання.
- **Нагрівання сусідів.** Під час аудиту запит блока повернув 39 колайдерів за місткості буфера 32, включно з негорючою геометрією. `GetComponentInParent` викликається після заповнення буфера. У ланцюжку `Floor2_South_1 → _2 → _3` обвал холодного `_2` залишив `_3` у радіусі `_1`. Один виклик поточної передачі жару змінив `Heat01` у `_3` з `0` до `0.061875`.
- **Цілі порятунку на перекритті.** `Collapse` вимикає колайдер до читання `bounds`. Під час живого повтору габарити `Floor2_South_2` змінилися з `3 × 0,2 × 4,5 м` до нуля. Усі три цілі стояли на плиті до обвалу. Кіт і дитина біля країв залишилися в стані `Waiting` у момент обвалу.
- **Фізика й часто виконувані ділянки коду.** Сокира виконує удар з `Update`. Обвал і ввімкнення реґдолу можуть відбуватися з `Update`. Підказка кидка форматується щокадру. Підпис рамки вже кешується за іменем і масою в `PushRescueBracket`. Виміри GC і FPS на цільовому ПК ще попереду.
- **Розбіжності з GDD.** Реґдол пожежника й обвал від постійної ваги відсутні. Палаючі жарини продовжують ланцюг після удару сокирою. Штраф за травму того, кого рятують, реалізований для сокири. Інші RescueHitSignal дають ігровий відгук. Рішення щодо цих вимог залишається за користувачем і геймдизайнером.
- **Історичні залежності.** Шар Teammate, HydrantConfig.teammateImpulse, невикористовуваний CreateTeammateYellClip, посилання на Unity.AI.Navigation в asmdef, пакети AI Navigation і Multiplayer Center у маніфесті. Активних NavMeshAgent немає.
- **DI.** У BurnableStructureBlock.Construct реєстр, конфігурацію, SignalBus і Blame оголошено необов’язковими. Успішна валідація може приховати відсутність ігрового сервісу.
- **Перевірки в редакторі й Player.** Під час аудиту компіляція дала 0 помилок і попереджень, Zenject перевірив одну сцену. PlayMode 18/19 → окремий DropHose 1/1 → повний прогін 19/19 (33.15 с). Архітектурна переперевірка через CLI у відкритому Unity `6000.3.25f1` дала 19/19 за 33.53 с. Windows x64 під час аудиту зібрався за 22.2 с, D3D11 і D3D12 пройшли перевірку запуску. Повне ручне проходження Windows Player ще не підтверджено.
- **Git.** `git lfs fsck --pointers` підтверджує сирий blob `URP.png` у HEAD за активного фільтра LFS. Робочі байти збігаються з HEAD за `git hash-object --no-filters`. Git не відстежує `.idea/` та скіл аудитора. Відповідність пар `.meta` й унікальність GUID пройшли перевірку 015.
- **HUD.** PaycheckChangedSignal оновлює заробіток і утримання. F9 приховує підказку керування. У коді є статуси HERO BONUS, CAREFUL..., IN DEBT — FIRED!. Для затверджених назв у GDD потрібне рішення геймдизайнера.

Для переперевірки див. FireNode.Update, BurnableStructureBlock.Collapse/DropStandingRescueTargets/TransferHeatToNeighbors, RescueRegistry.NotifyRescued, GameLoopService.EvaluateWinCondition, GameHudPresenter.HandleAllObjectivesCompleted/RefreshVictorySummary, VerticalSlicePlayModeTests.DropHose_ActivatesRogueThruster_And_GrabRestoresHeldState.

## 6. Технічні зміни до подання

### 6.1 P0. Підсумок зміни

- `RescueRegistry.NotifyRescued` і `FireRegistry.NotifyFireStateChanged` спочатку фіксують стан і перераховують реєстр. Синхронні події порятунку й гасіння проводять винагороду в `BlameService`, після чого публікуються лічильники й сигнал «усі осередки загашено». `GameLoopService : ILateTickable` перевіряє прогрес після фізики й синхронних обробників того самого кадру. Штраф завершальної дії має потрапити до відомості до закриття.
- Якщо активних осередків 0 і всі цілі евакуйовано, `BlameService.CloseShift(int rescued, int rescueTotal)` одноразово закриває відомість і повертає незмінний `ShiftReceiptSnapshot` із кількістю врятованих та осередків, заробітком, штрафами, підсумком і незалежною копією згрупованих інцидентів. `GameLoopService` встановлює `HasWon` і публікує `AllObjectivesCompletedSignal(ShiftReceiptSnapshot Receipt)` рівно один раз. HUD і чек одразу використовують знімок, зокрема суми й лічильники. Відкладений вибух після закриття має фізику й ефекти, а зафіксований підсумок зберігається. `R` починає нову зміну.
- У чеку показувати сім найдорожчих груп. Якщо груп вісім або більше, наступний рядок `OTHER INCIDENTS` містить кількість окремих записів і сумарний штраф за рештою груп. За однакової суми сортувати за категорією й назвою. Заголовок, суми та підказку `R` закріпити. Список переносить рядки й прокручується під маскою, якщо текст не вміщається. Прокручування через New Input System працює із захопленим курсором. Статуси HUD — `BONUS HERO` від $200, `ON THIN ICE` від $0 до $199, `IN DEBT` за від’ємного балансу. `FIRED!` показується за від’ємного підсумку. Премії за гасіння, кота й людину становлять $150, $300 і $500. Прямий удар сокирою по тому, кого рятують, коштує $450.

### 6.2 P0. Доступність обов’язкових осередків

- `FireNode` перевіряє фізичну позу об’єкта-носія й позу осередку перед передачею жару та вибіркою приймачів, зокрема в станах `Dormant`, `HeatingUp` і `Extinguished`. Перевіряти, що всі компоненти позиції й обертання скінченні, а позиція відповідає горизонтальним і нижній межам `GameLayers` та верхній межі, підтвердженій геометрією сцени. Для скінченної пози всередині рівня окремо перевіряти, чи осередок стійко застряг у суцільній геометрії. Це локальна перевірка доступності для струменя. Маршрути перевіряються в Player.
- Для семи осередків і точок займання задати рознесені світові позиції в південному дворі, Y = 1.2 і Z = −15.5, X = −5, −2, 1, 4, 7, 10, 12.5. Діагностика підтвердила відсутність перешкод у сфері 1.05 м і шлях струменя від Z = −17.6 з опорою на `YardGround`. Прив’язати їх через серіалізовані дані `FireNode`. Ті самі позиції задає `MainSceneBuilderWindow.BuildFires`. У поточній сцені внести точкову зміну серіалізованих даних. Якщо осередок недоступний, від’єднати той самий об’єкт від носія через `SetParent(null, false)`, встановити збережену коректну позу й масштаб. Синхронізувати колайдер до наступного запиту. Зберегти стан, інтенсивність, імунітет, `HasEverBurned`, VFX і той самий запис `IFireTarget`. Під час перенесення лічильники й зарплата зберігають свої значення. За фізичний стан меблів і далі відповідає їхній `Rigidbody`.
- Для перемоги, як і раніше, потрібні `ActiveFireCount == 0` та евакуація всіх цілей. Відновлення палаючого осередку дає виконати умову водою. Вимкнення та знищення осередку під час зміни не може підміняти відновлення.

### 6.3 Rogue Hose і фізична обробка вводу

- `HoseInteractor` приймає `G`, `PlayerInteractionController` — `E`. Обробники записують одноразовий намір. Ігровий запит і переміщення фізичного тіла виконуються у фізичному тику. Підказка та дія беруть промінь зі стабільного `FirstPersonMotor.CameraPivot` та однаково перевіряють шар, дальність, найближче влучання, перешкоду й `CanInteract`. `Main Camera` зберігає тряску та зміщення під час приземлення. Завчасне `E` не очікує на завершення затримки. Зберігаються `0.15 с` захисту шаром, `0.20 с` до підбирання, перемикання `1`/`2`, зупинка `RogueHoseThruster` у `Held` та скидання від надмірного тиску.
- Під час переходів `Held` ↔ `DroppedRogue` передати фізичному тілу одну скінченну світову позу й узгоджено встановити батьківський об’єкт, kinematic, gravity, trigger, шар та інтерполяцію. Для фізичної пози використовувати `Rigidbody.position/rotation`. Перед захопленням перевіряти фактичний колайдер. Зберегти незалежність `CharacterController` і динамічного шланга. Віддача `IKnockbackReceiver.ApplyImpulse` додається до `FirstPersonMotor.ExternalVelocity`, а рух виконує `CharacterController.Move`. Вода й реактивний шланг прикладають сили у фізичному тику.

### 6.4 Передача жару й обвал

- Розширити `IHeatReceiver` методом `bool TryGetHeatReceiverCollider(out Collider collider)`, а `IFireRegistry` — методом `void TransferHeat(IHeatReceiver source, Vector3 center, float radius, float amount)`. `FireRegistry` використовує вже зареєстровані цілі пожежі, їхні кешовані колайдери й `Collider.ClosestPoint`. У межах радіуса викликати `ApplyHeat` один раз на приймач за імпульс. Якщо цілі конкурують за ліміт, враховувати відстань до колайдера, потім стабільний порядок об’єктів у сцені. Зберегти поточні радіуси, період, формулу інтенсивності й імунітет. Критерій профілювання — після прогріву вибірка, сортування й пошук компонентів не виділяють пам’ять. Вода гасить жарини через чинний тригер `Fire`, а їхнє горіння враховується в реєстрі.
- **На погодженні з власником GDD.** Для передачі між будівельними блоками доповнити радіус правилом спільної грані або шва. Початкова пропозиція для поточних прямокутних блоків — зазор уздовж однієї осі до `0.35 м` і додатне перекриття вздовж двох інших. Зв’язок `_1 → _3` через `3 м` вилучається, `_1 → _2 → _3` зберігається. Жарини далі горять і піддаються гасінню, але припиняють передавати жар. В ізольованій діагностиці з холодного старту радіус запалив B і C одночасно на `9.75 с`. Запропоноване сусідство дало займання B на `9.75 с`, C на `19.50 с`. З обваленим B нагрівання C залишалося на `0` упродовж `21 с`. Під час діагностики на реальні блоки подавали контрольовані імпульси `ApplyHeat` із вимкненою штатною передачею. Темп на всіх поверхах, ліміт і поширення через перешкоди для рухомих `FireNode` ще потрібно перевірити й погодити. До затвердження діє поточне правило передачі.
- `BurnableStructureBlock.Collapse` зберігає `Bounds` і визначає, хто стоїть на плиті чи містку, до вимкнення `solidCollider`. Потім скидає кожну знайдену ціль один раз. Перебір семи зареєстрованих цілей усуває ризик, що колайдери меблів витіснять їх із вибірки. Перевірити найближчу опору, зокрема край плити й сусідню балку. Запис штрафу та сповіщення завершувати до перевірки перемоги. Таймери самовільного обвалу й деактивація фізичних уламків обробляються у `FixedUpdate`. `FireAxeTool` залишає ввід і анімацію в `Update` та виконує один удар у `FixedUpdate`. `RescueTarget` переносить перевірку опори й перехід у реґдол на фізичний тик. Чинні виклики від води, батута й зіткнень зберігають фізичний контекст.
- `BurnableStructureBlock.Construct(IFireRegistry, FireConfig, SignalBus, IBlameTrackerService, IRescueRegistry)` потребує всіх ігрових залежностей через наявні `GameSceneInstaller` і `GameConfigsInstaller`. VFX сцени можуть бути відсутні. Кешувати текст кидка під час зміни цілі, яку несуть. Скорочувати повторні `GetComponentInParent` у підтверджених часто виконуваних ділянках коду із захистом від зміни власника колайдера, вимкнення або знищення. Імена, маса й колір R.E.P.O. зберігають чинну логіку.
- **На погодженні з власником GDD.** За жорсткий контакт тіла того, кого рятують, запропоновано окремий штраф $200 від `14 м/с` швидкості зближення вздовж нормалі, щонайбільше один за епізод реґдолу. Калібрувати в Player на коті, дитині й дорослому. Змивання, кидок і чистий відскок від батута залишають евакуацію доступною. Рішення про перенесення перекидання пожежника й обвалу від постійної ваги залишається за користувачем.

### 6.5 Очищення й випуск

- Видалити історичні символьні посилання на Teammate після перевірки шару `8` у сцені й префабах. Залишити слот вільним без зсуву `9..11`. Прибрати слот `8` з матриці й масок води. Видалити невикористовуване поле з `HydrantConfig` і його `.asset`, генератор вигуку, який більше не викликається, і застарілі назви тестів. Матеріали з історичними іменами використовують поточна сцена й генератор сцени.
- Видалити AI Navigation із трьох `.asmdef` та маніфесту після перевірки посилань на компоненти й GUID пакета. Оновити lock-файл через Unity. Нормалізацію `URP.png` у LFS зі збереженням байтів і `.meta` зафіксувати окремою невеликою зміною. Перевірити новий коміт через `git lfs fsck` і доступність об’єкта LFS за чистого checkout. Локальні файли Rider можна виключити в `.git/info/exclude`.
- Обов’язкове приймання охоплює Zenject на збереженій сцені, цільові регресійні тести й повний PlayMode без повторних спроб, збірку Windows x64, запуск D3D11/D3D12 і повне ручне проходження Windows Player зі справжнім керуванням. `MainSceneBuilderWindow.BuildAndValidate` викликає генератор і перезаписує сцену. Для перевірки використовувати `C:\Users\timer\AppData\Local\Unity\bin\unity.exe` та окремі команди валідації, тестів і збірки Player.
