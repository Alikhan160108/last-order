using UnityEngine;

namespace LastOrder
{
    public enum PickupKind { RecipePage, Beans, Water, BasementKey, ArabicaLabel, Fuse, Ingredient, Flashlight }

    public class PickupItem : Interactable
    {
        [SerializeField] PickupKind kind;
        [SerializeField] string uniqueId;
        [SerializeField] float waterHeal = 30f;
        [TextArea(2, 5)]
        [SerializeField] string pageText;

        Highlightable highlight;

        void Awake() => highlight = GetComponent<Highlightable>();

        void Start()
        {
            if (!string.IsNullOrEmpty(uniqueId) && GameSession.Collected.Contains(uniqueId))
                Destroy(gameObject);
        }

        public override bool CanInteract(PlayerInteractor player) => highlight == null || highlight.IsRevealed;

        public override string GetPrompt(PlayerInteractor player)
        {
            switch (kind)
            {
                case PickupKind.RecipePage: return "Взять страницу рецепта";
                case PickupKind.Beans: return "Взять горсть зёрен «Чёрной арабики»";
                case PickupKind.Water: return "Выпить воду (+30 здоровья)";
                case PickupKind.ArabicaLabel: return "Сорвать этикетку с мешка арабики";
                case PickupKind.Fuse: return "Взять предохранитель";
                case PickupKind.Ingredient: return $"Взять: {pageText}";
                case PickupKind.Flashlight: return "Взять фонарик";
                default: return "Взять ключ от подвала";
            }
        }

        public override void Interact(PlayerInteractor player)
        {
            var hud = Hud.Instance;
            switch (kind)
            {
                case PickupKind.RecipePage:
                    GameSession.Pages++;
                    Sfx.PlayAt(AudioLibrary.Page, transform.position, 0.8f);
                    hud?.ShowNote($"Страница {GameSession.Pages}/{GameSession.TotalPages}\n\n{pageText}");
                    GameSession.AddJournal(uniqueId, $"Рецепт: страница {GameSession.Pages}", pageText);
                    break;
                case PickupKind.Beans:
                    GameSession.Beans++;
                    Sfx.PlayAt(AudioLibrary.Pickup, transform.position, 0.7f);
                    hud?.ShowMessage("+1 горсть зёрен.", 2f);
                    break;
                case PickupKind.ArabicaLabel:
                    GameSession.Labels++;
                    Sfx.PlayAt(AudioLibrary.Page, transform.position, 0.8f);
                    hud?.ShowNote($"Этикетка {GameSession.Labels}/{GameSession.TotalLabels}\n\n{pageText}");
                    GameSession.AddJournal(uniqueId, $"Этикетка арабики {GameSession.Labels}", pageText);
                    break;
                case PickupKind.Water:
                    player.Controller.Health.Heal(waterHeal);
                    Sfx.PlayAt(AudioLibrary.Water, transform.position, 0.8f);
                    hud?.ShowMessage("+30 здоровья", 1.5f);
                    break;
                case PickupKind.Fuse:
                    GameSession.Fuses++;
                    Sfx.PlayAt(AudioLibrary.Key, transform.position, 0.7f);
                    hud?.ShowMessage(GameSession.Fuses >= NightTwo.TotalFuses
                        ? "Все предохранители у тебя. Щиток — у входа."
                        : $"Предохранитель {GameSession.Fuses}/{NightTwo.TotalFuses}.", 2.5f);
                    break;
                case PickupKind.Ingredient:
                    Sfx.PlayAt(AudioLibrary.Pickup, transform.position, 0.7f);
                    hud?.ShowMessage($"{pageText} — есть.", 2f);
                    break;
                case PickupKind.Flashlight:
                    Flashlight.Battery = 1f;
                    Sfx.PlayAt(AudioLibrary.Key, transform.position, 0.7f);
                    hud?.ShowMessage(Controls.UsingGamepad
                        ? "Фонарик. X — включить.\nБатарейка садится, а выключенный он медленно подзаряжается."
                        : "Фонарик. F — включить.\nБатарейка садится, а выключенный он медленно подзаряжается.", 5f);
                    break;
                case PickupKind.BasementKey:
                    GameSession.HasBasementKey = true;
                    Sfx.PlayAt(AudioLibrary.Key, transform.position, 0.8f);
                    hud?.ShowMessage("Ключ от подвала. Дверь — в подсобке.", 3f);
                    break;
            }

            if (!string.IsNullOrEmpty(uniqueId)) GameSession.Collected.Add(uniqueId);
            LevelDirector.Instance?.OnItemCollected(kind);
            if (kind == PickupKind.Ingredient || kind == PickupKind.Fuse) LevelDirector.Instance?.OnNightTwoProgress();
            Destroy(gameObject);
        }
    }
}
