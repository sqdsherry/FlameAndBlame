# Архів 001 — `feat/two-story-hydro-parkour`

- **Дата** — 2026-11-27
- **Гілка** — `feat/two-story-hydro-parkour` → `main`
- **Вердикт** — `APPROVE`

## Обсяг змін і коміти
1. **`49faa28`** — `Update agent skills, docs, and 2-floor vertical slice mechanics`
   - Додано `Docs/GDD.md`, `Docs/TDD.md` і `Docs/REVIEW_LOG.md`, оновлено `.agents/skills/` (`unity-gamejam-architect`, `unity-gamejam-reviewer`).
   - Додано `BreakableFloorSection`, `ClimbableLadder`, `TrampolineBouncePad` і `TriggerZoneRelay`.
   - Розширено `FirstPersonMotor` (загасання імпульсу Hydro-Jump, `LaunchExternal`, підйом драбиною, `PlayerLandedSignal` із нульовою шкодою від падіння, шкода від удару об `BreakableFloorSection`), `TeammatePhysicsHybrid` (виявлення падіння від втрати опори над проломом, промінь відновлення на 12 м), `TeammateAIController` (вибір насамперед доступної цілі через `NavMesh.CalculatePath`), `JuiceFeedbackService` / `ProceduralSoundBank` / `CameraJuiceController` (опускання камери під час приземлення, процедурні звуки відскоку, ламання дерева й жорсткого приземлення та `Dispose`), `MainSceneBuilderWindow` і `VerticalSlicePlayModeTests`.
2. **`2104a77`** — `Rebuild MainGameScene with 2-floor parkour materials and assets`
   - Перезібрано `Assets/_Project/Scenes/MainGameScene.unity`, додано 5 матеріалів URP (`Mat_Asphalt`, `Mat_BeaconBlue`, `Mat_BreakableWood`, `Mat_EvacPadYellow`, `Mat_TrampolineBlue`) і їхні `.meta`, оновлено `Assets/Settings/Mobile_RPAsset.asset`.
3. **`9aab04d`** — `Fix NavMeshPath field initializer in TeammateAIController`
   - Виправлено збій під час виконання, зафіксований у консолі Unity.
     - `UnityException: InitializeNavMeshPath is not allowed to be called from a MonoBehaviour constructor (or instance field initializer), call it in Awake or Start instead. Called from MonoBehaviour 'TeammateAIController' on game object 'Teammate_Bob'.`
     - `NullReferenceException` у `TeammateAIController.PickTarget()` (`NavMesh.CalculatePath`).
   - Ініціалізацію `new NavMeshPath()` перенесено з ініціалізатора поля до `Awake()` із захистом `_pathCache ??= new NavMeshPath()` у `PickTarget()`.
4. **Рев’ю й підготовка до злиття (`Docs/GDD.md`, `Docs/REVIEW_LOG.md`, `Docs/archive/prompts/001_feat-two-story-hydro-parkour.md`)**
   - Закомічено оновлення `Docs/GDD.md` від користувача (`EvacuationZonePad`, асиметричний двоповерховий будинок, огляд цілей порятунку), оновлено журнал рев’ю і злито в `main` через `--no-ff`.

## Результати перевірки
- **Відповідність `.meta` (`Assets/`)** — 0 відсутніх і 0 непарних файлів `.meta`.
- **Компіляція (`dotnet build --no-dependencies`)** — `FlameAndBlame.Runtime.csproj`, `FlameAndBlame.Editor.csproj` і `FlameAndBlame.PlayModeTests.csproj` зібрано з 0 попереджень і 0 помилок.
- **Zenject, фізика й збірка.** Усі 3 нові сигнали (`PlayerLandedSignal`, `TrampolineBounceSignal`, `FloorBreachedSignal`) оголошено в `GameSceneInstaller`. Відписка виконується в `JuiceFeedbackService.Dispose()`. 3 нові `AudioClip` знищуються в `ProceduralSoundBank.Dispose()`. Буфери `NonAlloc` використовуються в `BreakableFloorSection` і `TrampolineBouncePad`. `MainGameScene.unity` увімкнено за індексом `0` в `EditorBuildSettings.asset`.
- **Unity Editor / MCP** — під час фінального злиття недоступний (`ECONNREFUSED localhost:6400`). Повторний живий прогін у Play Mode після `9aab04d` ще попереду.
