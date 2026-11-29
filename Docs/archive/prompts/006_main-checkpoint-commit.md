# 006 — контрольний коміт у `main` перед наступною гілкою

- **Дата** — 2026-11-28
- **Гілка / базовий коміт** — `main` (поверх `20e2835`)
- **Роль** — рев’юер (`unity-gamejam-reviewer`)
- **Вердикт** — `APPROVE` (чистий контрольний коміт перед наступною гілкою)

---

## 1. Запит користувача (переклад початкового завдання)

> Використай скіл `unity-gamejam-reviewer`.
>
> Завдання — зафіксуй поточний стабільний стан робочого дерева як чисту контрольну точку перед наступною гілкою. Зроби коміт і відправ його в `origin/main`.
>
> Важливі уточнення до `005`.
> - Користувач щойно оновив `Docs/GDD.md`. Термін — 29.11 о 23:59. Напарник зі ШІ й перемикання через `Tab` вилучені з поточного обсягу, тож відсутність `Tab` і сокири не блокує цей коміт.
> - Решту трьох помилок із `005` (падіння за огорожею, підбирання `E` крізь стіну, NavMesh під час запуску) відклади. Виправимо або переглянемо їх у наступній гілці.
>
> Обов’язкова підготовка коміту.
> 1. Видали випадковий шаблон `Assets/Tests/` або виключи його з коміту. Відкоти випадкову зміну `Assets/TutorialInfo/Icons/URP.png`.
> 2. Обов’язково включи в коміт `Packages/manifest.json`, `Packages/packages-lock.json`, `Assets/_Project/ScriptableObjects/MainGameVolumeProfile.asset` із `.meta`, `MainGameScene.unity`, `Docs/`, `.agents/` і всі актуальні скрипти з їхніми `.meta`.
> 3. Онови `Docs/REVIEW_LOG.md` (запис `006`) і збережи звіт у `Docs/archive/prompts/006_main-checkpoint-commit.md`.

---

## 2. Очищення й перевірки

1. **Шаблон Test Runner видалено.** Видалено `Assets/Tests/` (`NewTestScript.cs`, `Tests.asmdef` та їхні `.meta`) і `Assets/Tests.meta`.
2. **Перевірка `Assets/TutorialInfo/Icons/URP.png`.** Файл відновлено відносно `HEAD` (`24069` байтів, `Git: 1d17a9f -> File: 1d17a9f`). Хибний статус зміни в `git status` спричинений тим, що `.gitattributes` перевів `*.png` під LFS після початкового коміту. Файл виключено з індексу коміту.
3. **Відповідність `.meta`.** У всій папці `Assets/` — `missing: 0`, `orphaned: 0`.
4. **Перевірка `ProjectSettings/EditorBuildSettings.asset`.** `Assets/_Project/Scenes/MainGameScene.unity` ввімкнено під індексом `0`.
5. **Оновлення GDD (`Docs/GDD.md`).** Термін оновлено до 29.11.2026 23:59 (Київ). Напарник зі ШІ, перемикання через `Tab` і мегафон вилучені з обов’язкового поточного обсягу або відкладені.
6. **Unity CLI у під’єднаному редакторі (`6000.3.25f1`, `state: ready`)**
   - `MainGameVolumeProfile.asset` містить коректні вкладені ресурси (`Bloom`, `Tonemapping` ACES, `Vignette`) без нульових `{fileID: 0}`.
   - `FlameAndBlame.PlayModeTests` — **пройшли 11 / 11** (`0 Failed`, `0 Skipped`).
   - `recompile` і консоль Unity — **0 помилок компіляції / 0 помилок під час виконання** після видалення `Assets/Tests/`.

---

## 3. Відомий технічний борг (відкладено в наступну гілку за рішенням користувача)

Три дефекти з рев’ю `005` свідомо перенесено в наступну гілку.
1. Падіння за огорожею двору або межами карти.
2. Підбирання об’єктів клавішею `E` крізь стіну.
3. Повідомлення NavMesh під час запуску збірки Player.

---

## 4. Склад контрольного коміту в `origin/main`

- `.agents/skills/unity-gamejam-reviewer/SKILL.md`
- `Assets/_Project/Scenes/MainGameScene.unity`
- `Assets/_Project/ScriptableObjects/MainGameVolumeProfile.asset` (і `.meta`)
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
