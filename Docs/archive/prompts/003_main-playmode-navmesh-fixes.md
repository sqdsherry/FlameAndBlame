# Архів 003 — `main` (виправлення PlayMode і NavMesh)

- **Дата** — 2026-11-27
- **Гілка** — `main` (незакомічене робоче дерево після `5dbbc34`)
- **Вердикт** — `APPROVE` (автоматичні PlayMode пройшли 11/11, ручне проходження в Play Mode ще попереду)

## Перевірені виправлення кодера
1. У `Assets/_Project/Scripts/Rescue/RescueTargetHighlighter.cs` додано ідемпотентний `EnsureInitialized()` із викликом як з `Awake()`, так і з `SetHighlight(...)`. Це виправляє `ArgumentNullException: Parameter name: dest` під час виклику з `RescueTarget.Awake()`.
2. `Assets/_Project/Scripts/Editor/MainSceneBuilderWindow.cs`
   - `BakeNavMesh` тепер створює або оновлює `Assets/_Project/Scenes/MainGameScene/NavMesh-Environment.asset` і його `.meta` та прив’язує `m_NavMeshData` через `SerializedObject`. Це усуває відсутність NavMesh у `PlayerWithTests`.
   - Посилання `PlayerInteractionController` серіалізовано через `SerializedObject` і `EditorUtility.SetDirty`.
   - `Crate_Stair_1..3` перенесено на пласкі майданчики внизу й угорі сходів у східному крилі. Це усуває хибні $76 шкоди на старті.
3. У `Assets/_Project/Scripts/Player/FirstPersonMotor.cs` додано `SetLookDirection(Vector3 worldForward)` із перевіркою на скінченні значення.
4. У `Assets/_Project/Scripts/Player/PlayerInteractionController.cs` додано резервний пошук `GetComponentInChildren<Camera>()` в `Awake()`.
5. У `Assets/_Project/Scripts/Core/PhysicsRagdollRig.cs` метод `ApplyRagdollImpulse` безпосередньо оновлює `torsoBody.linearVelocity` з обмеженням `MaxSafeSpeed` (`22f`).
6. У `Assets/_Project/Scripts/Rescue/RescueTarget.cs` метод `LaunchFromTrampoline` перевіряє `!ragdollRig.IsRagdollActive`, а `Throw` зберігає `GameLayers.InteractableProp`.
7. У `Assets/_Project/Tests/VerticalSlicePlayModeTests.cs` оновлено прицілювання камери через `SetLookDirection` та коректну видимість і розміщення в `WaterSpray_*`, `DropHose_*`, `RescueTarget_GrabThrow_*` і `RepoHighlight_*`.

## Результати перевірки
- **Відповідність `.meta` (`Assets/`)** — 0 відсутніх і 0 непарних файлів `.meta`.
- **Компіляція (`dotnet build --no-dependencies`)** — `FlameAndBlame.Runtime.csproj`, `FlameAndBlame.Editor.csproj` і `FlameAndBlame.PlayModeTests.csproj` зібрано з 0 попереджень і 0 помилок.
- **Валідація Unity й автоматичний PlayMode (`TestResults.xml`)**
  - `Edit -> Zenject -> Validate Current Scene` — за звітом кодера, 0 помилок.
  - `VerticalSlicePlayModeTests` — **пройшли 11 / 11** (`16.44s`, 0 невдалих).
- **Ручна перевірка в Play Mode** ще попереду. Користувач зазначив, що ще не грав вручну в перезібраній сцені.
- **Очищення робочого дерева.** Перед комітом виключити або відкотити побічні зміни інтерфейсу Unity (`ProjectSettings/ProjectSettings.asset`, `Assets/Tests/`, `Assets/TutorialInfo/Icons/URP.png`).
