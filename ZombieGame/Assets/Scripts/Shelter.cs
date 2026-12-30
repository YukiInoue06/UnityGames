using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 人間が立てこもる家。このオブジェクトを家のまん中に置く。
    /// 家の中から始めた人間と、家へ逃げ込んだ人間は、ここに書いた場所に立って家を守る。
    /// </summary>
    public class Shelter : MonoBehaviour
    {
        private static readonly List<Shelter> all = new List<Shelter>();

        [Tooltip("家の広さ。横 (X) と奥行き (Z) (m)")]
        [SerializeField] private Vector2 size = new Vector2(10f, 8f);
        [Tooltip("入口。家のまん中から見た位置 (m)")]
        [SerializeField] private Vector3 door;
        [Tooltip("入口を出た所。家のまん中から見た位置 (m)")]
        [SerializeField] private Vector3 porch;
        [Tooltip("家の中で立つ場所。家のまん中から見た位置 (m)。入口の近くと奥の、両方を入れておく")]
        [SerializeField] private Vector3[] posts;

        /// <summary>町にある家のすべて。</summary>
        public static IReadOnlyList<Shelter> All => all;

        public Vector3 Door => transform.position + door;

        public Vector3 Porch => transform.position + porch;

        public int PostCount => posts.Length;

        private void OnEnable()
        {
            all.Add(this);
        }

        private void OnDisable()
        {
            all.Remove(this);
        }

        public Vector3 Post(int index)
        {
            return transform.position + posts[index];
        }

        public bool Contains(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            return Mathf.Abs(offset.x) <= size.x * 0.5f && Mathf.Abs(offset.z) <= size.y * 0.5f;
        }

        /// <summary>positionが中にある家。外ならnull。</summary>
        public static Shelter At(Vector3 position)
        {
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Contains(position)) return all[i];
            }

            return null;
        }

        /// <summary>歩いて行くときの、おおよその道のり (m)。家の中と外は、入口を通らないと行き来できない。</summary>
        public static float WalkDistance(Vector3 from, Vector3 to)
        {
            Shelter start = At(from);
            Shelter end = At(to);
            if (start == end) return Flat(from, to);

            float inside = 0f;
            if (start != null)
            {
                inside += Flat(from, start.Door);
                from = start.Door;
            }

            if (end != null)
            {
                inside += Flat(to, end.Door);
                to = end.Door;
            }

            return inside + Flat(from, to);
        }

        private static float Flat(Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            offset.y = 0f;
            return offset.magnitude;
        }
    }
}
