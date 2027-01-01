using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 町に落ちている物の全部。ゾンビなら、プレイヤーもほかのゾンビも、触れるだけで手に入る。人間は拾わない。
    /// 試合が始まるときに有効になり、決められた場所の中からくじで選んで置く。人間が守っている建物の中には、ほかより多く置く。
    /// オンラインの試合では、どの端末でも同じ所に置く。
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
            [Tooltip("戻る体力か、もらえる経験値の量か、強くなっている秒数")]
            public int amount;
            [Tooltip("1試合に、町のどこかに置く数")]
            public int count;
            [Tooltip("そのほかに、人間が守っている建物の中に置く数")]
            public int guarded;
        }

        [SerializeField] private Stock[] stocks;
        [Tooltip("物の本体と、地面を照らす光")]
        [SerializeField] private Material[] materials;
        [Tooltip("置いてよい場所。この中から、試合のたびに選ぶ")]
        [SerializeField] private Vector3[] places;
        [Tooltip("人間が守っている建物の中の、置いてよい場所。建物ごとに、同じ数ずつ続けて並べる")]
        [SerializeField] private Vector3[] guardedPlaces;
        [Tooltip("人間が守っている建物1つに、置いてよい場所がいくつあるか")]
        [SerializeField] private int placesPerHouse = 4;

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
            Vector3[] anywhere = (Vector3[])places.Clone();
            Shuffle(anywhere, 0, anywhere.Length, random);
            Queue<Vector3> outside = new Queue<Vector3>(anywhere);
            Queue<Vector3> inside = OrderGuarded(random);
            foreach (Stock stock in stocks)
            {
                Put(stock, stock.guarded, inside);
                Put(stock, stock.count, outside);
            }
        }

        private void Put(Stock stock, int count, Queue<Vector3> order)
        {
            for (int i = 0; i < count && order.Count > 0; i++)
                items.Add(Item.Create(stock.kind, stock.amount, stock.mesh, materials, order.Dequeue(), transform));
        }

        // どの建物にも同じ数ずつ行き渡るように、すべての建物を1か所ずつ回ってから、2か所目に移る順に並べる
        private Queue<Vector3> OrderGuarded(System.Random random)
        {
            Vector3[] spots = (Vector3[])guardedPlaces.Clone();
            int[] houses = new int[spots.Length / placesPerHouse];
            for (int i = 0; i < houses.Length; i++)
            {
                houses[i] = i;
                Shuffle(spots, i * placesPerHouse, placesPerHouse, random);
            }

            Queue<Vector3> order = new Queue<Vector3>();
            for (int round = 0; round < placesPerHouse; round++)
            {
                Shuffle(houses, 0, houses.Length, random);
                foreach (int house in houses) order.Enqueue(spots[house * placesPerHouse + round]);
            }

            return order;
        }

        // firstからcount個の順番を、くじで入れ替える
        private static void Shuffle<T>(T[] array, int first, int count, System.Random random)
        {
            for (int i = count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (array[first + i], array[first + other]) = (array[first + other], array[first + i]);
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
