# Архів 002 — `feat/house-and-rescue`

- **Дата** — 2026-11-27
- **Гілка** — `feat/house-and-rescue` → `main`
- **Вердикт** — `APPROVE`

## Обсяг змін і внесені виправлення
1. **Асиметричний будинок, пожежна машина й система порятунку**
   - Додано `PhysicsRagdollRig`, `RescueConfig`, `FireTruckBeaconFlasher`, `PlayerInteractionController`, `EvacuationZonePad`, `RescueHighlightTracker`, `RescueRegistry`, `RescueTarget` і `RescueTargetHighlighter`.
   - Розширено `GameSceneInstaller`, `GameConfigsInstaller`, `GameSignals`, `GameplayContracts`, `GameLoopService`, `FirstPersonMotor`, `HoseInteractor`, `BreakableFloorSection`, `TrampolineBouncePad`, `TeammatePhysicsHybrid`, `JuiceFeedbackService`, `ProceduralSoundBank`, `GameHudPresenter`, `MainSceneBuilderWindow` і `VerticalSlicePlayModeTests`.
   - Згенеровано `RescueConfig.asset` і 7 матеріалів URP із `.meta`, перезібрано `MainGameScene.unity` і підключено `GameConfigsInstaller.asset`.
2. **Виправлення після першого рев’ю (`REQUEST CHANGES` → `APPROVE`)**
   - Із `GameSceneInstaller.cs` прибрано заборонений виклик `FindFirstObjectByType<RescueHighlightTracker>()` під час виконання.
   - У `RescueTarget.Throw()` об’єкт `RescueTarget` залишається на `GameLayers.InteractableProp`. Тимчасове перемикання на `WaterIgnore` прибрано, щоб кинуті реґдоли не проходили крізь підлогу, стіни й `EvacuationZonePad`.
   - Із `PlayerInteractionController.cs` прибрано невикористовуваний `[InjectOptional] HoseInteractor`.
   - Гравця поставлено на суцільну плиту другого поверху в `VerticalSlicePlayModeTests.RescueTarget_GrabThrow_And_Evacuate_UpdatesCounterAndWins`.
   - Згенеровано всі `.meta` (`0` відсутніх / `0` непарних у `Assets/`).

## Результати перевірки
- **Відповідність `.meta` (`Assets/`)** — 0 відсутніх і 0 непарних файлів `.meta`.
- **Компіляція (`dotnet build --no-dependencies`)** — `FlameAndBlame.Runtime.csproj`, `FlameAndBlame.Editor.csproj` і `FlameAndBlame.PlayModeTests.csproj` зібрано з 0 попереджень і 0 помилок.
- **Play Mode.** Перед остаточним схваленням користувач підтвердив запуск і проходження всіх тестів у Unity Editor.
