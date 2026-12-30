using UnityEngine;

namespace ZombieGame
{
    /// <summary>ゾンビ1人を、一覧の中のキャラクターにする。体つき、服、強さが、そのキャラクターのものになる。</summary>
    [RequireComponent(typeof(Health), typeof(MeleeAttack))]
    [RequireComponent(typeof(Recovery), typeof(ZombieLevel))]
    public class ZombieBody : MonoBehaviour
    {
        [SerializeField] private CharacterRoster roster;
        [Tooltip("オンなら、遊ぶ人がロビーで選んだキャラクターになる。オフなら、ランダムに決まる")]
        [SerializeField] private bool isChosen;
        [Tooltip("足元に原点がある体の根元")]
        [SerializeField] private Transform body;
        [SerializeField] private SkinnedMeshRenderer model;
        [SerializeField] private float minScale = 1f;
        [SerializeField] private float maxScale = 1f;

        public CharacterRoster Roster => roster;

        /// <summary>今のキャラクターが、一覧の何番目か。</summary>
        public int Index { get; private set; }

        /// <summary>今の服が、そのキャラクターの色違いの何番目か。0は、遊ぶ人の色。</summary>
        public int Outfit { get; private set; }

        public ZombieCharacter Character => roster[Index];

        private void Awake()
        {
            // 足が地面から離れないように、原点が足元にある体の根元ごと拡大縮小する
            body.localScale = Vector3.one * Random.Range(minScale, maxScale);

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
            model.sharedMesh = Character.Mesh;
            model.sharedMaterial = Character.Outfits[outfit];
            GetComponent<Health>().SetMax(Character.Health);
            GetComponent<MeleeAttack>().SetDamage(Character.Attack);
            GetComponent<Recovery>().SetSpeed(Character.Recovery);
            GetComponent<ZombieLevel>().SetSpeed(Character.Speed * 0.01f);
        }
    }
}
