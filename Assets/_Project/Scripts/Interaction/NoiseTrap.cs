using UnityEngine;

namespace LastOrder
{
    public class NoiseTrap : MonoBehaviour
    {
        public static int Triggered { get; private set; }

        [SerializeField] float loudRadius = 11f;
        [SerializeField] float quietRadius = 2f;
        [SerializeField] float cooldown = 1.2f;

        static bool hintShown;
        float readyAt;

        public static float RadiusFor(bool crouching, float loud, float quiet) => crouching ? quiet : loud;

        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponent<PlayerController>();
            if (player == null || Time.time < readyAt) return;
            readyAt = Time.time + cooldown;
            bool quiet = player.IsCrouching;
            Triggered++;
            NoiseSystem.Emit(transform.position, RadiusFor(quiet, loudRadius, quietRadius), true, NoiseKind.Footsteps);
            Sfx.PlayAt(AudioLibrary.Dishes, transform.position, quiet ? 0.25f : 1f, Random.Range(1.1f, 1.35f));
            if (!quiet && !hintShown)
            {
                hintShown = true;
                Hud.Instance?.ShowMessage("Хруст осколков! По стеклу — только пригнувшись (C).", 3f);
            }
        }
    }
}
