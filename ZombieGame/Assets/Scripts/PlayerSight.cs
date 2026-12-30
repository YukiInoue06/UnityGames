using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// プレイヤーから見えない所の地面を黒くし、そこに隠れている者を画面に描かないようにする。
    /// どこが見えるかはSightMapが調べ、黒く塗るのは町のシェーダー (Sight.hlsl) がする。
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerSight : MonoBehaviour
    {
        // 体のまん中から肩までの幅 (m)。角から肩だけ出ていても、見えることにする
        private const float ShoulderWidth = 0.3f;
        // 物の端を通るときにちらつかないように、隠れてからもこの間 (秒) は描いておく
        private const float KeepTime = 0.2f;

        private static readonly int ReachId = Shader.PropertyToID("_SightReach");
        private static readonly int EyeId = Shader.PropertyToID("_SightEye");

        private class Other
        {
            public Health Health;
            public Renderer[] Parts; // 体と、手に持っている物や背負っている物
            public float LastSeenTime = float.NegativeInfinity;
        }

        private static PlayerSight current;

        [Tooltip("視界をさえぎる物が入っている所。動く物は入れない")]
        [SerializeField] private Transform town;

        private readonly List<Other> others = new List<Other>();
        private Health self; // 今、この者の目で見ている
        private SightMap map;
        private Texture2D reach; // 地図をシェーダーに渡す、横長の画像

        /// <summary>見えない所の地面の暗さ。1なら真っ黒、0なら暗くしない。</summary>
        public float Darkness { get; set; } = 1f;

        /// <summary>プレイヤーから見える所かどうか。飛んでいる弾のように、体のない物に使う。</summary>
        public static bool CanSee(Vector3 point)
        {
            return current == null || current.map.CanSee(point);
        }

        private void Awake()
        {
            current = this;
            self = GetComponent<Health>();
            map = new SightMap(town.GetComponentsInChildren<BoxCollider>());
            map.Look(transform.position);
            reach = new Texture2D(SightMap.Directions, 1, TextureFormat.RFloat, false, true)
            {
                filterMode = FilterMode.Point
            };
        }

        private void Start()
        {
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health health = Health.All[i];
                others.Add(new Other { Health = health, Parts = health.GetComponentsInChildren<Renderer>(true) });
            }
        }

        /// <summary>プレイヤーが倒れた後に、ほかの者の目で見る。</summary>
        public void Watch(Health someone)
        {
            self = someone;
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector(EyeId, Vector4.zero); // 暗くするのをやめる
        }

        private void OnDestroy()
        {
            Destroy(reach);
        }

        // 全員が動き終わった後の位置で調べる
        private void LateUpdate()
        {
            Vector3 eye = self.transform.position;
            map.Look(eye);
            foreach (Other other in others)
            {
                if (other.Health.isActiveAndEnabled) Look(other);
            }

            reach.SetPixelData(map.Reach, 0);
            reach.Apply(false);
            Shader.SetGlobalTexture(ReachId, reach);
            Shader.SetGlobalVector(EyeId, new Vector4(eye.x, eye.z, Darkness, SightMap.Directions));
        }

        private void Look(Other other)
        {
            if (other.Health == self || CanSee(other.Health)) other.LastSeenTime = Time.time;
            bool hidden = Time.time - other.LastSeenTime > KeepTime;
            if (hidden == other.Health.IsHidden) return;

            other.Health.IsHidden = hidden;
            foreach (Renderer part in other.Parts) part.enabled = !hidden;
        }

        // 体のまん中か、どちらかの肩が見えればよい
        private bool CanSee(Health other)
        {
            Vector3 middle = other.transform.position;
            Vector3 side = Vector3.Cross(Vector3.up, self.OffsetTo(other).normalized) * ShoulderWidth;
            return map.CanSee(middle) || map.CanSee(middle + side) || map.CanSee(middle - side);
        }
    }
}
