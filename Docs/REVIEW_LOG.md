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
