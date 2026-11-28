# Flame and Blame — Review, Branch & Prompt Ledger

> **Владелец документа:** Ревьюер (`unity-gamejam-reviewer`).
> **Правило контекста:** Здесь хранится только компактная таблица веток/вердиктов. Полные тексты промптов и подробные результаты лежат в `Docs/archive/prompts/` и читаются **только по явному запросу пользователя**.

---

## Реестр веток, ревью и промптов

| ID | Дата | Ветка / Коммит | Задача / Фича | Вердикт | Архив промпта и результата | Примечание |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 000 | 2026-11-26 | `main` (`181c9d0`) | Базовый vertical slice (Zenject, физика, AI-тиммейт, `MainGameScene`) | Зафиксировано в `main` | *(создано до введения архива)* | Требует живого теста в Unity Editor |
| 001 | 2026-11-27 | `feat/two-story-hydro-parkour` → `main` | 2-этажный дом + двор, Hydro-Jump, проломы пола, батут, лестница, фикс `TeammateAIController` | `APPROVE` | [001_feat-two-story-hydro-parkour.md](archive/prompts/001_feat-two-story-hydro-parkour.md) | 0 ошибок `.meta` и сборки; живой Play Mode после `9aab04d` не прогонялся через MCP |
| 002 | 2026-11-27 | `feat/house-and-rescue` → `main` | Асимметричный дом + пожарная машина, 6 целей спасения с ragdoll, R.E.P.O.-подсветка, эвакуация | `APPROVE` | [002_feat-house-and-rescue.md](archive/prompts/002_feat-house-and-rescue.md) | 0 ошибок `.meta` и сборки; фиксы `GameSceneInstaller`/`RescueTarget.Throw`/тестов проверены, тесты прогнаны пользователем в Unity |
| 003 | 2026-11-27 | `main` (uncommitted) | Фикс `RescueTargetHighlighter`, `NavMesh-Environment.asset`, `Crate_Stair`, `SetLookDirection` и PlayMode-тестов | `APPROVE` | [003_main-playmode-navmesh-fixes.md](archive/prompts/003_main-playmode-navmesh-fixes.md) | 0 ошибок `.meta` и сборки; `TestResults.xml`: 11/11 Passed (16.44s); ручной Play Mode тест пользователем ещё предстоит |
| 004 | 2026-11-27 | `main` (uncommitted) | `com.unity.pipeline`, `WakeUp()` рэгдолла, URP `Global Volume` (`Bloom`/`ACES`/`Vignette`), обновление скила | `REQUEST CHANGES` | [004_main-pipeline-urp-volume.md](archive/prompts/004_main-pipeline-urp-volume.md) | Live Unity CLI: `BuildAndValidate` OK, 11/11 PlayMode Passed; Major: `MainGameVolumeProfile.asset` сохраняет 3 `{fileID: 0}` без `AddObjectToAsset` |
| 005 | 2026-11-27 | `main` (`20e2835` + локальные изменения) | Готовность к сдаче 29.11 в 23:59 по Киеву | `REQUEST CHANGES` | [005_main-submission-readiness.md](archive/prompts/005_main-submission-readiness.md) | URP-профиль исправлен, Zenject и Windows x64 build прошли. Play Mode 10/11 → 11/11. Воспроизведены падение за оградой, подбор через стену и сообщение NavMesh при запуске Player. |
| 006 | 2026-11-28 | `main` (checkpoint поверх `20e2835`) | Чистая точка сохранения перед следующей веткой (`URP Volume`, `com.unity.pipeline`, обновлённый `GDD.md`, `.agents/`, `Docs/`) | `APPROVE` | [006_main-checkpoint-commit.md](archive/prompts/006_main-checkpoint-commit.md) | Удалён `Assets/Tests/`, исключён LFS-артефакт `URP.png`. `0` ошибок `.meta`, `11/11` PlayMode Passed; 3 бага из `005` сознательно перенесены в следующую ветку. |
