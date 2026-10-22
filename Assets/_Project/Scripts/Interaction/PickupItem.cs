using UnityEngine;

namespace LastOrder
{
    public enum PickupKind { RecipePage, Beans, Water, BasementKey }

    /// <summary>
    /// Собираемые предметы: страницы рецепта, зёрна «Чёрной арабики», вода, ключ от подвала.
    /// uniqueId нужен, чтобы подобранный предмет не появился снова при возвращении в сцену.
    /// </summary>
    public class PickupItem : Interactable
    {
        [SerializeField] PickupKind kind;
        [SerializeField] string uniqueId;
        [SerializeField] float waterHeal = 30f;
        [TextArea(2, 5)]
        [SerializeField] string pageText; // текст страницы рецепта (лор)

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
                case PickupKind.RecipePage: return "E — взять страницу рецепта";
                case PickupKind.Beans: return "E — взять горсть зёрен «Чёрной арабики»";
                case PickupKind.Water: return "E — выпить воду (+30 здоровья)";
                default: return "E — взять ключ от подвала";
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
                    break;
                case PickupKind.Beans:
                    GameSession.Beans++;
                    Sfx.PlayAt(AudioLibrary.Pickup, transform.position, 0.7f);
                    hud?.ShowMessage("+1 горсть зёрен. Q — съесть.", 2f);
                    break;
                case PickupKind.Water:
                    player.Controller.Health.Heal(waterHeal);
                    Sfx.PlayAt(AudioLibrary.Water, transform.position, 0.8f);
                    hud?.ShowMessage("+30 здоровья", 1.5f);
                    break;
                case PickupKind.BasementKey:
                    GameSession.HasBasementKey = true;
                    Sfx.PlayAt(AudioLibrary.Key, transform.position, 0.8f);
                    hud?.ShowMessage("Ключ от подвала. Дверь — в подсобке.", 3f);
                    break;
            }

            if (!string.IsNullOrEmpty(uniqueId)) GameSession.Collected.Add(uniqueId);
            LevelDirector.Instance?.OnItemCollected(kind);
            Destroy(gameObject);
        }
    }
}
