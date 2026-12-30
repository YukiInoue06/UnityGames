using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>ガスが1回せまくなるときの決まり。</summary>
    [Serializable]
    public struct GasStage
    {
        [Tooltip("せまくなり始めるまでの時間 (秒)")]
        public float wait;
        [Tooltip("せまくなっていく時間 (秒)")]
        public float shrink;
        [Tooltip("せまくなり終わったときの、ガスのない範囲の半径 (m)。0なら、どこも安全でなくなる")]
        public float radius;
        [Tooltip("この間、ガスの中で1秒に減る体力")]
        public float damage;
    }

    /// <summary>
    /// 1試合の間に、ガスがどこへ向かってせまくなるか。始まる前に、最後まで決めておく。
    /// 次の範囲は、必ず今の範囲の中に入る。同じ番号 (seed) からは、どの端末でも同じ計画ができる。
    /// </summary>
    public class GasPlan
    {
        private readonly GasStage[] stages;
        private readonly GasCircle[] circles; // 先頭は、始まったときの範囲。stagesより1つ多い

        /// <summary>startRadiusは、始まったときの範囲の半径。townSizeは、町の一辺の半分。placesは、最後の場所の候補。</summary>
        public GasPlan(GasStage[] stages, float startRadius, float townSize, IReadOnlyList<Vector3> places, int seed)
        {
            this.stages = stages;
            System.Random random = new System.Random(seed);
            circles = new GasCircle[stages.Length + 1];
            circles[0] = new GasCircle(Vector3.zero, startRadius);
            for (int i = 0; i < stages.Length; i++)
            {
                float radius = stages[i].radius;
                // 最初の範囲は、町の外へはみ出さないようにする
                GasCircle room = i == 0
                    ? new GasCircle(Vector3.zero, Mathf.Max(townSize - radius, 0f))
                    : new GasCircle(circles[i].Center, circles[i].Radius - radius);
                bool isLast = i >= stages.Length - 2; // 最後の2回は、家の中や物の間にならないように、開けた場所から選ぶ
                Vector3 center = isLast && ChoosePlace(room, places, random, out Vector3 place) ? place : ChoosePoint(room, random);
                circles[i + 1] = new GasCircle(center, radius);
            }
        }

        /// <summary>始まってからtime秒後の様子。</summary>
        public GasState At(float time)
        {
            for (int i = 0; i < stages.Length; i++)
            {
                GasStage stage = stages[i];
                if (time < stage.wait) return new GasState(i, circles[i], circles[i + 1], false, stage.wait - time, stage.damage);
                time -= stage.wait;
                if (time < stage.shrink)
                    return new GasState(i, GasCircle.Lerp(circles[i], circles[i + 1], time / stage.shrink), circles[i + 1],
                        true, stage.shrink - time, stage.damage);
                time -= stage.shrink;
            }

            GasCircle last = circles[stages.Length];
            return new GasState(stages.Length, last, last, false, 0f, stages[stages.Length - 1].damage);
        }

        private static Vector3 ChoosePoint(GasCircle room, System.Random random)
        {
            float turn = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt((float)random.NextDouble()) * room.Radius;
            return room.Center + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * distance;
        }

        private static bool ChoosePlace(GasCircle room, IReadOnlyList<Vector3> places, System.Random random, out Vector3 chosen)
        {
            chosen = room.Center;
            int count = 0;
            for (int i = 0; i < places.Count; i++)
            {
                if (room.DepthAt(places[i]) < 0f) continue;
                // 何番目が最後でも、どの場所も同じ確からしさで選ばれる
                count++;
                if (random.Next(count) == 0) chosen = places[i];
            }

            return count > 0;
        }
    }

    /// <summary>ある時刻の、ガスの様子。</summary>
    public readonly struct GasState
    {
        public GasState(int stage, GasCircle circle, GasCircle next, bool isShrinking, float remaining, float damage)
        {
            Stage = stage;
            Circle = circle;
            Next = next;
            IsShrinking = isShrinking;
            Remaining = remaining;
            Damage = damage;
        }

        /// <summary>何回目か。最初は0で、すっかり閉じた後は、回数と同じ数になる。</summary>
        public int Stage { get; }

        /// <summary>今、ガスのない範囲。</summary>
        public GasCircle Circle { get; }

        /// <summary>次にせまくなり終わったときの範囲。</summary>
        public GasCircle Next { get; }

        public bool IsShrinking { get; }

        /// <summary>せまくなり始めるまでか、せまくなり終わるまでの時間 (秒)。</summary>
        public float Remaining { get; }

        /// <summary>ガスの中で1秒に減る体力。</summary>
        public float Damage { get; }
    }
}
