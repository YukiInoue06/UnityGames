using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>
    /// 自分で動く人間とゾンビに共通の部分。うろつく、見つける、殴る、殴られてよろける。
    /// 全員「Ignore Raycast」レイヤーに置く。互いの体で視線をさえぎらないため。
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health), typeof(MeleeAttack))]
    public abstract class Npc : MonoBehaviour
    {
        protected const float EyeHeight = 1.5f;
        private const float ChestHeight = 1.1f;
        /// <summary>攻撃を受けて、よろけている時間 (秒)。</summary>
        public const float StaggerTime = 0.35f;
        // 人数が多いと、毎フレーム全員を見比べるのは重い。まわりを見回すのは、この間隔 (秒) ごとにする
        private const float LookInterval = 0.15f;
        // うろつく先が見つからなかったときに、選び直すまでの時間 (秒)
        private const float RetryTime = 0.2f;

        [Header("見つける")]
        [Tooltip("見える距離 (m)")]
        [SerializeField] private float viewDistance = 9f;
        [Tooltip("見える範囲の角度 (度)。正面を中心に、左右に半分ずつ")]
        [SerializeField, Range(0f, 360f)] private float viewAngle = 120f;
        [Tooltip("この距離 (m) より近いと、背後にいても気づく")]
        [SerializeField] private float senseDistance = 1.5f;

        [Header("うろつく")]
        [SerializeField] private float wanderSpeed = 0.8f;
        [Tooltip("一度に歩く、いちばん遠い距離 (m)")]
        [SerializeField] private float wanderRadius = 5f;

        [Header("攻撃")]
        [Tooltip("振りかぶりながら踏み込む速さ (m/秒)")]
        [SerializeField] private float lungeSpeed = 2.6f;

        [Header("見た目")]
        [SerializeField] private BodyAnimator body;

        private ZombieBody character; // 人間はnull
        private float nextWanderTime;
        private float nextLookTime;
        private Health spotted; // 最後に見回したときに、いちばん近くに見えた敵

        protected float ViewDistance => viewDistance;

        /// <summary>ガスから逃げる時と、逃げる先。</summary>
        protected GasSense Gas { get; private set; }

        protected NavMeshAgent Agent { get; private set; }
        protected Health Self { get; private set; }
        protected MeleeAttack Attack { get; private set; }

        /// <summary>飛びつき攻撃。できない者はnull。</summary>
        protected LeapAttack Leap { get; private set; }

        /// <summary>キャラクターごとに違うスキル。人間はnull。</summary>
        protected Skill Skill => character != null ? character.Skill : null;

        /// <summary>銃。持っていない者はnull。</summary>
        protected GunAttack Gun { get; private set; }

        protected virtual void Start()
        {
            Self = GetComponent<Health>();
            Gas = new GasSense(transform);
            Attack = GetComponent<MeleeAttack>();
            Leap = GetComponent<LeapAttack>();
            character = GetComponent<ZombieBody>();
            Gun = GetComponent<GunAttack>();
            nextWanderTime = Time.time + Random.Range(0f, 3f);
            nextLookTime = Time.time + Random.Range(0f, LookInterval); // 全員が同じフレームに見回さないようにする

            // NavMeshができる前に有効だとエラーになるので、プレハブでは無効にしてある
            Agent = GetComponent<NavMeshAgent>();
            Agent.enabled = true;
        }

        private void Update()
        {
            if (Self.IsDead) return;

            bool leaping = Leap != null && Leap.IsActive;
            bool skilling = Skill != null && Skill.IsActive;
            bool shooting = Gun != null && Gun.IsActive;
            bool busy = Attack.IsActive || leaping || skilling || shooting;
            body.IsStaggering = Self.IsStunned || (!busy && Time.time - Self.LastHitTime < StaggerTime);
            if (busy || body.IsStaggering) OnInterrupted();
            if (leaping) ContinueLeap();
            else if (skilling) ContinueSkill();
            else if (shooting) ContinueShot();
            else if (Attack.IsActive) ContinueAttack();
            else if (body.IsStaggering) Stop();
            else body.Focus = Think();
        }

        /// <summary>戦う相手かどうか。</summary>
        protected abstract bool IsEnemy(Health other);

        /// <summary>攻撃中でも、よろけている間でもないときの行動。気にしている相手を返す。いなければnull。</summary>
        protected abstract Health Think();

        /// <summary>攻撃中か、よろけていて、Thinkを呼べないときに、代わりに呼ばれる。</summary>
        protected virtual void OnInterrupted() { }

        private void ContinueAttack()
        {
            if (Attack.IsWindingUp)
            {
                Face(Attack.Target);
                if (Self.DistanceTo(Attack.Target) > MeleeAttack.ClosestDistance)
                    MoveTo(Attack.Target.transform.position, lungeSpeed);
                else Stop();
            }

            if (Attack.Tick()) Stop();
        }

        // 地面に沿って進むので、壁や物は飛び越えない
        private void ContinueLeap()
        {
            Leap.Tick();
            Face(Leap.Direction);
            Agent.Move(Self.StepAroundBodies(Leap.Velocity * Time.deltaTime));
        }

        private void ContinueSkill()
        {
            Skill.Tick();
            body.Focus = null; // 顔を向けると、のけぞる動きが見えなくなる
            if (Skill.RunRate > 0f) Rampage();
            else Face(Skill.Direction);
        }

        /// <summary>走り回りながら使うスキルの間の、体の動かし方。</summary>
        protected virtual void Rampage() { }

        private void ContinueShot()
        {
            Gun.Tick();
            Face(Gun.Direction);
            body.Focus = null; // 顔を向けると銃までつられて動き、ねらいがずれて見える
        }

        protected void Wander()
        {
            // 着いたら少し立ち止まり、それから次の場所へ向かう
            if (!HasArrived())
            {
                nextWanderTime = Time.time + ChooseRestTime();
            }
            else if (Time.time >= nextWanderTime)
            {
                if (ChooseSpot(out Vector3 spot)) MoveTo(spot, WanderSpeed);
                else nextWanderTime = Time.time + RetryTime;
            }
        }

        protected virtual float WanderSpeed => wanderSpeed;

        /// <summary>着いた場所で立ち止まっている時間 (秒)。</summary>
        protected virtual float ChooseRestTime() => Random.Range(1f, 4f);

        /// <summary>うろつくときの、次の行き先を選ぶ。今は動かないほうがよければfalse。</summary>
        protected virtual bool ChooseSpot(out Vector3 spot)
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            Vector3 target = transform.position + new Vector3(offset.x, 0f, offset.y);
            bool found = NavMesh.SamplePosition(target, out NavMeshHit hit, 1f, NavMesh.AllAreas);
            spot = hit.position;
            return found && !GasZone.IsGas(spot);
        }

        /// <summary>その場で止まり、少し間を置いてから、またうろつき始める。</summary>
        protected void Rest(float seconds)
        {
            Stop();
            nextWanderTime = Time.time + seconds;
        }

        /// <summary>見えている中で、いちばん近い敵。いなければnull。警戒中は、向きを問わず気づく。</summary>
        protected Health FindNearestEnemy(bool alert)
        {
            if (Time.time >= nextLookTime)
            {
                nextLookTime = Time.time + LookInterval;
                spotted = LookAround(alert);
            }
            else if (spotted != null && !CanSee(spotted, alert)) spotted = null;

            return spotted;
        }

        private Health LookAround(bool alert)
        {
            Health nearest = null;
            float nearestDistance = viewDistance;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other == Self || !IsEnemy(other)) continue;

                float distance = Self.DistanceTo(other);
                if (distance > nearestDistance || !CanSee(other, alert)) continue;
                nearest = other;
                nearestDistance = distance;
            }

            return nearest;
        }

        protected bool CanSee(Health other, bool alert)
        {
            if (other.IsDead) return false;

            Vector3 offset = Self.OffsetTo(other);
            if (offset.magnitude > viewDistance) return false;
            if (!alert && offset.magnitude > senseDistance
                && Vector3.Angle(transform.forward, offset) > viewAngle * 0.5f) return false;

            return !Physics.Linecast(
                transform.position + Vector3.up * EyeHeight,
                other.transform.position + Vector3.up * ChestHeight);
        }

        protected void MoveTo(Vector3 destination, float speed)
        {
            Agent.speed = speed;
            Agent.SetDestination(destination);
        }

        protected void Stop()
        {
            Agent.ResetPath();
            Agent.velocity = Vector3.zero; // すべらずにその場で止める
        }

        protected bool HasArrived()
        {
            return !Agent.pathPending && Agent.remainingDistance <= 0.1f;
        }

        protected void Face(Health other)
        {
            Face(Self.OffsetTo(other));
        }

        protected void Face(Vector3 direction)
        {
            Face(direction, Agent.angularSpeed);
        }

        /// <summary>その場で向きを変える。turnSpeedは回る速さ (度/秒)。</summary>
        protected void Face(Vector3 direction, float turnSpeed)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
        }
    }
}
