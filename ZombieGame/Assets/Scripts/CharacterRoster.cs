using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 選べるキャラクターの一覧。プレイヤーも、ほかのゾンビも、同じ一覧を使う。
    /// だから、同じキャラクターなら、だれが動かしても強さは同じになる。
    /// </summary>
    public class CharacterRoster : ScriptableObject
    {
        [SerializeField] private ZombieCharacter[] characters;

        [Header("進化")]
        [Tooltip("見た目が変わるレベル。小さい順に並べる")]
        [SerializeField] private int[] evolveLevels = { 3, 6 };
        [Tooltip("そのときの体の大きさ。進化する前を1とする")]
        [SerializeField] private float[] evolveSizes = { 1.08f, 1.2f };
        [Tooltip("進化した体に生える、骨や爪の材質")]
        [SerializeField] private Material growth;

        public int Count => characters.Length;

        public Material Growth => growth;

        public ZombieCharacter this[int index] => characters[index];

        /// <summary>そのレベルでの、進化の段階。0は、まだ進化していない。</summary>
        public int StageAt(int level)
        {
            int stage = 0;
            while (stage < evolveLevels.Length && level >= evolveLevels[stage]) stage++;
            return stage;
        }

        public float SizeAt(int stage) => stage == 0 ? 1f : evolveSizes[stage - 1];
    }
}
