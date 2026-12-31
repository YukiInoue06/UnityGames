using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// ロビーで流れる曲。試合が始まると消え、ロビーに戻ると、また始めから流れる。
    /// 曲は ArtSource/music.py で作る。終わりに残る響きに、次の回の始めを重ねて、切れ目なく繰り返す。
    /// </summary>
    public class LobbyMusic : MonoBehaviour
    {
        private const float FadeInTime = 1.5f;
        private const float FadeOutTime = 1f;

        [SerializeField] private AudioClip clip;
        [Tooltip("次の回を始めるまでの時間 (秒)。ここから後ろは、残っている響き")]
        [SerializeField] private float loopTime;

        private AudioSource playing;
        private AudioSource next;
        private float startTime = float.PositiveInfinity;
        private float level; // 0なら聞こえず、1ならいつもの大きさ
        private bool started;

        private void Awake()
        {
            playing = CreateSource();
            next = CreateSource();
            clip.LoadAudioData(); // 大きいので、使うときだけ読み込む
        }

        /// <summary>delay秒後に流し始める。</summary>
        public void Play(float delay)
        {
            startTime = Time.time + delay;
        }

        /// <summary>だんだん小さくして、止める。</summary>
        public void Stop()
        {
            startTime = float.PositiveInfinity;
            if (!started) Finish();
        }

        private void Update()
        {
            bool wanted = Time.time >= startTime;
            if (!wanted && !started) return;
            if (!started)
            {
                if (clip.loadState != AudioDataLoadState.Loaded) return;
                started = true;
                playing.Play();
            }
            else if (!playing.isPlaying || playing.time >= loopTime)
            {
                (playing, next) = (next, playing);
                playing.Play();
            }

            level = Mathf.MoveTowards(level, wanted ? 1f : 0f, Time.deltaTime / (wanted ? FadeInTime : FadeOutTime));
            playing.volume = next.volume = level * GameOptions.Loudness;
            if (level <= 0f) Finish();
        }

        // 試合の間は使わないので、曲の分のメモリを空ける
        private void Finish()
        {
            started = false;
            playing.Stop();
            next.Stop();
            clip.UnloadAudioData();
            enabled = false;
        }

        private AudioSource CreateSource()
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.volume = 0f;
            return source;
        }
    }
}
