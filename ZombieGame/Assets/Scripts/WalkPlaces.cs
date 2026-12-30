using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>外を歩く人間の行き先。歩道の角、公園、キャンプなど、町のあちこちに散らしておく。</summary>
    public class WalkPlaces : MonoBehaviour
    {
        // 次の行き先までの距離 (m)
        private const float Nearest = 6f;
        private const float Farthest = 26f;
        // 危ないと分かっている所から、これより近い行き先は選ばない (m)
        private const float DangerDistance = 13f;

        [SerializeField] private Vector3[] places;

        /// <summary>今のシーンの行き先。なければnull。</summary>
        public static WalkPlaces Current { get; private set; }

        public IReadOnlyList<Vector3> All => places;

        private void OnEnable()
        {
            Current = this;
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
        }

        /// <summary>walkerの次の行き先を選ぶ。来た道を引き返すよりも、先へ進むことが多い。dangerは避ける場所で、なければnull。</summary>
        public bool Choose(Health walker, Vector3? danger, out Vector3 best)
        {
            Vector3 position = walker.transform.position;
            bool doomed = GasZone.IsDoomed(position);
            Vector3 forward = walker.transform.forward;
            best = position;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < places.Length; i++)
            {
                Vector3 offset = Flat(places[i] - position);
                float distance = offset.magnitude;
                if (distance < Nearest || distance > Farthest || Human.IsTaken(places[i], walker)) continue;
                if (!doomed && GasZone.IsDoomed(places[i])) continue; // もうすぐガスに包まれる所へは行かない

                float score = Random.value * 2f + Vector3.Dot(offset / distance, forward);
                if (danger.HasValue)
                {
                    Vector3 fromDanger = Flat(places[i] - danger.Value);
                    if (fromDanger.magnitude < DangerDistance) continue;
                    // 危ない所の横を通り過ぎずに、反対側へ離れる
                    score += 2f * Vector3.Dot(offset / distance, Flat(position - danger.Value).normalized);
                }

                if (score <= bestScore) continue;
                best = places[i];
                bestScore = score;
            }

            return !float.IsNegativeInfinity(bestScore);
        }

        private static Vector3 Flat(Vector3 offset)
        {
            offset.y = 0f;
            return offset;
        }
    }
}
