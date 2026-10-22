using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace LastOrder
{
    /// <summary>
    /// Завсегдатай — слепой монстр. Ходит по маршруту и идёт на любой шум из NoiseSystem.
    /// Если стоять тихо, он пройдёт мимо: атакует только того, кого недавно слышал (или в кого упёрся).
    /// Видно его только на камерах наблюдения (слой CCTVOnly).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class MonsterAI : MonoBehaviour
    {
        public enum State { Patrol, Investigate, Search, Attack, Served }

        /// <summary>Активный монстр в сцене — для сердцебиения и музыки.</summary>
        public static MonsterAI Active { get; private set; }

        [Header("Маршрут")]
        [SerializeField] Transform[] patrolPoints;
        [SerializeField] float patrolSpeed = 1.5f;
        [SerializeField] float investigateSpeed = 2.4f;
        [SerializeField] float chaseSpeed = 3.3f;
        [SerializeField] float chaseDistance = 7f;      // если игрок шумит ближе — монстр бросается
        [SerializeField] float searchTime = 4f;          // сколько «принюхивается» на месте шума

        [Header("Атака")]
        [SerializeField] float attackRange = 1.7f;
        [SerializeField] float touchRange = 0.9f;        // упёрся в игрока — слышит его, даже если тихо
        [SerializeField] float attackDamage = 35f;
        [SerializeField] float attackWindup = 0.45f;
        [SerializeField] float attackCooldown = 2.5f;
        [SerializeField] float memorySeconds = 3f;       // сколько помнит услышанного игрока

        [SerializeField] MonsterAnimator anim;
        [SerializeField] MonsterAudio voice;

        NavMeshAgent agent;
        PlayerController player;
        int patrolIndex;
        float searchTimer;
        float lastHeardPlayer = -100f;
        float lastHeardHeartbeat = -100f;
        float lastAttack = -100f;

        public State CurrentState { get; private set; } = State.Patrol;

        void Awake() => agent = GetComponent<NavMeshAgent>();

        void OnEnable()
        {
            Active = this;
            NoiseSystem.OnNoise += Hear;
        }

        void OnDisable()
        {
            NoiseSystem.OnNoise -= Hear;
            if (Active == this) Active = null;
        }

        void Start()
        {
            player = LevelDirector.Instance != null ? LevelDirector.Instance.Player : null;
            GoToNextPatrolPoint();
        }

        public void WarpTo(Vector3 position)
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                agent.Warp(hit.position);
            else
                transform.position = position;
        }

        // ------------- Слух -------------

        void Hear(NoiseEvent e)
        {
            if (CurrentState == State.Attack || CurrentState == State.Served || !agent.isOnNavMesh) return;

            float distance = Vector3.Distance(transform.position, e.Position);
            if (distance > e.Radius) return;

            if (e.FromPlayer)
            {
                lastHeardPlayer = Time.time;
                if (e.Kind == NoiseKind.Heartbeat) lastHeardHeartbeat = Time.time;
            }

            if (CurrentState == State.Patrol && voice != null) voice.Growl();
            CurrentState = State.Investigate;
            agent.speed = e.FromPlayer && distance < chaseDistance ? chaseSpeed : investigateSpeed;
            agent.SetDestination(e.Position);
        }

        // ------------- Поведение -------------

        void Update()
        {
            if (!agent.isOnNavMesh) return;

            switch (CurrentState)
            {
                case State.Patrol:
                    if (Arrived()) GoToNextPatrolPoint();
                    break;

                case State.Investigate:
                    if (Arrived())
                    {
                        CurrentState = State.Search;
                        searchTimer = searchTime;
                    }
                    break;

                case State.Search:
                    // Стоит и медленно «вертит головой», прислушиваясь.
                    transform.Rotate(0f, 60f * Mathf.Sin(Time.time * 1.3f) * Time.deltaTime, 0f);
                    searchTimer -= Time.deltaTime;
                    if (searchTimer <= 0f) GoToNextPatrolPoint();
                    break;
            }

            TryAttack();
        }

        bool Arrived() => !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f;

        void GoToNextPatrolPoint()
        {
            CurrentState = State.Patrol;
            agent.speed = patrolSpeed;
            if (patrolPoints == null || patrolPoints.Length == 0 || !agent.isOnNavMesh) return;
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            agent.SetDestination(patrolPoints[patrolIndex].position);
        }

        /// <summary>Может ли монстр сейчас «почувствовать» игрока рядом.</summary>
        bool SensesPlayer(float distance)
        {
            if (player.IsHidden)
                return Time.time - lastHeardHeartbeat < memorySeconds; // в шкафу выдаёт только сердце
            return Time.time - lastHeardPlayer < memorySeconds || distance < touchRange;
        }

        void TryAttack()
        {
            if (player == null || player.Health.IsDead || CurrentState == State.Attack || CurrentState == State.Served) return;
            if (Time.time - lastAttack < attackCooldown) return;

            float distance = FlatDistance(player.transform.position);
            if (distance < attackRange && SensesPlayer(distance))
                StartCoroutine(AttackRoutine());
        }

        IEnumerator AttackRoutine()
        {
            CurrentState = State.Attack;
            agent.isStopped = true;
            Vector3 look = player.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);

            if (anim != null) anim.PlayAttack();
            if (voice != null) voice.Attack();
            yield return new WaitForSeconds(attackWindup);

            float distance = FlatDistance(player.transform.position);
            if (distance < attackRange + 0.6f && SensesPlayer(distance))
                player.Health.Damage(attackDamage);

            lastAttack = Time.time;
            yield return new WaitForSeconds(0.8f);
            if (CurrentState == State.Served) yield break;

            // После удара он теряет игрока на пару секунд — шанс убежать.
            agent.isStopped = false;
            CurrentState = State.Search;
            searchTimer = 1.5f;
        }

        float FlatDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>Финал: напиток подан. Монстр замирает и становится видимым.</summary>
        public void Serve()
        {
            StopAllCoroutines();
            CurrentState = State.Served;
            if (agent.isOnNavMesh) agent.isStopped = true;
            if (anim != null) anim.Freeze();
            if (voice != null) voice.Calm();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = 0; // Default — теперь его видно и без планшета
        }
    }
}
