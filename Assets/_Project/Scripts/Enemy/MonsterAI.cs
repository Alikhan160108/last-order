using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace LastOrder
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class MonsterAI : MonoBehaviour
    {
        public enum State { Patrol, Investigate, Search, Attack, Served }

        public static MonsterAI Active { get; private set; }

        [Header("Маршрут")]
        [SerializeField] Transform[] patrolPoints;
        [SerializeField] float patrolSpeed = 1.5f;
        [SerializeField] float investigateSpeed = 2.4f;
        [SerializeField] float chaseSpeed = 3.3f;
        [SerializeField] float chaseDistance = 7f;
        [SerializeField] float searchTime = 4f;
        [SerializeField, Range(0f, 1f)] float listenChance = 0.4f;
        [Header("Атака")]
        [SerializeField] float attackRange = 1.7f;
        [SerializeField] float touchRange = 0.9f;
        [SerializeField] float attackDamage = 35f;
        [SerializeField] float attackWindup = 0.45f;
        [SerializeField] float attackCooldown = 2.5f;
        [SerializeField] float memorySeconds = 3f;

        [SerializeField] MonsterAnimator anim;
        [SerializeField] MonsterAudio voice;

        NavMeshAgent agent;
        PlayerController player;
        int patrolIndex;
        float searchTimer;
        float lastHeardPlayer = -100f;
        float lastHeardHeartbeat = -100f;
        float lastAttack = -100f;
        float baseSpeed;
        float listenUntil;
        float hearingScale = 1f;

        public State CurrentState { get; private set; } = State.Patrol;
        public float SpeedScale { get; set; } = 1f;
        public bool Chasing => CurrentState == State.Attack || (CurrentState == State.Investigate && baseSpeed >= chaseSpeed);
        public bool Listening => CurrentState == State.Patrol && Time.time < listenUntil;
        public Vector3 LastNoise { get; private set; }
        public float LastNoiseTime { get; private set; } = -100f;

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

        void Hear(NoiseEvent e)
        {
            if (CurrentState == State.Attack || CurrentState == State.Served || !agent.isOnNavMesh) return;

            float distance = Vector3.Distance(transform.position, e.Position);
            if (distance > e.Radius * hearingScale * GameSettings.HearingScale) return;

            if (e.FromPlayer)
            {
                lastHeardPlayer = Time.time;
                if (e.Kind == NoiseKind.Heartbeat) lastHeardHeartbeat = Time.time;
            }

            LastNoise = e.Position;
            LastNoiseTime = Time.time;
            if (CurrentState == State.Patrol && voice != null) voice.Growl();
            listenUntil = 0f;
            if (voice != null) voice.HoldBreath(false);
            CurrentState = State.Investigate;
            baseSpeed = e.FromPlayer && distance < chaseDistance ? chaseSpeed : investigateSpeed;
            agent.speed = baseSpeed * SpeedScale * GameSettings.MonsterSpeedScale;
            agent.SetDestination(e.Position);
        }

        void Update()
        {
            if (!agent.isOnNavMesh) return;
            agent.speed = baseSpeed * SpeedScale * GameSettings.MonsterSpeedScale;

            switch (CurrentState)
            {
                case State.Patrol:
                    if (listenUntil > 0f)
                    {
                        if (Time.time >= listenUntil)
                        {
                            listenUntil = 0f;
                            if (voice != null) voice.HoldBreath(false);
                            GoToNextPatrolPoint();
                        }
                    }
                    else if (Arrived())
                    {
                        if (Random.value < listenChance)
                        {
                            listenUntil = Time.time + Random.Range(2f, 4.5f);
                            if (voice != null) voice.HoldBreath(true);
                        }
                        else GoToNextPatrolPoint();
                    }
                    break;

                case State.Investigate:
                    if (Arrived())
                    {
                        CurrentState = State.Search;
                        searchTimer = searchTime;
                    }
                    break;

                case State.Search:

                    transform.Rotate(0f, 60f * Mathf.Sin(Time.time * 1.3f) * Time.deltaTime, 0f);
                    searchTimer -= Time.deltaTime;
                    if (searchTimer <= 0f) GoToNextPatrolPoint();
                    break;
            }

            TryAttack();
        }

        public float HearingScale => hearingScale;

        public void Harden(float hearing, float speed, float listen)
        {
            hearingScale = Mathf.Max(1f, hearing);
            patrolSpeed *= speed;
            investigateSpeed *= speed;
            listenChance = Mathf.Clamp01(listen);
            if (CurrentState == State.Patrol) baseSpeed = patrolSpeed;
        }

        bool Arrived() => !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f;

        void GoToNextPatrolPoint()
        {
            CurrentState = State.Patrol;
            baseSpeed = patrolSpeed;
            agent.speed = baseSpeed * SpeedScale * GameSettings.MonsterSpeedScale;
            if (patrolPoints == null || patrolPoints.Length == 0 || !agent.isOnNavMesh) return;
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            agent.SetDestination(patrolPoints[patrolIndex].position);
        }

        bool SensesPlayer(float distance)
        {
            if (player.IsHidden)
                return Time.time - lastHeardHeartbeat < memorySeconds;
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

        public void Serve()
        {
            StopAllCoroutines();
            CurrentState = State.Served;
            listenUntil = 0f;
            if (agent.isOnNavMesh) agent.isStopped = true;
            if (anim != null) anim.Freeze();
            if (voice != null) voice.Calm();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = 0;
        }
    }
}
