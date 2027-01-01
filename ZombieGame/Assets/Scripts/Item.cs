using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 落ちている物の種類。Tonicは体力が戻る緑のビン、Brainは経験値になる脳みそ。
    /// Syringeはしばらく攻撃力が上がる注射器、Shieldはしばらく防御力が上がる盾。
    /// </summary>
    public enum ItemKind { Tonic, Brain, Syringe, Shield }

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

        /// <summary>戻る体力か、もらえる経験値の量か、強くなっている秒数。</summary>
        public int Amount => amount;

        public ItemKind Kind => kind;

        /// <summary>もう、だれかが手に入れた。</summary>
        public bool IsTaken { get; private set; }

        public Vector3 Position { get; private set; }

        /// <summary>画面に出す、手に入る物の説明。</summary>
        public string Label => kind switch
        {
            ItemKind.Tonic => Words.GainHealth.With(amount),
            ItemKind.Brain => Words.GainExperience.With(amount),
            _ => Words.ForSeconds.With(NameOf(kind), amount)
        };

        /// <summary>しばらく強くなる物の、効き目の呼び名。</summary>
        public static Phrase NameOf(ItemKind kind)
        {
            return kind == ItemKind.Syringe ? Words.AttackUp : Words.DefenseUp;
        }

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
            return kind switch
            {
                ItemKind.Tonic => zombie.Missing > 0,
                ItemKind.Brain => !zombie.GetComponent<ZombieLevel>().IsMax,
                _ => true
            };
        }

        /// <summary>takerのものになって、消える。</summary>
        public void Give(Health taker)
        {
            IsTaken = true;
            gameObject.SetActive(false);
            if (!taker.IsHidden)
            {
                bool isPlayer = !taker.TryGetComponent(out NoiseMaker _);
                taker.GetComponent<GlowEffect>().Collect(taker.transform, Position, kind);
                SoundPlayer.Play(Sound, Position, SoundRange, 1f,
                    (isPlayer ? 1f : RivalPitch) * Random.Range(0.97f, 1.03f));
            }

            if (kind == ItemKind.Tonic) taker.Heal(amount);
            else if (kind != ItemKind.Brain) taker.GetComponent<PowerUp>().Begin(kind, amount);
            else if (OnlineMatch.IsReferee) taker.GetComponent<ZombieLevel>().Gain(amount);
        }

        private SoundKind Sound => kind switch
        {
            ItemKind.Tonic => SoundKind.Drink,
            ItemKind.Brain => SoundKind.Devour,
            ItemKind.Syringe => SoundKind.Inject,
            _ => SoundKind.Shield
        };
    }
}
