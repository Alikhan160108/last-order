using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Здоровье 0..100. Само значение хранится в GameSession, чтобы переходить между сценами.
    /// Удар монстра −35, передозировка −5/с, бутылка воды +30.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        [SerializeField] AudioSource voiceSource;

        public float Current => GameSession.Health;
        public float Normalized => GameSession.Health / GameSession.MaxHealth;
        public bool IsDead { get; private set; }
        /// <summary>Время последнего урона — HUD по нему делает красную вспышку.</summary>
        public float LastDamageTime { get; private set; } = -100f;

        public void Damage(float amount, bool playSound = true)
        {
            if (IsDead || amount <= 0f) return;
            GameSession.Health = Mathf.Max(0f, GameSession.Health - amount);
            LastDamageTime = Time.time;
            if (playSound && voiceSource != null) voiceSource.PlayOneShot(AudioLibrary.PlayerHurt);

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
