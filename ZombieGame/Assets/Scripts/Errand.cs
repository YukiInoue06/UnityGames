using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 近くに見つけた物まで歩いて行く用事。敵ゾンビが、倒れた人間や、落ちている物を取りに行くのに使う。
    /// 長くかかりすぎたら、たどり着けないとみなして、その物はもうねらわない。
    /// </summary>
    public class Errand<T> where T : Behaviour
    {
        // 向かい始めてから、この時間 (秒) で用が済まなければ、たどり着けないとみなす
        private const float Patience = 7f;
        private const float LookInterval = 0.3f;
        // ガスの縁にこれより近い物は、取りに行かない (m)
        private const float GasMargin = 1f;

        private readonly Func<T, bool> wants;
        private readonly Func<T, Vector3> locate;
        private T refused; // たどり着けず、あきらめた物
        private float startTime;
        private float nextLookTime;

        /// <summary>wantsは、今それがほしいか。locateは、それがある場所。</summary>
        public Errand(Func<T, bool> wants, Func<T, Vector3> locate)
        {
            this.wants = wants;
            this.locate = locate;
        }

        /// <summary>向かっている物。なければnull。</summary>
        public T Goal { get; private set; }

        public Vector3 Place => locate(Goal);

        public void Drop()
        {
            Goal = null;
        }

        /// <summary>
        /// 向かう物があればtrue。なければ、eyeから見えてdistanceより近い物の中で、いちばん近いものを選ぶ。行く気がある間、毎フレーム呼ぶ。
        /// </summary>
        public bool Continue(IReadOnlyList<T> all, Vector3 eye, float distance)
        {
            if (Goal != null && Time.time - startTime > Patience) refused = Goal;
            if (Goal != null && Goal != refused && Goal.isActiveAndEnabled && wants(Goal)) return true;

            Goal = null;
            if (Time.time < nextLookTime) return false;
            nextLookTime = Time.time + LookInterval;
            Goal = FindNearest(all, eye, distance);
            startTime = Time.time;
            return Goal != null;
        }

        private T FindNearest(IReadOnlyList<T> all, Vector3 eye, float distance)
        {
            T nearest = null;
            for (int i = 0; i < all.Count; i++)
            {
                T one = all[i];
                if (one == refused || !one.isActiveAndEnabled) continue;

                Vector3 offset = locate(one) - eye;
                offset.y = 0f;
                if (offset.magnitude >= distance || !wants(one) || GasZone.IsGas(locate(one), GasMargin)) continue;
                if (Physics.Linecast(eye, locate(one) + Vector3.up * 0.3f)) continue;
                nearest = one;
                distance = offset.magnitude;
            }

            return nearest;
        }
    }
}
