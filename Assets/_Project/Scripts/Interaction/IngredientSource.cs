using UnityEngine;

namespace LastOrder
{
    public class IngredientSource : Interactable
    {
        [SerializeField] string flag = NightTwo.Milk;
        [SerializeField] string itemName = "Молоко";
        [SerializeField] string prompt = "Открыть холодильник";
        [TextArea(2, 4)]
        [SerializeField] string takeMessage = "Бутылка молока. Холодная, полная. Срок годности — завтра.";
        [SerializeField] float noiseRadius = 6f;
        [SerializeField] Transform door;
        [SerializeField] float doorAngle = -100f;
        [SerializeField] AudioSource source;

        public override bool CanInteract(PlayerInteractor player) =>
            GameSession.Stage == GameStage.Night2 && !GameSession.Has(flag);

        public override string GetPrompt(PlayerInteractor player) => prompt;

        public override void Interact(PlayerInteractor player)
        {
            GameSession.Collected.Add(flag);
            if (door != null) door.localRotation = Quaternion.Euler(0f, doorAngle, 0f);
            if (source != null) source.PlayClip(AudioLibrary.ClosetDoor, 0.9f);
            else Sfx.PlayAt(AudioLibrary.ClosetDoor, transform.position, 0.9f);
            NoiseSystem.Emit(transform.position, noiseRadius, true, NoiseKind.Object);
            Hud.Instance?.ShowMessage($"{itemName} — есть.\n{takeMessage}", 3.5f);
            LevelDirector.Instance?.OnNightTwoProgress();
        }
    }
}
