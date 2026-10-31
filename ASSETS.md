# Ассеты, лицензии и авторство

## Движок и пакеты Unity

| Ассет | Автор | Лицензия | Ссылка | Где используется |
|---|---|---|---|---|
| Unity 6 (6000.6.0f1) | Unity Technologies | Unity Terms of Service | https://unity.com/releases/editor/archive | движок |
| Universal Render Pipeline | Unity Technologies | Unity Companion License | https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/manual/index.html | рендер, пост-эффекты |
| Input System | Unity Technologies | Unity Companion License | https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/manual/index.html | управление |
| AI Navigation | Unity Technologies | Unity Companion License | https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/index.html | перемещение монстра |
| uGUI | Unity Technologies | Unity Companion License | https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/index.html | интерфейс |
| Шрифт LegacyRuntime | Unity Technologies | входит в Unity | — | весь интерфейс |

## Модели и анимации персонажей

| Ассет | Автор | Лицензия | Ссылка | Файлы | Где используется |
|---|---|---|---|---|---|
| Ultimate Animated Character Pack | Quaternius | CC0 | https://opengameart.org/content/animated-characters-pack | Casual_Male.fbx | Саша |
| Ultimate Animated Character Pack | Quaternius | CC0 | https://opengameart.org/content/animated-characters-pack | OldClassy_Male.fbx | гость в прологе |
| Ultimate Animated Character Pack | Quaternius | CC0 | https://opengameart.org/content/animated-characters-pack | Zombie_Male.fbx | Завсегдатай |

Анимации (покой, ходьба, удар, посадка на стул) входят в те же FBX-файлы.

## Звуки

| Пак | Автор | Лицензия | Ссылка | Файлы | Где используется |
|---|---|---|---|---|---|
| Footsteps Leather, Cloth, Armor | haeldb | CC0 | https://opengameart.org/content/footsteps-leather-cloth-armor | step_lth1.ogg, step_lth2.ogg, step_lth33.ogg, step_lth4.ogg, step_metal.ogg, step_metal_2.ogg | шаги Завсегдатая и звон чашки, шаги Саши |
| Heartbeat (single sound) | qubodup | CC0 | https://opengameart.org/content/heartbeat-single-sound | heartbeat_single.mp3 | сердцебиение |
| 80 CC0 creature SFX | rubberduck | CC0 | https://opengameart.org/content/80-cc0-creature-sfx | breath.ogg, eat_01.ogg, hurt_03.ogg, monster_04.ogg, roar_02.ogg, scream_01.ogg | атака, дыхание Завсегдатая, крик при превращении, рычание, съесть зёрна, урон |
| 80 CC0 RPG SFX | rubberduck | CC0 | https://opengameart.org/content/80-cc0-rpg-sfx | item_coins_02.ogg, item_misc_01.ogg, spell_fire_03.ogg | касса, котёл, подбор предметов |
| 100 CC0 SFX | rubberduck | CC0 | https://opengameart.org/content/100-cc0-sfx | dishes_02.ogg, machine_01.ogg, paper_01.ogg, switch_01.ogg, switch_02.ogg | кофемолка, открытие планшета, страницы и этикетки, шаги Завсегдатая и звон чашки, щиток |
| 40 CC0 water / splash / slime SFX | rubberduck | CC0 | https://opengameart.org/content/40-cc0-water-splash-slime-sfx | bubble_01.ogg, loop_bubbles_02.ogg | вода, кофемашина |
| 100 CC0 metal and wood SFX | rubberduck | CC0 | https://opengameart.org/content/100-cc0-metal-and-wood-sfx | keys_01.ogg, wood_close_01.ogg | ключ, шкаф |
| Door Lock Sounds | cough-e | CC0 | https://opengameart.org/content/door-lock-sounds | DoorOpen.ogg, LockedDoorHandleJiggle.ogg | дверь в подвал, запертая дверь |
| Crank movie telephone ringtone | cyberdyne | CC0 | https://opengameart.org/content/crank-movie-telephone-ringtone | crank_ringtone.mp3 | звонок телефона |
| 51 UI sound effects | Kenney | CC0 | https://opengameart.org/content/51-ui-sound-effects-buttons-switches-and-clicks | click1.wav, mouseclick1.wav | клик в меню, переключение камер |

## Музыка

| Трек | Автор | Лицензия | Ссылка | Где используется |
|---|---|---|---|---|
| Bossa Antigua | Kevin MacLeod (incompetech.com) | CC BY 4.0 | https://incompetech.com/music/royalty-free/mp3-royaltyfree/Bossa%20Antigua.mp3 | главное меню и игра |

«Bossa Antigua» Kevin MacLeod (incompetech.com). Licensed under Creative Commons: By Attribution 4.0 License, http://creativecommons.org/licenses/by/4.0/

## Сделано в проекте

| Что | Автор | Где лежит |
|---|---|---|
| Скрипты игры | Маулет Алихан, с помощью ИИ-ассистента Claude | `Assets/_Project/Scripts` |
| Шейдер камер наблюдения | Маулет Алихан, с помощью ИИ-ассистента Claude | `Assets/_Project/Shaders/CCTV.shader` |
| Уровни из примитивов Unity и материалы-цвета | генератор сцен в `Assets/_Project/Scripts/Editor` | `Assets/_Project/Scenes`, `Assets/_Project/Generated` |
| Сюжет и тексты | Маулет Алихан, с помощью ИИ-ассистента Claude | `Assets/_Project/Scripts/Core/Story.cs` |
| Концепт-документ | Маулет Алихан | `docs/` |

Исходники созданных файлов описаны в [Source/README.md](Source/README.md).
