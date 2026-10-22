# Ассеты, лицензии и авторство

По ТЗ: все использованные ассеты — со ссылками и подходящей лицензией; ИИ-визуал и ИИ-аудио запрещены; исходники созданных ассетов лежат в [Source/](Source/README.md).

## Движок и пакеты Unity

| Ассет | Автор | Лицензия | Ссылка | Где используется |
|---|---|---|---|---|
| Unity 6 (6000.6.0f1) | Unity Technologies | Unity Terms of Service | https://unity.com/releases/editor/archive | движок |
| Universal Render Pipeline 17 | Unity Technologies | Unity Companion License | https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/manual/index.html | рендер, пост-эффекты |
| Input System | Unity Technologies | Unity Companion License | https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/manual/index.html | управление |
| AI Navigation (NavMesh) | Unity Technologies | Unity Companion License | https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/index.html | перемещение монстра |
| uGUI | Unity Technologies | Unity Companion License | https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/index.html | интерфейс |
| Шрифт LegacyRuntime | Unity Technologies (встроенный) | входит в Unity | — | весь интерфейс |

## Созданное в проекте

| Ассет | Автор | Исходник | Статус |
|---|---|---|---|
| Скрипты игры | Маулет Алихан | `Assets/_Project/Scripts` | — |
| Шейдер камер наблюдения | Маулет Алихан | `Assets/_Project/Shaders/CCTV.shader` | — |
| Уровни (зал, подвал), меню | Маулет Алихан | генератор `Scripts/Editor/LastOrderBuilder.Levels.cs` | прототип из примитивов Unity, подогнать под реальную кофейню |
| Модели Саши и Завсегдатая | — | генератор `Scripts/Editor/LastOrderBuilder.Characters.cs` | ⚠️ ЗАГЛУШКА — заменить своими моделями |
| Анимации (idle, ходьба, бег, присед, атака) | — | генератор `Scripts/Editor/LastOrderBuilder.Characters.cs` | ⚠️ ЗАГЛУШКА — заменить своими анимациями |
| Все звуки и музыка | — | `Scripts/Audio/PlaceholderAudio.cs` | ⚠️ ЗАГЛУШКА — заменить своими записями / лицензионными |
| Материалы (однотонные цвета) | Маулет Алихан | генератор `Scripts/Editor/LastOrderBuilder.cs` | — |

## Сторонние ассеты

Заполни, если используешь что-то стороннее. Подходят только ассеты с лицензией, разрешающей использование в игре (CC0, CC-BY с указанием автора, бесплатные лицензии Mixamo/Kenney и т.п.).

| Ассет | Автор | Лицензия | Ссылка | Где используется |
|---|---|---|---|---|
| _пример: Heartbeat.wav_ | _автор на freesound.org_ | _CC0_ | _ссылка_ | _сердцебиение_ |

Где искать с понятной лицензией: Mixamo (анимации, https://www.mixamo.com), Kenney (CC0, https://kenney.nl/assets), freesound.org (смотри лицензию каждого звука), Kevin MacLeod / incompetech (музыка, CC-BY 4.0, https://incompetech.com), Google Fonts (шрифты, OFL, https://fonts.google.com).
