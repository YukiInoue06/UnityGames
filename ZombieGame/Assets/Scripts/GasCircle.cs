using UnityEngine;

namespace ZombieGame
{
    /// <summary>ガスのない、丸い範囲。高さは考えない。</summary>
    public readonly struct GasCircle
    {
        public GasCircle(Vector3 center, float radius)
        {
            Center = center;
            Radius = radius;
        }

        public Vector3 Center { get; }
        public float Radius { get; }

        /// <summary>縁から内側へ、どれだけ入っているか (m)。外ならマイナス。</summary>
        public float DepthAt(Vector3 position)
        {
            Vector3 offset = position - Center;
            offset.y = 0f;
            return Radius - offset.magnitude;
        }

        public static GasCircle Lerp(GasCircle from, GasCircle to, float t)
        {
            return new GasCircle(Vector3.Lerp(from.Center, to.Center, t), Mathf.Lerp(from.Radius, to.Radius, t));
        }
    }
}
