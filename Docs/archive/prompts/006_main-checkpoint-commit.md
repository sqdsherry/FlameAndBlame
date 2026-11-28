# 006 — Checkpoint Commit on `main` (Перед следующей веткой)

- **Дата:** 2026-11-28
- **Ветка / Базовый коммит:** `main` (поверх `20e2835`)
- **Роль:** Reviewer (`unity-gamejam-reviewer`)
- **Вердикт:** `APPROVE` (чистый checkpoint-коммит перед следующей веткой)

---

## 1. Запрос пользователя (оригинал задачи)

> Используй скилл `unity-gamejam-reviewer`.
>
> Задача: зафиксируй (закоммить и запушь в `origin/main`) текущее стабильное состояние рабочего дерева как чистую точку сохранения перед следующей веткой.
>
> Важные уточнения по `005`:
> - `Docs/GDD.md` только что обновлён пользователем: дедлайн 29.11 23:59, AI-тиммейт и `Tab`-переключение убраны из текущего объёма, так что не считай отсутствие `Tab`/топора блокером этого коммита.
> - Оставшиеся 3 бага из `005` (падение за оградой, подбор `E` через стену, NavMesh при старте) НЕ исправляй сейчас — их исправим/пересмотрим в следующей ветке.
>
> Обязательная гигиена коммита:
> 1. Убедись, что НЕ коммитится случайный шаблон `Assets/Tests/` (удали его или не включай) и откати случайное изменение `Assets/TutorialInfo/Icons/URP.png`.
> 2. Обязательно включи в коммит `Packages/manifest.json`, `Packages/packages-lock.json`, `Assets/_Project/ScriptableObjects/MainGameVolumeProfile.asset` (с `.meta`), `MainGameScene.unity`, `Docs/`, `.agents/` и все актуальные скрипты с их `.meta`.
> 3. Обнови `Docs/REVIEW_LOG.md` (запись `006`) и сохрани отчёт в `Docs/archive/prompts/006_main-checkpoint-commit.md`.

---

## 2. Проведённая гигиена и верификация

1. **Удалён мусорный шаблон Test Runner:** удалены `Assets/Tests/` (`NewTestScript.cs`, `Tests.asmdef` и их `.meta`) и `Assets/Tests.meta`.
2. **Проверка `Assets/TutorialInfo/Icons/URP.png`:** файл восстановлен относительно `HEAD` (`24069` байт, `Git: 1d17a9f -> File: 1d17a9f`). Ложный статус модификации в `git status` связан с тем, что `.gitattributes` перевёл `*.png` под LFS после исходного коммита; файл **не включается** в индекс коммита.
3. **Проверка `.meta`-целостности:** по всей папке `Assets/` — `missing: 0`, `orphaned: 0`.
4. **Проверка `ProjectSettings/EditorBuildSettings.asset`:** `Assets/_Project/Scenes/MainGameScene.unity` включена под индексом `0`.
5. **Актуализация GDD (`Docs/GDD.md`):** дедлайн обновлён на 29.11.2026 23:59 (Киев), AI-тиммейт и `Tab`-переключение/мегафон исключены или отложены из обязательного текущего объёма.
6. **Live Unity CLI (`6000.3.25f1`, `state: ready`):**
   - `MainGameVolumeProfile.asset` содержит корректные sub-assets (`Bloom`, `Tonemapping` ACES, `Vignette`) без нулевых `{fileID: 0}`.
   - `FlameAndBlame.PlayModeTests`: **11 / 11 Passed** (`0 Failed`, `0 Skipped`).
   - `recompile` и консоль Unity: **0 ошибок компиляции / 0 runtime error** после удаления `Assets/Tests/`.

---

## 3. Известный технический долг (отложено в следующую ветку по решению пользователя)

Следующие 3 дефекта из ревью `005` сознательно **не исправляются** в этом checkpoint-коммите и переносятся в следующую ветку:
1. Падение за оградой двора / границы карты.
2. Подбор объектов клавишей `E` сквозь стену.
3. Сообщение NavMesh при запуске Player-сборки.

---

## 4. Состав checkpoint-коммита в `origin/main`

- `.agents/skills/unity-gamejam-reviewer/SKILL.md`
- `.agents/skills/unity-trailer-director/SKILL.md`
- `Assets/_Project/Scenes/MainGameScene.unity`
- `Assets/_Project/ScriptableObjects/MainGameVolumeProfile.asset` (+ `.meta`)
- `Assets/_Project/Scripts/Core/PhysicsRagdollRig.cs`
- `Assets/_Project/Scripts/Editor/FlameAndBlame.Editor.asmdef`
- `Assets/_Project/Scripts/Editor/MainSceneBuilderWindow.cs`
- `Assets/_Project/Tests/VerticalSlicePlayModeTests.cs`
- `Docs/GDD.md`
- `Docs/REVIEW_LOG.md`
- `Docs/archive/prompts/004_main-pipeline-urp-volume.md`
- `Docs/archive/prompts/005_main-submission-readiness.md`
- `Docs/archive/prompts/006_main-checkpoint-commit.md`
- `Packages/manifest.json`
- `Packages/packages-lock.json`
