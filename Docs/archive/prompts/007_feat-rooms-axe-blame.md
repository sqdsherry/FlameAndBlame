# 007 — рев’ю `feat/rooms-axe-blame`

- **Дата** — 2026-11-28
- **Гілка** — `feat/rooms-axe-blame` (від `8ff4ab7`, зміни в робочому дереві без коміту)
- **Роль** — рев’юер (`unity-gamejam-reviewer`)
- **Вердикт** — `REQUEST CHANGES` (2 `BLOCKER`, 5 `MAJOR`, 5 `MINOR`)

---

## 1. Запит користувача (чекліст для рев’юера)

> Чекліст для рев’юера (feat/rooms-axe-blame)
>
> Рев’юер має перевірити роботу за SKILL.md і такими пунктами.
>
> Git, .meta, вилучення напарника зі ШІ й Zenject
>  Гілку feat/rooms-axe-blame створено від актуальної main. Кодер не змінював файли у Docs/.
>  Повністю вилучено Teammate/ (TeammateAIController, TeammatePhysicsHybrid), TeammateConfig.cs, TeammateConfig.asset і їхні .meta. Непарних .meta немає.
>  У сцені MainGameScene.unity немає жодного NavMeshAgent, NavMeshSurface чи NavMeshObstacle. Проблемне повідомлення NavMesh під час запуску Windows Player усунено.
>  Нуль синглтонів Instance, нуль static event, нуль FindObjectsByType у скриптах часу виконання.
>  AxeConfig додано до GameConfigsInstaller. BlameService : IBlameTrackerService, IDamageService прив’язано в GameSceneInstaller. Нові сигнали (BlameIncidentRecordedSignal, ToolEquippedSignal, AxeSwungSignal) оголошено. Усі підписки й процедурні AudioClip очищаються в Dispose()/OnDestroy().
> Кімнати, ресурси, сокира й Blame
>  Будинок поділено на впізнавані кімнати (перший поверх — хол/атріум, кухня, вітальня, східний коридор/сходи. Другий — галерея-місток і балкон, дитяча/спальня, кабінет). Є меблі (CC0 з Assets/_Project/Art/ або деталізовані URP-моделі), коректні колайдери й немає рожевих шейдерів.
>  Взаємозамінні інструменти (1 / 2). Перемикання на сокиру (2) правильно ховає шланг (SetStowed(true)) без скидання в DroppedRogue. G і далі скидає активний шланг. Підбирання на E повертає шланг у руки.
>  Сокира й барикади. Струмінь води (OnWaterHit) залишає ChopableBarricade цілою. Сокира (IChoppable) рубає її, розсипає на фізичні уламки без [Inject] і відкриває шлях сходами чи кімнатами.
>  Система Blame. IBlameTrackerService записує конкретні інциденти за кімнатами, об’єктами, балонами, стелею, ударами й ефектними запусками котів чи мешканців. HUD показує спливні повідомлення і підсумковий Blame Receipt з агрегацією без LINQ у часто виконуваній ділянці коду.
> Виправлення з рев’ю 005, Unity CLI й тести
>  Вихід за межі двору закрито. Встановлено невидимі межі заввишки 18 м і стелю. За Y < -5f або виходу за межі FirstPersonMotor, HydrantNozzle і RescueTarget безпечно повертаються в ігрову зону.
>  Підбирання крізь стіни закрито. PlayerInteractionController.TryFindInteractable перевіряє EnvironmentMask у Raycast і Physics.Linecast до цілі.
>  Пройдено перевірку в під’єднаному редакторі через unity CLI: unity recompile (0 помилок), MainSceneBuilderWindow.BuildAndValidate() (0 помилок Zenject), unity command test run --mode playmode (усі тести у VerticalSlicePlayModeTests.cs пройшли), unity command console get --level error (порожньо).

---

## 2. Що підтверджено й пройшло перевірку

- Гілку `feat/rooms-axe-blame` створено від актуальної `main` (`8ff4ab7`).
- Папку `Teammate/`, `TeammateConfig.cs`, `TeammateConfig.asset` і їхні `.meta` видалено. Відповідність `.meta` в `Assets/` — `missing: 0`, `orphaned: 0`.
- У `MainGameScene.unity` немає `NavMeshAgent`, `NavMeshSurface`, `NavMeshObstacle`. `NavMesh-Environment.asset` видалено. У `Assets/_Project/Scripts/` немає згадок `NavMesh`.
- Заборонені шаблони в скриптах часу виконання (`FindObjectOfType`, `FindObjectsByType`, `GameObject.Find`, `Instance`, `static event`, `using UnityEditor`, `Camera.main`, `System.Linq`) — `0`.
- Додано `SafetyBoundaries` (4 стіни заввишки 18 м і стеля). У `FirstPersonMotor` і `RescueTarget` є повернення в разі виходу за межі чи падіння вниз. До `PlayerInteractionController.TryFindInteractable` додано перевірку `EnvironmentMask` і `Physics.Linecast`.
- Unity CLI (`6000.3.25f1`). `recompile` — 0 помилок, `BuildAndValidate()` — 0 помилок, `PlayModeTests` — **пройшли 13 / 13** (`15.58s`), `groundTruth.consoleErrors: 0`.

---

## 3. Виявлені проблеми (`REQUEST CHANGES`)

### BLOCKER
1. **`GameHudPresenter.OnDestroy()` не відписується від `ToolEquippedSignal` і `BlameIncidentRecordedSignal`** (`Assets/_Project/Scripts/UI/GameHudPresenter.cs:97-98, 127-138`).
2. **Планування кімнат і наповнення меблями та ресурсами відсутні** (`Assets/_Project/Scripts/Editor/MainSceneBuilderWindow.cs:478-644, 1229-1251`, немає `Assets/_Project/Art/`). Будинок залишився з геометрією попередньої гілки, без перегородок, дверей і тематичних меблів. Навіть наявні `CreateChairProp`/`CreateMonitorProp` не викликаються.

### MAJOR
1. **Конфлікт `1/2` з `G` (кидання) та `E` (підбирання шланга)** (`HydrantNozzle.cs:124-158`, `HoseInteractor.cs:46-55, 78-88`).
   - Кидання через `G`, коли шланг захований (`IsStowed == true`), залишає меш невидимим у `DroppedRogue`.
   - Підбирання шланга через `E` з активною сокирою (`ActiveSlot == 1`) робить обидва інструменти видимими одночасно. Обидва спрацьовують на ЛКМ.
2. **У `ChopableBarricade` немає фізичних уламків і частинок** (`MainSceneBuilderWindow.cs:1561`). У `ConfigureEditor` передаються `System.Array.Empty<Rigidbody>()` і `null`.
3. **Спливні повідомлення Blame не зникають. Об’єкти не прив’язані до кімнат і приладів** (`GameHudPresenter.cs:44, 140-155`, `MainSceneBuilderWindow.cs:1405-1411`). `_toastTimers` не зменшуються в `Update()`, а `AddDamageReporter` не викликає `ConfigureBlame(...)`.
4. **Кодер змінив `Docs/TDD.md`**. Порушено правило `Docs/`, за яким кодер залишає ці файли без змін.
5. **Сокира псує матеріал `Mat_TeammateSkin.mat`** (`MainSceneBuilderWindow.cs:1092, 1857`). `CreateVisualPart(..., useCustomColor: true)` перезаписує `Mat_TeammateSkin.mat` червоним кольором для леза.

### MINOR
1. `VerticalSlicePlayModeTests.InteractionRaycast_BlockedByWall_And_OutOfBoundsRespawnsSafely` (`VerticalSlicePlayModeTests.cs:595-607`) не тестує блокування `E` стіною.
2. `ChopableBarricade.cs:131` (`180`) і `RescueTarget.cs:406` (`450`) містять жорстко задані суми. Їх слід читати з `AxeConfig`.
3. Залишилися дрібні сліди напарника (`HydrantConfig.teammateImpulse`, `WaterStreamEmitter.cs:211`, `ProceduralSoundBank.CreateTeammateYellClip()`, `GameLayers.Teammate`, `Mat_Teammate*`). `HydrantNozzle.FixedUpdate` перевіряє лише `y < -5f` без меж XZ.
4. `HydrantNozzle.SetVisualsVisible` щоразу викликає `GetComponentsInChildren<MeshRenderer>(true)` без кешування.
5. `Assets/TutorialInfo/Icons/URP.png` позначено `M` через атрибут LFS. Виключити з коміту.
