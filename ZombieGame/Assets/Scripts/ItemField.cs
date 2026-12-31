using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 町に落ちている物の全部。ゾンビなら、プレイヤーもほかのゾンビも、触れるだけで手に入る。人間は拾わない。
    /// 試合が始まるときに有効になり、決められた場所の中からくじで選んで置く。オンラインの試合では、どの端末でも同じ所に置く。
    /// </summary>
    public class ItemField : MonoBehaviour
    {
        // 体のまん中が、これより近づくと手に入る (m)
        private const float TouchDistance = 0.9f;
        // 壁の向こうの物に手が届かないように、この高さで壁を調べる (m)
        private const float ReachHeight = 1.1f;

        [Serializable]
        private struct Stock
        {
            public ItemKind kind;
            public Mesh mesh;
            [Tooltip("戻る体力か、もらえる経験値の量")]
            public int amount;
            [Tooltip("1試合に置く数")]
            public int count;
        }

        [SerializeField] private Stock[] stocks;
        [Tooltip("物の本体と、地面を照らす光")]
        [SerializeField] private Material[] materials;
        [Tooltip("置いてよい場所。この中から、試合のたびに選ぶ")]
        [SerializeField] private Vector3[] places;

        private readonly List<Item> items = new List<Item>();

        /// <summary>今の試合に落ちている物。試合が始まる前と、何も置いていないシーンではnull。</summary>
        public static ItemField Current { get; private set; }

        /// <summary>置いた物の全部。もう手に入れられた物も含む。どの端末でも、同じ順に並ぶ。</summary>
        public IReadOnlyList<Item> All => items;

        private void OnEnable()
        {
            Current = this;
            OnlineMatch match = OnlineMatch.Current;
            Place(new System.Random(match != null ? match.ItemSeed : UnityEngine.Random.Range(0, ushort.MaxValue)));
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
        }

        private void Place(System.Random random)
        {
            List<Vector3> rest = new List<Vector3>(places);
            foreach (Stock stock in stocks)
            {
                for (int i = 0; i < stock.count && rest.Count > 0; i++)
                {
                    int chosen = random.Next(rest.Count);
                    items.Add(Item.Create(stock.kind, stock.amount, stock.mesh, materials, rest[chosen], transform));
                    rest.RemoveAt(chosen);
                }
            }
        }

        private void Update()
        {
            for (int i = 0; i < Health.All.Count; i++)
            {
                if (CanTake(Health.All[i])) TakeNear(Health.All[i]);
            }
        }

        // オンラインの試合では、触れたかどうかは、その者を動かしている端末で決める
        private static bool CanTake(Health someone)
        {
            return someone.Team == Team.Zombie && !someone.IsDead && !(someone.TryGetComponent(out OnlineBody body) && body.IsRemote);
        }

        private void TakeNear(Health zombie)
        {
            Vector3 here = zombie.transform.position;
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                Vector3 offset = item.Position - here;
                offset.y = 0f;
                if (offset.sqrMagnitude > TouchDistance * TouchDistance || item.IsTaken || !item.IsUseful(zombie)) continue;
                if (CanReach(here, item.Position)) Take(i, zombie);
            }
        }

        /// <summary>takerが、index番目の物を手に入れる。同時に触れた者がいれば、先に決まった方のものになる。</summary>
        public void Take(int index, Health taker)
        {
            if (items[index].IsTaken || taker.IsDead) return;
            items[index].Give(taker);
            if (OnlineMatch.Current != null) OnlineMatch.Current.TellTaken(index, taker);
        }

        private static bool CanReach(Vector3 from, Vector3 to)
        {
            from.y += ReachHeight;
            to.y = from.y;
            return !Physics.Linecast(from, to);
        }
    }
}
