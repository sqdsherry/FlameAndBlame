# 008 — повторне рев’ю й схвалення `feat/rooms-axe-blame` (`3219cd6`)

- **Дата** — 2026-11-28
- **Гілка / коміт** — `feat/rooms-axe-blame` (`3219cd6`, від `main` `8ff4ab7`)
- **Роль** — рев’юер (`unity-gamejam-reviewer`)
- **Вердикт** — `APPROVE` (з дрібними зауваженнями, користувач успішно перевірив сцену вручну в Play Mode)

---

## 1. Контекст повторного рев’ю

Повторний аудит гілки `feat/rooms-axe-blame` після усунення кодером зауважень рев’ю `007` у коміті `3219cd6` (`feat: rooms, fire axe, blame system, and review-007 fixes`).

---

## 2. Підтверджені виправлення й перевірки

1. **Git і межі відповідальності**
   - Гілку створено від актуальної `main` (`8ff4ab7`). Зміни `Docs/TDD.md` і `Mat_TeammateSkin.mat` відкочено (`git diff --name-status main...HEAD -- Docs/` порожній).
   - Повністю видалено `Teammate/`, `TeammateConfig.cs`, `TeammateConfig.asset`, `NavMesh-Environment.asset` і їхні `.meta`.
   - Відповідність `.meta` в `Assets/` — `missing: 0`, `orphaned: 0`.
2. **Zenject, відписки й `AxeEdge`**
   - `GameHudPresenter.OnDestroy()` тепер відписується від `ToolEquippedSignal` і `BlameIncidentRecordedSignal`. `_toastTimers` зменшуються в `Update()` і очищають текст спливних повідомлень за таймером.
   - `AxeEdge` у `MainSceneBuilderWindow.cs` переведено на `p.HydrantRed` (`useCustomColor: false`), `Mat_TeammateSkin.mat` збережено.
   - Заборонені шаблони в скриптах часу виконання (`Instance`, `static event`, `FindObjectOfType`/`FindObjectsByType`, `GameObject.Find`, `Camera.main`, `using UnityEditor`, `System.Linq`) — `0`.
3. **Інструменти (`1`/`2`, `G`, `E`) й барикади**
   - `HydrantNozzle.DropFromHands()` скидає `IsStowed = false` і вмикає `_cachedRenderers` (кеш в `Awake()`). До `FixedUpdate()` додано межі повернення XZ (`|x| > 16`, `z < -21 || z > 12`).
   - `HoseInteractor.AttachNozzle()` перемикає `PlayerToolSwitcher.EquipSlot(0)` під час підбирання шланга на `[E]`.
   - `CreateBarricade()` створює 5 уламків `Rigidbody` `BarricadeDebris_1..5` і `ParticleSystem` `BarricadeSplinters`. `ChopableBarricade` і `RescueTarget` беруть штрафи з `AxeConfig`.
4. **Кімнати, Blame й межі з 005**
   - У `MainSceneBuilderWindow.cs` додано перегородки `RoomPartitions` і меблі `RoomFurniture` (`Kitchen_Fridge`, `LivingRoom_TV`, `Office_Monitor`, `Kids_ToyShelf`) з `PropImpactReporter.ConfigureBlame(...)`.
   - Додано `SafetyBoundaries` заввишки 18 м і стелю, перевірку стін через `EnvironmentMask` і `Physics.Linecast` у `PlayerInteractionController.TryFindInteractable` та тест блокування стіною в `VerticalSlicePlayModeTests.InteractionRaycast_BlockedByWall_And_OutOfBoundsRespawnsSafely`.
5. **Unity CLI (`6000.3.25f1`)**
   - `unity recompile` — 0 помилок.
   - `MainSceneBuilderWindow.BuildAndValidate()` — 0 помилок Zenject, 0 `NavMeshAgent`/`NavMeshSurface`/`NavMeshObstacle` у `MainGameScene.unity`.
   - `FlameAndBlame.PlayModeTests` — у фінальному повному прогоні **пройшли 13 / 13** (`15.4s`, `0` помилок консолі). *У проміжному прогоні тест `DropHose_ActivatesRogueThruster_And_GrabRestoresHeldState` один раз упав (`12/13`), потім пройшов `1/1` ізольовано й `13/13` у повному прогоні.*

---

## 3. Дрібні зауваження для візуального полірування

- Меблі в `RoomFurniture` поки зібрано з одиночних примітивів `Cube` (`Kitchen_Fridge`, `LivingRoom_TV`, `Office_Monitor`, `Kids_ToyShelf`). `LivingRoom_TV` і `Office_Monitor` стартують трохи над підлогою без тумби чи стола. Папка `Assets/_Project/Art/` ще порожня.
- У коді залишилися дрібні невикористовувані згадки `Teammate` (`GameLayers.Teammate`, `HydrantConfig.teammateImpulse`, `ProceduralSoundBank.CreateTeammateYellClip()`, матеріали `Mat_Teammate*`).
- Тест `DropHose_ActivatesRogueThruster_And_GrabRestoresHeldState` варто зробити детермінованішим. Вирівнювати `nozzle.transform.rotation = Quaternion.identity` перед прицілюванням `[E]`, оскільки випадкове обертання `Random.insideUnitSphere * 8f` іноді зміщує тонку капсулу після `WaitForFixedUpdate`.
- Користувач успішно перевірив сцену вручну в Play Mode у Unity Editor.
