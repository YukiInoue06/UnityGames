using UnityEngine;

namespace ZombieGame
{
    /// <summary>しばらく攻撃を受けなければ、体力が少しずつ戻る。ガスの中では戻らない。プレイヤーもほかのゾンビも、同じように回復する。</summary>
    [RequireComponent(typeof(Health))]
    public class Recovery : MonoBehaviour
    {
        [Tooltip("最後に攻撃を受けてから、体力が戻り始めるまでの時間 (秒)")]
        [SerializeField] private float delay = 4f;
        [Tooltip("1秒に戻る体力。生き残った相手が弱りきったままだと、最後の戦いがあっけない")]
        [SerializeField] private float speed = 5f;

        private Health health;
        private float healed; // まだ体力に足していない、1に満たない分

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        /// <summary>1秒に戻る体力を決める。</summary>
        public void SetSpeed(float amount)
        {
            speed = amount;
        }

        private void Update()
        {
            if (!OnlineMatch.IsReferee || Time.time - health.LastHitTime < delay || GasZone.IsGas(transform.position)) return;
            healed += speed * Time.deltaTime;
            int whole = Mathf.FloorToInt(healed);
            healed -= whole;
            health.Heal(whole);
        }
    }
}
