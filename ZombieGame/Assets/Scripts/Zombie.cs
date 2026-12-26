using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>
    /// ゾンビ。普段はうろつき、プレイヤーが視界に入ると追いかけ、近づくと攻撃する。
    /// 見失うと、最後に見た場所まで行ってから、またうろつく。
    /// ゾンビとプレイヤーは「Ignore Raycast」レイヤーに置く。互いの体で視線をさえぎらないため。
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Zombie : MonoBehaviour
    {
        private enum State { Wander, Chase, Attack }

        private const float EyeHeight = 1.5f;
        private const float PlayerChestHeight = 1.1f;
        // 体がめり込まないように、これより近くへは踏み込まない
        private const float ClosestDistance = 0.9f;

        [Header("見つける")]
        [Tooltip("見える距離 (m)")]
        [SerializeField] private float viewDistance = 9f;
        [Tooltip("見える範囲の角度 (度)。正面を中心に、左右に半分ずつ")]
        [SerializeField, Range(0f, 360f)] private float viewAngle = 120f;
        [Tooltip("この距離 (m) より近いと、背後にいても気づく")]
        [SerializeField] private float senseDistance = 1.5f;
        [Tooltip("見失ってから、あきらめるまでの最長の時間 (秒)")]
        [SerializeField] private float memoryTime = 6f;

        [Header("動き (m/秒)")]
        [SerializeField] private float wanderSpeed = 0.8f;
        [Tooltip("プレイヤーの歩き(2.5)より速く、走り(5)より遅くしておく")]
        [SerializeField] private float chaseSpeed = 3.2f;
        [Tooltip("うろつくときに一度に歩く、いちばん遠い距離 (m)")]
        [SerializeField] private float wanderRadius = 5f;

        [Header("攻撃")]
        [Tooltip("この距離 (m) まで近づくと攻撃を始める")]
        [SerializeField] private float attackRange = 1.2f;
        [Tooltip("振りかぶってから当たるまでの時間 (秒)。この間に走って離れればよけられる")]
        [SerializeField] private float attackWindup = 0.7f;
        [Tooltip("振りかぶりながら踏み込む速さ (m/秒)。プレイヤーの歩き(2.5)より速くして、歩くだけではよけられないようにする")]
        [SerializeField] private float lungeSpeed = 2.6f;
        [Tooltip("攻撃を始めてから、次に動けるようになるまでの時間 (秒)")]
        [SerializeField] private float attackDuration = 1.4f;
        [SerializeField] private int attackDamage = 15;

        [Header("見た目")]
        [SerializeField] private Transform model;
        [SerializeField] private Transform arms;

        private NavMeshAgent agent;
        private PlayerHealth player;
        private State state;
        private Vector3 lastSeenPosition;
        private float lastSeenTime;
        private float nextWanderTime;
        private float attackStartTime;
        private bool attackLanded;
        private float swayOffset;

        private void Start()
        {
            player = FindAnyObjectByType<PlayerHealth>();
            swayOffset = Random.value * 10f;
            nextWanderTime = Time.time + Random.Range(0f, 3f);

            // NavMeshができる前に有効だとエラーになるので、プレハブでは無効にしてある
            agent = GetComponent<NavMeshAgent>();
            agent.enabled = true;
        }

        private void Update()
        {
            bool seesPlayer = CanSeePlayer();
            if (seesPlayer)
            {
                lastSeenPosition = player.transform.position;
                lastSeenTime = Time.time;
            }

            switch (state)
            {
                case State.Wander: Wander(seesPlayer); break;
                case State.Chase: Chase(seesPlayer); break;
                case State.Attack: Attack(); break;
            }

            Animate();
        }

        private void Wander(bool seesPlayer)
        {
            if (seesPlayer)
            {
                state = State.Chase;
                return;
            }

            // 着いたら少し立ち止まり、それから次の場所へ向かう
            if (!HasArrived())
            {
                nextWanderTime = Time.time + Random.Range(1f, 4f);
            }
            else if (Time.time >= nextWanderTime)
            {
                Vector2 offset = Random.insideUnitCircle * wanderRadius;
                Vector3 target = transform.position + new Vector3(offset.x, 0f, offset.y);
                if (NavMesh.SamplePosition(target, out NavMeshHit hit, 1f, NavMesh.AllAreas))
                    MoveTo(hit.position, wanderSpeed);
            }
        }

        private void Chase(bool seesPlayer)
        {
            if (seesPlayer)
            {
                MoveTo(lastSeenPosition, chaseSpeed);
                if (DistanceToPlayer() <= attackRange) StartAttack();
                return;
            }

            // 攻撃で足を止めた後に見失ったときは、最後に見た場所へ歩き直す
            if (!agent.pathPending && !agent.hasPath && !HasReachedLastSeen()) MoveTo(lastSeenPosition, chaseSpeed);

            if (player.IsDead || HasReachedLastSeen() || Time.time - lastSeenTime > memoryTime)
            {
                Stop();
                nextWanderTime = Time.time + 1f;
                state = State.Wander;
            }
        }

        private void StartAttack()
        {
            attackStartTime = Time.time;
            attackLanded = false;
            state = State.Attack;
        }

        private void Attack()
        {
            float elapsed = Time.time - attackStartTime;
            if (!attackLanded)
            {
                FacePlayer();
                if (DistanceToPlayer() > ClosestDistance) MoveTo(player.transform.position, lungeSpeed);
                else Stop();

                if (elapsed >= attackWindup)
                {
                    attackLanded = true;
                    Stop();
                    // 腕を伸ばす分、攻撃を始める距離より少し遠くまで届く
                    if (DistanceToPlayer() <= attackRange * 1.2f) player.TakeDamage(attackDamage);
                }
            }

            if (elapsed >= attackDuration) state = State.Chase;
        }

        private bool CanSeePlayer()
        {
            if (player.IsDead) return false;

            float distance = DistanceToPlayer();
            if (distance > viewDistance) return false;

            // 追っている間は目を離さないので、向きは問わない
            if (state == State.Wander && distance > senseDistance)
            {
                Vector3 direction = player.transform.position - transform.position;
                direction.y = 0f;
                if (Vector3.Angle(transform.forward, direction) > viewAngle * 0.5f) return false;
            }

            return !Physics.Linecast(
                transform.position + Vector3.up * EyeHeight,
                player.transform.position + Vector3.up * PlayerChestHeight);
        }

        private float DistanceToPlayer()
        {
            Vector3 offset = player.transform.position - transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        private void MoveTo(Vector3 destination, float speed)
        {
            agent.speed = speed;
            agent.SetDestination(destination);
        }

        private void Stop()
        {
            agent.ResetPath();
            agent.velocity = Vector3.zero; // すべらずにその場で止める
        }

        private bool HasArrived()
        {
            return !agent.pathPending && agent.remainingDistance <= 0.1f;
        }

        // 壁ぎわまでは近づけないことがあるので、少し手前でも着いたことにする
        private bool HasReachedLastSeen()
        {
            Vector3 offset = lastSeenPosition - transform.position;
            offset.y = 0f;
            return offset.magnitude <= 0.7f;
        }

        private void FacePlayer()
        {
            Vector3 direction = player.transform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(direction), agent.angularSpeed * Time.deltaTime);
        }

        // 気づくと腕を前に上げる。攻撃では体を反らしてから前に倒す
        private void Animate()
        {
            float armAngle = state == State.Wander ? 75f : 0f;
            float lean = 0f;
            if (state == State.Attack)
            {
                float elapsed = Time.time - attackStartTime;
                if (elapsed < attackWindup)
                {
                    armAngle = -50f;
                    lean = -15f;
                }
                else if (elapsed < attackWindup + 0.25f)
                {
                    armAngle = 20f;
                    lean = 30f;
                }
            }

            float sway = Mathf.Sin((Time.time + swayOffset) * 6f) * 5f * Mathf.Clamp01(agent.velocity.magnitude);
            float blend = 1f - Mathf.Exp(-15f * Time.deltaTime);
            arms.localRotation = Quaternion.Slerp(arms.localRotation, Quaternion.Euler(armAngle, 0f, 0f), blend);
            model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.Euler(lean, 0f, sway), blend);
        }
    }
}
