using System.Collections;
using UnityEngine;

namespace LastOrder
{
    /// <summary>Кофемолка — отвлечение: включаешь, она громко мелет, и монстр уходит к ней.</summary>
    public class CoffeeGrinder : Interactable
    {
        [SerializeField] float grindSeconds = 3f;
        [SerializeField] float noiseRadius = 22f;
        [SerializeField] float cooldown = 10f;
        [SerializeField] AudioSource grinderSource;

        float readyTime;
        bool running;

        public override bool CanInteract(PlayerInteractor player) => !running;

        public override string GetPrompt(PlayerInteractor player) =>
            Time.time < readyTime ? "Кофемолка остывает..." : "E — включить кофемолку (отвлечь шумом)";

        public override void Interact(PlayerInteractor player)
        {
            if (Time.time < readyTime) return;
            StartCoroutine(Grind());
        }

        IEnumerator Grind()
        {
            running = true;
            if (grinderSource != null) grinderSource.PlayOneShot(AudioLibrary.Grinder);
            for (float t = 0f; t < grindSeconds; t += 0.5f)
            {
                NoiseSystem.Emit(transform.position, noiseRadius, false, NoiseKind.Object);
                yield return new WaitForSeconds(0.5f);
            }
            running = false;
            readyTime = Time.time + cooldown;
        }
    }
}
