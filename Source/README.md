# Исходники

Здесь лежат исходные файлы ассетов, созданных для игры.

- `maps/` — снимки сцен сверху из Unity и готовые карты для концепт-документа.
- Скрипты и шейдер — в `Assets/_Project/Scripts` и `Assets/_Project/Shaders`, это и есть их исходники.
- Сцены собираются генератором `Assets/_Project/Scripts/Editor/LastOrderBuilder*.cs`.
- Звуки и голоса делает `Tools/horror_sfx.py`.
- Персонажей собирают скрипты для Blender в `Tools/blender`. Готовые модели лежат в `Tools/blender/out`, Unity берёт их при сборке.

## Как пересобрать персонажей

1. В Unity: меню `Last Order → Экспорт скелетов для Blender`. Скелеты сохранятся в `Tools/blender/rigs`.
2. Запустить Blender 5.3 из папки `Tools/blender`:

   ```
   blender -b --factory-startup --python build.py -- --looks Sasha,Arkady,Monster --preview <папка для картинок>
   ```

   Скрипт лепит тело, голову и руки, растит волосы и брови, делает формы для моргания и рта (`BlinkL`, `BlinkR`, `JawOpen`, `Wide`, `Round`), запекает затенение и сохраняет `Human_*.bin.gz`. На одного персонажа уходит около 6 минут.
3. В Unity пересобрать сцены (`Last Order → Собрать сцены (перезаписать)`).

Сторонние модели и звуки взяты готовыми, их список со ссылками в [ASSETS.md](../ASSETS.md).

Сюда же нужно положить свои файлы, когда они появятся: проекты и `.wav` музыки.
