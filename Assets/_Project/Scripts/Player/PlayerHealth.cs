using UnityEngine;

namespace LastOrder
{
    public class PlayerHealth : MonoBehaviour
    {
        [SerializeField] AudioSource voiceSource;

        public float Current => GameSession.Health;
        public float Normalized => GameSession.Health / GameSession.MaxHealth;
        public bool IsDead { get; private set; }
        public float LastDamageTime { get; private set; } = -100f;

        public void Damage(float amount, bool playSound = true)
        {
            if (IsDead || amount <= 0f) return;
            GameSession.Health = Mathf.Max(0f, GameSession.Health - amount * GameSettings.DamageScale);
            LastDamageTime = Time.time;
            if (playSound && voiceSource != null) voiceSource.PlayClip(AudioLibrary.PlayerHurt);

            if (GameSession.Health <= 0f) Die();
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            GameSession.Health = Mathf.Min(GameSession.MaxHealth, GameSession.Health + amount);
        }

        void Die()
        {
            IsDead = true;
            var controller = GetComponent<PlayerController>();
            if (controller != null) controller.AddLock(this);
            LevelDirector.Instance?.PlayerDied();
        }
    }
}
