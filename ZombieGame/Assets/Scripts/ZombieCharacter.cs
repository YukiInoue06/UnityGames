using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>ロビーで選べるキャラクター1人の、名前、見た目、体の強さ。</summary>
    [Serializable]
    public class ZombieCharacter
    {
        [Tooltip("画面に出す名前")]
        [SerializeField] private string name;
        [SerializeField] private string japaneseName;

        [Header("見た目")]
        [Tooltip("体の形。骨の並びはすべての体で同じにしておく")]
        [SerializeField] private Mesh mesh;
        [Tooltip("レベルが上がって進化した体。段階の順に並べる。生えた骨や爪は、2つ目の材質で描く")]
        [SerializeField] private Mesh[] evolved;
        [SerializeField] private bool isWoman;
        [Tooltip("服と髪の色違い。最初の1つは遊ぶ人が使い、残りはほかのゾンビが使う")]
        [SerializeField] private Material[] outfits;

        [Tooltip("このキャラクターだけが使えるスキル")]
        [SerializeField] private SkillKind skill;

        [Header("レベル1での強さ")]
        [SerializeField] private int health = 150;
        [SerializeField] private int attack = 34;
        [Tooltip("歩きと走りの速さ (%)")]
        [SerializeField] private int speed = 100;

        public string Name => GameOptions.Language == Language.Japanese ? japaneseName : name;
        public bool IsWoman => isWoman;
        public Material[] Outfits => outfits;
        public SkillKind Skill => skill;
        public int Health => health;
        public int Attack => attack;
        public int Speed => speed;

        /// <summary>進化の段階ごとの体。0は、進化する前。</summary>
        public Mesh MeshAt(int stage) => stage == 0 ? mesh : evolved[stage - 1];

        /// <summary>声の高さに掛ける値。</summary>
        public float VoicePitch => isWoman ? 1.18f : 1f;
    }
}
