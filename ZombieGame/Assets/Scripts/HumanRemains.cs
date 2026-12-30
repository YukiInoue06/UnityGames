using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>倒れた人間の体。ゾンビに吸い取られると、黒ずんでしぼみ、最後は消える。</summary>
    [RequireComponent(typeof(Health))]
    public class HumanRemains : MonoBehaviour
    {
        // 腰がこの高さ (m) より下がったら、倒れ終わったとみなす
        private const float LyingHeight = 0.35f;

        private static readonly List<HumanRemains> all = new List<HumanRemains>();
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color DrainedColor = new Color(0.12f, 0.15f, 0.09f);

        [Tooltip("吸い取った者がもらえる経験値")]
        [SerializeField] private int experience = 10;
        [Tooltip("足元に原点がある体の根元")]
        [SerializeField] private Transform body;
        [SerializeField] private Transform hips;
        [SerializeField] private Transform head;
        [SerializeField] private SkinnedMeshRenderer model;

        private Health health;
        private MaterialPropertyBlock tint;
        private Vector3 fullScale;

        /// <summary>今シーンにいる全員。まだ立っている人間も含むので、IsReadyで見分ける。</summary>
        public static IReadOnlyList<HumanRemains> All => all;

        /// <summary>倒れていて、吸い取れる状態ならtrue。</summary>
        public bool IsReady => health.IsDead && hips.position.y - transform.position.y < LyingHeight;

        /// <summary>物陰に隠れていて、画面に描かれていない間はtrue。</summary>
        public bool IsHidden => health.IsHidden;

        public int Experience => experience;

        /// <summary>吸い取られた割合 (0〜1)。途中でやめても、そこから続けられる。</summary>
        public float Drained { get; private set; }

        /// <summary>体のまん中。倒れるときに動くので、transformの位置とは違う。</summary>
        public Vector3 Center => hips.position;

        private void Awake()
        {
            health = GetComponent<Health>();
            tint = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            all.Add(this);
        }

        private void OnDisable()
        {
            all.Remove(this);
        }

        /// <summary>体のどこかの点。頭から脚までの間でばらつく。</summary>
        public Vector3 RandomPoint()
        {
            Vector3 spine = head.position - hips.position;
            return hips.position + spine * Random.Range(-1f, 1f) + Random.insideUnitSphere * 0.12f;
        }

        public void Drain(float amount)
        {
            if (Drained <= 0f) fullScale = body.localScale;
            Drained = Mathf.Clamp01(Drained + amount);

            // 中身を吸い取られたように、まず平たくなり、最後に小さく縮む
            float flat = Mathf.SmoothStep(1f, 0.1f, Drained);
            float shrink = Mathf.SmoothStep(1f, 0.45f, Mathf.InverseLerp(0.6f, 1f, Drained));
            Vector3 center = hips.position;
            body.localScale = Vector3.Scale(fullScale, new Vector3(shrink, flat, shrink));

            // 足元を中心に縮むと体がずれるので、腰の位置がそのままになるように戻す
            Vector3 shift = center - hips.position;
            shift.y = 0f;
            body.position += shift;

            tint.SetColor(BaseColor, Color.Lerp(Color.white, DrainedColor, Drained * 1.4f));
            model.SetPropertyBlock(tint);
        }

        /// <summary>ほかの端末で吸い取られた分に合わせる。もう進んでいれば、戻さない。</summary>
        public void Follow(float drained)
        {
            if (drained > Drained) Drain(drained - Drained);
        }

        public void Vanish()
        {
            gameObject.SetActive(false);
        }
    }
}
