using UnityEngine;

namespace ZombieGame
{
    /// <summary>落ちている物の種類。Tonicは体力が戻る緑のビン、Brainは経験値になる脳みそ。</summary>
    public enum ItemKind { Tonic, Brain }

    /// <summary>
    /// 町に落ちている物の1つ。ゾンビが触れると手に入り、消える。
    /// いつ、だれが手に入れるかは、ItemFieldが決める。
    /// </summary>
    public class Item : MonoBehaviour
    {
        // 手に入れた音が聞こえる距離 (m)。画面に見えている者だけ
        private const float SoundRange = 9f;
        // ほかのゾンビが手に入れたときは、自分と聞き分けられるように、低く鳴らす
        private const float RivalPitch = 0.8f;

        private ItemKind kind;
        private int amount;

        /// <summary>戻る体力か、もらえる経験値の量。</summary>
        public int Amount => amount;

        public ItemKind Kind => kind;

        /// <summary>もう、だれかが手に入れた。</summary>
        public bool IsTaken { get; private set; }

        public Vector3 Position { get; private set; }

        // WebGLでは標準のフォントに日本語が入っていないため、英語で表示する
        public string Label => kind == ItemKind.Tonic ? $"+{amount} HP" : $"+{amount} EXP";

        /// <summary>positionに1つ置く。materialsは、物の本体と、地面を照らす光。</summary>
        public static Item Create(ItemKind kind, int amount, Mesh mesh, Material[] materials, Vector3 position, Transform parent)
        {
            GameObject thing = new GameObject(kind.ToString());
            thing.transform.SetParent(parent, false);
            thing.transform.position = position;
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            thing.AddComponent<MeshRenderer>().sharedMaterials = materials;
            Item item = thing.AddComponent<Item>();
            item.kind = kind;
            item.amount = amount;
            item.Position = position;
            return item;
        }

        /// <summary>zombieの役に立つか。体力が減っていなければビンは残り、最大レベルなら脳みそは残る。</summary>
        public bool IsUseful(Health zombie)
        {
            return kind == ItemKind.Tonic ? zombie.Missing > 0 : !zombie.GetComponent<ZombieLevel>().IsMax;
        }

        /// <summary>takerのものになって、消える。</summary>
        public void Give(Health taker)
        {
            IsTaken = true;
            gameObject.SetActive(false);
            if (!taker.IsHidden)
            {
                bool isPlayer = !taker.TryGetComponent(out NoiseMaker _);
                taker.GetComponent<GlowEffect>().Collect(taker.transform, Position, kind == ItemKind.Tonic);
                SoundPlayer.Play(kind == ItemKind.Tonic ? SoundKind.Drink : SoundKind.Devour, Position, SoundRange, 1f,
                    (isPlayer ? 1f : RivalPitch) * Random.Range(0.97f, 1.03f));
            }

            if (kind == ItemKind.Tonic) taker.Heal(amount);
            else if (OnlineMatch.IsReferee) taker.GetComponent<ZombieLevel>().Gain(amount);
        }
    }
}
