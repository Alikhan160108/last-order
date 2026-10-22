using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Переход между сценами: дверь в подвал (нужен ключ и 2 страницы) и лестница наверх (нужны все 5 страниц).
    /// </summary>
    public class SceneExit : Interactable
    {
        [SerializeField] string targetScene = Scenes.Basement;
        [SerializeField] string targetSpawn = "Spawn_Stairs";
        [SerializeField] GameStage activeStage = GameStage.Act1;   // на каком этапе выход работает
        [SerializeField] GameStage stageAfterExit = GameStage.Act2;
        [SerializeField] bool requiresKey = true;
        [SerializeField] int requiredPages = GameSession.CafePages;
        [SerializeField] string prompt = "E — спуститься в подвал";
        [SerializeField] float noiseRadius = 8f;

        public override bool CanInteract(PlayerInteractor player) => GameSession.Stage == activeStage;

        public override string GetPrompt(PlayerInteractor player) => prompt;

        public override void Interact(PlayerInteractor player)
        {
            if (requiresKey && !GameSession.HasBasementKey)
            {
                Sfx.PlayAt(AudioLibrary.DoorLocked, transform.position, 1f);
                NoiseSystem.Emit(transform.position, noiseRadius * 0.5f, true, NoiseKind.Object);
                Hud.Instance?.ShowMessage("Заперто. Нужен ключ от подвала.", 2f);
                return;
            }
            if (GameSession.Pages < requiredPages)
            {
                Hud.Instance?.ShowMessage($"Рецепт неполный: {GameSession.Pages}/{requiredPages}. Сначала найди страницы здесь.", 2.5f);
                return;
            }

            Sfx.PlayAt(AudioLibrary.DoorOpen, transform.position, 1f);
            LevelDirector.Instance.GoToScene(targetScene, targetSpawn, stageAfterExit);
        }
    }
}
