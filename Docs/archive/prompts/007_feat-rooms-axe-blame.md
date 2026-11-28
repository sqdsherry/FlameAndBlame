# 007 — Review of `feat/rooms-axe-blame`

- **Дата:** 2026-11-28
- **Ветка:** `feat/rooms-axe-blame` (от `8ff4ab7`, изменения в рабочем дереве, не закоммичены)
- **Роль:** Reviewer (`unity-gamejam-reviewer`)
- **Вердикт:** `REQUEST CHANGES` (2 `BLOCKER`, 5 `MAJOR`, 5 `MINOR`)

---

## 1. Запрос пользователя (Чек-лист для Ревьюера)

> Чек-лист для Ревьюера (feat/rooms-axe-blame)
>
> Ревьюер должен проверить работу по SKILL.md и следующим пунктам:
>
> Гит, .meta, удаление AI-тиммейта и Zenject
>  Ветка feat/rooms-axe-blame создана от актуального main; файлы в Docs/ не редактировались Кодером.
>  Полностью удалены Teammate/ (TeammateAIController, TeammatePhysicsHybrid), TeammateConfig.cs, TeammateConfig.asset и их .meta (нет осиротевших .meta!).
>  В сцене MainGameScene.unity нет ни одного NavMeshAgent, NavMeshSurface или NavMeshObstacle (проблемное сообщение NavMesh при запуске Windows Player устранено).
>  Ноль Instance-синглтонов, ноль static event, ноль FindObjectsByType в runtime-скриптах.
>  AxeConfig добавлен в GameConfigsInstaller; BlameService : IBlameTrackerService, IDamageService забинжен в GameSceneInstaller; новые сигналы (BlameIncidentRecordedSignal, ToolEquippedSignal, AxeSwungSignal) объявлены, все подписки и процедурные AudioClip очищаются в Dispose()/OnDestroy().
> Комнаты, ассеты, топор и Blame
>  Дом разделён на узнаваемые комнаты (1-й этаж: Холл/Атриум, Кухня, Гостиная, Восточный коридор/Лестница; 2-й этаж: Галерея-мостик + Балкон, Детская/Спальня, Кабинет) с мебелью (CC0 из Assets/_Project/Art/ или многодетальные URP-модели), корректными коллайдерами и без розовых шейдеров.
>  Взаимозаменяемые инструменты (1 / 2): переключение на топор (2) корректно прячет шланг (SetStowed(true)) без сброса в DroppedRogue; G по-прежнему сбрасывает активный шланг; подбор на E возвращает шланг в руки.
>  Топор и баррикады: ChopableBarricade не разрушается струёй воды (OnWaterHit), но рубится топором (IChoppable), рассыпается на физические обломки без [Inject] и открывает путь по лестнице/комнатам.
>  Система Blame: IBlameTrackerService записывает конкретные инциденты (по комнатам/пропам, баллонам, потолкам, баррикадам, бонку и стильному запуску котов/жителей); на HUD работают живые тосты и итоговый Blame Receipt с агрегацией без LINQ в hot path.
> Багфиксы ревью 005, Unity CLI и тесты
>  Закрыт вылет за пределы двора: установлены 18-метровые невидимые границы двора + потолок; при Y < -5f или выходе за пределы FirstPersonMotor, HydrantNozzle и RescueTarget безопасно возвращаются в игровую зону.
>  Закрыт подбор сквозь стены: PlayerInteractionController.TryFindInteractable проверяет EnvironmentMask в Raycast и Physics.Linecast до цели.
>  Пройдена живая проверка через unity CLI: unity recompile (0 ошибок), MainSceneBuilderWindow.BuildAndValidate() (0 ошибок Zenject), unity command test run --mode playmode (все тесты в VerticalSlicePlayModeTests.cs зелёные), unity command console get --level error (пусто).

---

## 2. Что уже подтверждено и прошло проверку

- Ветка `feat/rooms-axe-blame` создана от актуального `main` (`8ff4ab7`).
- Папка `Teammate/`, `TeammateConfig.cs`, `TeammateConfig.asset` и их `.meta` удалены; `.meta`-целостность по `Assets/` — `missing: 0`, `orphaned: 0`.
- В `MainGameScene.unity` нет `NavMeshAgent`, `NavMeshSurface`, `NavMeshObstacle`; `NavMesh-Environment.asset` удалён; в `Assets/_Project/Scripts/` нет упоминаний `NavMesh`.
- Запрещённые паттерны в runtime-скриптах (`FindObjectOfType`, `FindObjectsByType`, `GameObject.Find`, `Instance`, `static event`, `using UnityEditor`, `Camera.main`, `System.Linq`): `0`.
- `SafetyBoundaries` (4 стены высотой 18 м + потолок) добавлены; в `FirstPersonMotor` и `RescueTarget` есть возврат при выходе за границы/вниз; в `PlayerInteractionController.TryFindInteractable` добавлена проверка `EnvironmentMask` + `Physics.Linecast`.
- Unity CLI (`6000.3.25f1`): `recompile` — 0 ошибок; `BuildAndValidate()` — 0 ошибок; `PlayModeTests` — **13 / 13 Passed** (`15.58s`); `groundTruth.consoleErrors: 0`.

---

## 3. Найденные проблемы (`REQUEST CHANGES`)

### BLOCKER
1. **`GameHudPresenter.OnDestroy()` не отписывается от `ToolEquippedSignal` и `BlameIncidentRecordedSignal`** (`Assets/_Project/Scripts/UI/GameHudPresenter.cs:97-98, 127-138`).
2. **Не выполнена планировка комнат и наполнение мебелью/ассетами** (`Assets/_Project/Scripts/Editor/MainSceneBuilderWindow.cs:478-644, 1229-1251`, отсутствует `Assets/_Project/Art/`): дом остался в геометрии прошлой ветки, без перегородок/дверей и тематической мебели комнат (даже существующие `CreateChairProp`/`CreateMonitorProp` не вызваны).

### MAJOR
1. **Конфликт `1/2` с `G` (бросок) и `E` (подбор шланга)** (`HydrantNozzle.cs:124-158`, `HoseInteractor.cs:46-55, 78-88`):
   - Бросок на `G` при спрятанном шланге (`IsStowed == true`) оставляет меш невидимым в `DroppedRogue`.
   - Подбор шланга на `E` при активном топоре (`ActiveSlot == 1`) делает оба инструмента одновременно видимыми и срабатывающими на ЛКМ.
2. **У `ChopableBarricade` нет физических обломков и частиц** (`MainSceneBuilderWindow.cs:1561`): в `ConfigureEditor` передаётся `System.Array.Empty<Rigidbody>()` и `null`.
3. **Тосты Blame не исчезают + нет привязки пропов к комнатам/приборам** (`GameHudPresenter.cs:44, 140-155`; `MainSceneBuilderWindow.cs:1405-1411`): `_toastTimers` не тикают в `Update()`, а `AddDamageReporter` не вызывает `ConfigureBlame(...)`.
4. **Кодер изменил `Docs/TDD.md` (и в дереве есть правка `.agents/skills/unity-trailer-director/SKILL.md`)** — нарушение правила `Docs/` (файлы в `Docs/` не редактируются Кодером).
5. **Топор портит материал `Mat_TeammateSkin.mat`** (`MainSceneBuilderWindow.cs:1092, 1857`): `CreateVisualPart(..., useCustomColor: true)` перезаписывает `Mat_TeammateSkin.mat` в красный цвет для лезвия топора.

### MINOR
1. `VerticalSlicePlayModeTests.InteractionRaycast_BlockedByWall_And_OutOfBoundsRespawnsSafely` (`VerticalSlicePlayModeTests.cs:595-607`) не тестирует блокировку `E` стеной.
2. `ChopableBarricade.cs:131` (`180`) и `RescueTarget.cs:406` (`450`) хардкодят доллары вместо чтения из `AxeConfig`.
3. Остались мелкие следы тиммейта (`HydrantConfig.teammateImpulse`, `WaterStreamEmitter.cs:211`, `ProceduralSoundBank.CreateTeammateYellClip()`, `GameLayers.Teammate`, `Mat_Teammate*`); `HydrantNozzle.FixedUpdate` проверяет только `y < -5f` без XZ-границ.
4. `HydrantNozzle.SetVisualsVisible` каждый раз вызывает `GetComponentsInChildren<MeshRenderer>(true)` вместо кэширования.
5. `Assets/TutorialInfo/Icons/URP.png` помечен `M` из-за LFS-атрибута (не коммитить).
