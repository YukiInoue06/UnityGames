using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 銃と近接武器の持ち替え。使わない方は、背中に掛けておく。
    /// いつ持ち替えるかは、持ち主が決める。持ち替えている間は、どちらも使えない。
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class WeaponSwitch : MonoBehaviour
    {
        // 持ち替える動きの、この割合の所で、手の中の物が入れ替わる
        private const float SwapAt = 0.5f;

        [Tooltip("持ち替えるのにかかる時間 (秒)")]
        [SerializeField] private float duration = 0.45f;
        [SerializeField] private GameObject gunInHands;
        [SerializeField] private GameObject gunOnBack;
        [SerializeField] private GameObject bladeInHands;
        [SerializeField] private GameObject bladeOnBack;

        private Health health;

        /// <summary>近接武器を持っているか、持とうとしている。</summary>
        public bool IsMelee { get; private set; }

        /// <summary>最後に持ち替え始めた時刻。まだ持ち替えていなければマイナスの無限大。</summary>
        public float StartTime { get; private set; } = float.NegativeInfinity;

        /// <summary>持ち替えている途中はtrue。</summary>
        public bool IsActive => Time.time - StartTime < duration;

        /// <summary>動きの進み具合。0で銃、1で近接武器を構えている。</summary>
        public float Progress
        {
            get
            {
                float done = Mathf.Clamp01((Time.time - StartTime) / duration);
                return IsMelee ? done : 1f - done;
            }
        }

        /// <summary>今、手の中にあるのが近接武器。</summary>
        public bool HasBlade => bladeInHands.activeSelf;

        /// <summary>今、手に持っている物。</summary>
        public Transform Held => (HasBlade ? bladeInHands : gunInHands).transform;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        /// <summary>meleeなら近接武器に、そうでなければ銃に持ち替え始める。もう持っていれば、何もしない。</summary>
        public void Hold(bool melee)
        {
            if (IsMelee == melee) return;
            IsMelee = melee;
            StartTime = Time.time;
        }

        private void Update()
        {
            if (health.IsDead) return; // 倒れたら、手に持っている物を落とす。それからは入れ替えない
            bool blade = Progress >= SwapAt;
            if (blade == HasBlade) return;
            gunInHands.SetActive(!blade);
            gunOnBack.SetActive(blade);
            bladeInHands.SetActive(blade);
            bladeOnBack.SetActive(!blade);
        }
    }
}
