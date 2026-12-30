using UnityEngine;

namespace ZombieGame
{
    /// <summary>遊ぶ人が選んだものと、変えた設定。変えるとすぐに保存され、次に開いたときも残っている。</summary>
    public static class GameOptions
    {
        public const int MaxVolume = 10;

        private const string VolumeKey = "Volume";

        private const string CharacterKey = "Character";

        private static int? volume;
        private static int? character;

        /// <summary>音量 (0〜MaxVolume)。</summary>
        public static int Volume
        {
            get => volume ??= Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, MaxVolume), 0, MaxVolume);
            set
            {
                volume = Mathf.Clamp(value, 0, MaxVolume);
                PlayerPrefs.SetInt(VolumeKey, volume.Value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>選んだキャラクターが、一覧の何番目か。</summary>
        public static int Character
        {
            get => character ??= PlayerPrefs.GetInt(CharacterKey, 0);
            set
            {
                character = value;
                PlayerPrefs.SetInt(CharacterKey, value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>音に掛ける大きさ (0〜1)。耳には控えめに聞こえるので、2乗して、目盛りの見た目に近づける。</summary>
        public static float Loudness
        {
            get
            {
                float ratio = (float)Volume / MaxVolume;
                return ratio * ratio;
            }
        }
    }
}
