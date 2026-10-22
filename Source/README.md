# Исходные файлы ассетов

По ТЗ сюда кладутся исходники всех ассетов, созданных для игры (не экспортированные файлы, а рабочие):

```
Source/
  Models/      .blend — модели Саши, Завсегдатая, мебели (+ экспорт .fbx кладётся в Assets/_Project/Models)
  Animations/  .blend с анимациями или проекты Mixamo (что и откуда скачано — в ASSETS.md)
  Textures/    .psd / .kra / .aseprite — исходники текстур (экспорт .png — в Assets/_Project/Materials)
  Audio/       сырые записи .wav и проекты DAW (экспорт — в Assets/_Project/Audio)
  Reference/   фото настоящей кофейни, по которым строилась планировка
```

Сейчас в игре только временные заглушки, их «исходники» — это код:

- модели и анимации персонажей — `Assets/_Project/Scripts/Editor/LastOrderBuilder.Characters.cs`;
- уровни — `Assets/_Project/Scripts/Editor/LastOrderBuilder.Levels.cs`;
- звуки и музыка — `Assets/_Project/Scripts/Audio/PlaceholderAudio.cs`.
