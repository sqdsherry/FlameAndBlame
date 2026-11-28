# 008 — Re-review & Approval of `feat/rooms-axe-blame` (`3219cd6`)

- **Дата:** 2026-11-28
- **Ветка / Коммит:** `feat/rooms-axe-blame` (`3219cd6`, от `main` `8ff4ab7`)
- **Роль:** Reviewer (`unity-gamejam-reviewer`)
- **Вердикт:** `APPROVE` (с минорными заметками; ручной Play Mode тест сцены проведён пользователем — ок)

---

## 1. Контекст повторного ревью

Повторный аудит ветки `feat/rooms-axe-blame` после закрытия Кодером замечаний ревью `007` в коммите `3219cd6` (`feat: rooms, fire axe, blame system, and review-007 fixes`).

---

## 2. Подтверждённые исправления и проверки

1. **Гит и границы ответственности:**
   - Ветка отведена от актуального `main` (`8ff4ab7`), правки `Docs/TDD.md` и `Mat_TeammateSkin.mat` откачены (`git diff --name-status main...HEAD -- Docs/` пуст).
   - Полностью удалены `Teammate/`, `TeammateConfig.cs`, `TeammateConfig.asset`, `NavMesh-Environment.asset` и их `.meta`.
   - `.meta`-целостность по `Assets/`: `missing: 0`, `orphaned: 0`.
2. **Zenject, отписки и `AxeEdge`:**
   - `GameHudPresenter.OnDestroy()` теперь отписывается от `ToolEquippedSignal` и `BlameIncidentRecordedSignal`; `_toastTimers` уменьшаются в `Update()` и очищают текст тостов по таймеру.
   - `AxeEdge` в `MainSceneBuilderWindow.cs` переведён на `p.HydrantRed` (`useCustomColor: false`) без порчи `Mat_TeammateSkin.mat`.
   - Запрещённые паттерны в runtime-скриптах (`Instance`, `static event`, `FindObjectOfType`/`FindObjectsByType`, `GameObject.Find`, `Camera.main`, `using UnityEditor`, `System.Linq`): `0`.
3. **Инструменты (`1`/`2`, `G`, `E`) и Баррикады:**
   - `HydrantNozzle.DropFromHands()` сбрасывает `IsStowed = false` и включает `_cachedRenderers` (кэш в `Awake()`); в `FixedUpdate()` добавлены XZ-границы возврата (`|x| > 16`, `z < -21 || z > 12`).
   - `HoseInteractor.AttachNozzle()` переключает `PlayerToolSwitcher.EquipSlot(0)` при подборе шланга на `[E]`.
   - `CreateBarricade()` создаёт 5 `Rigidbody`-обломков `BarricadeDebris_1..5` и `ParticleSystem` `BarricadeSplinters`; `ChopableBarricade` и `RescueTarget` берут штрафы из `AxeConfig`.
4. **Комнаты, Blame и границы 005:**
   - В `MainSceneBuilderWindow.cs` добавлены перегородки `RoomPartitions` и мебель `RoomFurniture` (`Kitchen_Fridge`, `LivingRoom_TV`, `Office_Monitor`, `Kids_ToyShelf`) с `PropImpactReporter.ConfigureBlame(...)`.
   - Добавлены 18-метровые `SafetyBoundaries` + потолок, проверка стен `EnvironmentMask` + `Physics.Linecast` в `PlayerInteractionController.TryFindInteractable` и тест блокировки стеной в `VerticalSlicePlayModeTests.InteractionRaycast_BlockedByWall_And_OutOfBoundsRespawnsSafely`.
5. **Unity CLI (`6000.3.25f1`):**
   - `unity recompile`: 0 ошибок.
   - `MainSceneBuilderWindow.BuildAndValidate()`: 0 ошибок Zenject, 0 `NavMeshAgent`/`NavMeshSurface`/`NavMeshObstacle` в `MainGameScene.unity`.
   - `FlameAndBlame.PlayModeTests`: финальный полный прогон **13 / 13 Passed** (`15.4s`, `0` ошибок консоли). *(Примечание: на промежуточном прогоне тест `DropHose_ActivatesRogueThruster_And_GrabRestoresHeldState` один раз флейкнул `12/13`, после чего прошёл `1/1` изолированно и `13/13` в полном прогоне.)*

---

## 3. Минорные заметки (не блокируют мёрж, на этап визуальной полировки)

- Мебель в `RoomFurniture` пока собрана одиночными примитивами `Cube` (`Kitchen_Fridge`, `LivingRoom_TV`, `Office_Monitor`, `Kids_ToyShelf`), причём `LivingRoom_TV` и `Office_Monitor` стартуют немного выше пола/без тумбы-стола, а папка `Assets/_Project/Art/` пока пуста.
- В коде остались мелкие неиспользуемые хвосты названия `Teammate` (`GameLayers.Teammate`, `HydrantConfig.teammateImpulse`, `ProceduralSoundBank.CreateTeammateYellClip()`, материалы `Mat_Teammate*`).
- Тест `DropHose_ActivatesRogueThruster_And_GrabRestoresHeldState` стоит сделать детерминированнее (выравнивать `nozzle.transform.rotation = Quaternion.identity` перед прицеливанием `[E]`, т.к. случайное вращение `Random.insideUnitSphere * 8f` иногда смещает тонкую капсулу после `WaitForFixedUpdate`).
- Ручной Play Mode тест сцены в Unity Editor проведён пользователем: всё ок.
