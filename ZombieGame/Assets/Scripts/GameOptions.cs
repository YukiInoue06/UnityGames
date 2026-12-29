using UnityEngine;

namespace ZombieGame
{
    /// <summary>遊ぶ人が変えられる設定。変えるとすぐに保存され、次に開いたときも残っている。</summary>
    public static class GameOptions
    {
        public const int MaxVolume = 10;

        private const string VolumeKey = "Volume";

        private static int? volume;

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
