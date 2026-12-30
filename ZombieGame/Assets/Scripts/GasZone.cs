using System;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace ZombieGame
{
    /// <summary>
    /// 町を外から包んでいくガス。ガスのない範囲は少しずつせまくなり、最後にはなくなる。ガスの中では、ゾンビも人間も体力が減り続け、回復もしない。
    /// 試合が始まると有効になり、そこから時間を数える。オンラインの試合では、どの端末でも同じ時刻に同じ所まで広がる。
    /// </summary>
    public class GasZone : MonoBehaviour
    {
        // 体力を減らす間隔 (秒)
        private const float DamageInterval = 0.5f;

        [Tooltip("始まったときの、ガスのない範囲の半径 (m)。町の角まで入る大きさにする")]
        [SerializeField] private float startRadius = 115f;
        [Tooltip("町の一辺の半分 (m)")]
        [SerializeField] private float townSize = 80f;
        [SerializeField] private GasStage[] stages;
        [Tooltip("ガスの見た目")]
        [SerializeField] private Material material;

        private GasPlan plan;
        private GasCloud cloud;
        private float startTime;
        private float nextDamageTime;
        private float debt; // まだ体力から引いていない、1に満たない分

        /// <summary>今の試合のガス。試合が始まる前と、ガスのないシーンではnull。</summary>
        public static GasZone Current { get; private set; }

        public GasState State { get; private set; }

        /// <summary>何回せまくなるか。</summary>
        public int StageCount => stages.Length;

        /// <summary>今回、せまくなり始めてから終わるまでの時間 (秒)。</summary>
        public float StageLength => stages[Mathf.Min(State.Stage, stages.Length - 1)].shrink;

        /// <summary>positionが、今ガスの中かどうか。marginだけ縁に近い所も、ガスの中とみなす。</summary>
        public static bool IsGas(Vector3 position, float margin = 0f)
        {
            return Current != null && Current.State.Circle.DepthAt(position) < margin;
        }

        /// <summary>positionが、次にせまくなったときに、ガスの中になるかどうか。</summary>
        public static bool IsDoomed(Vector3 position)
        {
            return Current != null && Current.State.Next.DepthAt(position) < 0f;
        }

        private void OnEnable()
        {
            OnlineMatch match = OnlineMatch.Current;
            WalkPlaces places = WalkPlaces.Current;
            startTime = Time.time;
            plan = new GasPlan(stages, startRadius, townSize, places != null ? places.All : Array.Empty<Vector3>(),
                match != null ? match.GasSeed : Random.Range(0, ushort.MaxValue));
            State = plan.At(0f);
            cloud = new GasCloud(material);
            Current = this;
        }

        private void OnDisable()
        {
            cloud.Dispose();
            if (Current == this) Current = null;
        }

        private void Update()
        {
            GasState before = State;
            State = plan.At(Elapsed());
            if (State.IsShrinking && (!before.IsShrinking || State.Stage != before.Stage)) SoundPlayer.Play(SoundKind.GasAlarm);
            cloud.Draw(State.Circle);
            if (Time.time < nextDamageTime) return;

            nextDamageTime = Time.time + DamageInterval;
            if (!OnlineMatch.IsReferee) return;
            debt += State.Damage * DamageInterval;
            int damage = Mathf.FloorToInt(debt);
            debt -= damage;
            Choke(damage);
        }

        // 始まってからの時間 (秒)。ほかの端末では、部屋の主の時計に合わせる
        private float Elapsed()
        {
            OnlineMatch match = OnlineMatch.Current;
            return match != null && match.HasClock ? Mathf.Max(match.Elapsed - LobbyScreen.BeginTime, 0f) : Time.time - startTime;
        }

        private void Choke(int damage)
        {
            Health toughest = FindToughest();
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health health = Health.All[i];
                if (health.IsDead || !IsGas(health.transform.position)) continue;
                // 残りの全員が同時に倒れて、勝者がいなくなることがないように、いちばん元気なゾンビはガスでは倒れない
                health.Choke(health == toughest ? Mathf.Min(damage, health.Amount - 1) : damage);
            }
        }

        private static Health FindToughest()
        {
            Health toughest = null;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health health = Health.All[i];
                if (health.Team != Team.Zombie || health.IsDead) continue;
                if (toughest == null || health.Amount > toughest.Amount) toughest = health;
            }

            return toughest;
        }

        /// <summary>fromから逃げ込むのによい、次の範囲の中の場所。今いる側に近い所を選ぶ。</summary>
        public Vector3 ChoosePlace(Vector3 from)
        {
            GasCircle next = State.Next;
            Vector3 offset = from - next.Center;
            offset.y = 0f;
            float distance = Mathf.Min(offset.magnitude, next.Radius);
            for (int i = 0; i < 8; i++)
            {
                Vector3 side = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * offset.normalized;
                Vector3 spot = next.Center + side * (distance * Random.Range(0.35f, 0.85f));
                if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) && Shelter.At(hit.position) == null)
                    return hit.position;
            }

            return next.Center;
        }
    }
}
