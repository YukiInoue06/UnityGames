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

        public int Count => characters.Length;

        public ZombieCharacter this[int index] => characters[index];
    }
}
