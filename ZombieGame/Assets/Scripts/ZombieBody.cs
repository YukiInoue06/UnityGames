using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// ゾンビ1人を、一覧の中のキャラクターにする。体つき、服、強さ、スキルが、そのキャラクターのものになる。
    /// 決まったレベルになると、体が進化して、見た目が変わる。強さはレベルだけで決まり、進化しても変わらない。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(MeleeAttack))]
    [RequireComponent(typeof(ZombieLevel), typeof(GlowEffect))]
    public class ZombieBody : MonoBehaviour
    {
        // 進化したときに、体が大きくなり終わるまでの時間 (秒)
        private const float GrowTime = 0.7f;

        [SerializeField] private CharacterRoster roster;
        [Tooltip("オンなら、遊ぶ人がロビーで選んだキャラクターになる。オフなら、ランダムに決まる")]
        [SerializeField] private bool isChosen;
        [Tooltip("足元に原点がある体の根元")]
        [SerializeField] private Transform body;
        [SerializeField] private SkinnedMeshRenderer model;
        [SerializeField] private float minScale = 1f;
        [SerializeField] private float maxScale = 1f;

        private ZombieLevel level;
        private float scale = 1f; // 1人ごとの体の大きさ
        private float oldSize = 1f;

        public CharacterRoster Roster => roster;

        /// <summary>今のキャラクターが、一覧の何番目か。</summary>
        public int Index { get; private set; }

        /// <summary>今の服が、そのキャラクターの色違いの何番目か。0は、遊ぶ人の色。</summary>
        public int Outfit { get; private set; }

        /// <summary>進化の段階。0は、まだ進化していない。</summary>
        public int Stage { get; private set; }

        public float LastEvolveTime { get; private set; } = float.NegativeInfinity;

        public ZombieCharacter Character => roster[Index];

        /// <summary>今のキャラクターのスキル。</summary>
        public Skill Skill { get; private set; }

        private void Awake()
        {
            level = GetComponent<ZombieLevel>();
            // 足が地面から離れないように、原点が足元にある体の根元ごと拡大縮小する
            scale = Random.Range(minScale, maxScale);
            body.localScale = Vector3.one * scale;

            if (isChosen)
            {
                // 一覧が前より短くなっていても、保存されていた番号で困らないようにする
                Become(Mathf.Clamp(GameOptions.Character, 0, roster.Count - 1), 0);
                return;
            }

            // 同じキャラクターを選んだプレイヤーと見分けられるように、プレイヤーの色は使わない
            int index = Random.Range(0, roster.Count);
            Become(index, Random.Range(1, roster[index].Outfits.Length));
        }

        /// <summary>一覧のindex番目のキャラクターになる。体力は満タンになるので、試合の前だけに使う。</summary>
        public void Become(int index, int outfit)
        {
            Index = index;
            Outfit = outfit;
            Dress();
            GetComponent<Health>().SetMax(Character.Health);
            GetComponent<MeleeAttack>().SetDamage(Character.Attack);
            level.SetSpeed(Character.Speed * 0.01f);
            foreach (Skill skill in GetComponents<Skill>())
            {
                bool chosen = skill.Kind == Character.Skill;
                skill.Equip(chosen);
                if (chosen) Skill = skill;
            }
        }

        private void Update()
        {
            int stage = roster.StageAt(level.Level);
            if (stage != Stage) Evolve(stage);

            float t = (Time.time - LastEvolveTime) / GrowTime;
            if (t < 1.2f) body.localScale = Vector3.one * (scale * Mathf.LerpUnclamped(oldSize, roster.SizeAt(Stage), Swell(t)));
        }

        private void Evolve(int stage)
        {
            oldSize = roster.SizeAt(Stage);
            Stage = stage;
            LastEvolveTime = Time.time;
            Dress();
            // 隠れている者の居場所が、光で分からないようにする
            if (!GetComponent<Health>().IsHidden) GetComponent<GlowEffect>().Evolve(transform);
        }

        private void Dress()
        {
            model.sharedMesh = Character.MeshAt(Stage);
            Material outfit = Character.Outfits[Outfit];
            model.sharedMaterials = Stage == 0 ? new[] { outfit } : new[] { outfit, roster.Growth };
        }

        // 0から1へ進む。途中で1を少し越えてから戻る
        private static float Swell(float t)
        {
            float rest = 1f - Mathf.Clamp01(t);
            return 1f - rest * rest * (1f - 2.7f * (1f - rest));
        }
    }
}
