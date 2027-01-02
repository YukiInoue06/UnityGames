using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ZombieGame
{
    /// <summary>効果音の種類。名前は ArtSource/sounds.py と同じにする。</summary>
    public enum SoundKind
    {
        StepGrass, StepHard, StepWood,
        ClawSwing, BatSwing, PunchSwing,
        ClawHit, BatHit, PunchHit,
        LeapJump, LeapLand,
        GunReady, GunShot, GunReload,
        ZombieAttack, ZombieLeap, ZombieHurt, ZombieDeath, ZombieMoan,
        ManHurt, ManDeath, WomanHurt, WomanDeath,
        BodyFall, BatDrop, GunDrop,
        Absorb, AbsorbDone, LevelUp, Win, GameOver,
        Begin,
        ZombieGargle, SpitShot, SpitHit,
        GasAlarm,
        Drink, Devour, Inject, Shield,
        ZombieRage, AxeHit, PistolShot, CardThrow, CardHit, ZombieScream
    }

    /// <summary>
    /// 効果音を鳴らす。カメラに付ける。聞く位置はカメラではなくプレイヤーで、遠い音ほど小さく、
    /// 画面の左右にある音は、その側から聞こえる。
    /// </summary>
    public class SoundPlayer : MonoBehaviour
    {
        // 同時に鳴らせる数。足りないときは、いちばん小さい音を止めて使う
        private const int VoiceCount = 24;
        // これより小さい音は、どうせ聞こえないので鳴らさない
        private const float Faintest = 0.0035f;
        // 同じ音がほとんど同時 (秒) に重なると、不自然に大きく聞こえるので、1つだけ鳴らす
        private const float SameTime = 0.04f;
        // 大きいほど、すぐ近くの音は左右に寄らず、まん中から聞こえる (m)
        private const float NearDistance = 3f;
        // 左右に寄せる強さの上限。1にすると、反対側の耳からは何も聞こえなくなる
        private const float MaxSide = 0.8f;
        private const float AbsorbFade = 0.15f;

        [Serializable]
        private struct Sound
        {
            public SoundKind kind;
            [Tooltip("鳴らすたびに、この中から1つを選ぶ")]
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
        }

        private class Voice
        {
            public AudioSource Source;
            public float Volume;
            public float EndTime = float.NegativeInfinity;
        }

        private static SoundPlayer current;

        [Tooltip("聞く位置")]
        [SerializeField] private Transform listener;
        [SerializeField] private Sound[] sounds;

        [Header("地面の種類 (xはX、yはZ)。どちらでもなければ草")]
        [SerializeField] private Rect[] hardGrounds;
        [SerializeField] private Rect[] woodFloors;

        private readonly Voice[] voices = new Voice[VoiceCount];
        private Sound[] table; // SoundKindの順
        private int[] lastClips;
        private float[] lastTimes;
        private float[] lastVolumes;
        private AudioSource absorb;
        private float absorbUntil = float.NegativeInfinity;
        private float absorbLoudness;

        private void Awake()
        {
            int kinds = Enum.GetValues(typeof(SoundKind)).Length;
            table = new Sound[kinds];
            foreach (Sound sound in sounds) table[(int)sound.kind] = sound;
            lastClips = new int[kinds];
            lastVolumes = new float[kinds];
            lastTimes = new float[kinds];
            for (int i = 0; i < kinds; i++) lastTimes[i] = float.NegativeInfinity;

            for (int i = 0; i < VoiceCount; i++) voices[i] = new Voice { Source = CreateSource() };
            absorb = CreateSource();
            absorb.clip = table[(int)SoundKind.Absorb].clips[0];
            absorb.volume = 0f;
            absorb.loop = true;
        }

        private void OnEnable()
        {
            current = this;
        }

        private void OnDisable()
        {
            if (current == this) current = null;
        }

        private void Update()
        {
            bool stopped = Time.timeScale == 0f; // 試合中のメニューで、時間が止まっている
            float wanted = !stopped && Time.time < absorbUntil ? table[(int)SoundKind.Absorb].volume * absorbLoudness : 0f;
            if (wanted > 0f && !absorb.isPlaying) absorb.Play();
            absorb.volume = Mathf.MoveTowards(absorb.volume, wanted * GameOptions.Loudness, Time.unscaledDeltaTime / AbsorbFade);
            if (absorb.volume <= 0f && absorb.isPlaying) absorb.Stop();
            absorbLoudness = 0f; // 次のコマまでに吸っている者の中で、いちばん大きく聞こえるものを使う
        }

        /// <summary>音を聞く者を変える。</summary>
        public static void Watch(Transform someone)
        {
            if (current != null) current.listener = someone;
        }

        /// <summary>positionで鳴った音を鳴らす。range (m) より遠ければ聞こえない。</summary>
        public static void Play(SoundKind kind, Vector3 position, float range, float volume = 1f, float pitch = 1f)
        {
            if (current == null) return;
            current.Play(kind, current.OffsetTo(position), volume * current.LoudnessAt(position, range), pitch);
        }

        /// <summary>プレイヤー自身が立てた音や、合図の音を鳴らす。</summary>
        public static void Play(SoundKind kind, float volume = 1f, float pitch = 1f)
        {
            if (current != null) current.Play(kind, Vector3.zero, volume, pitch);
        }

        /// <summary>positionで吸い取っている間は毎フレーム呼ぶ。呼ばなくなると、すぐに消える。</summary>
        public static void KeepAbsorbing(Vector3 position, float range)
        {
            if (current == null) return;
            float loudness = current.LoudnessAt(position, range);
            if (loudness <= current.absorbLoudness) return;
            current.absorbLoudness = loudness;
            current.absorbUntil = Time.time + 0.1f;
            Place(current.absorb, current.SideOf(current.OffsetTo(position)));
        }

        private Vector3 OffsetTo(Vector3 position)
        {
            Vector3 offset = position - listener.position;
            offset.y = 0f;
            return offset;
        }

        // 遠いほど小さい。range (m) より遠ければ0
        private float LoudnessAt(Vector3 position, float range)
        {
            return Mathf.Pow(Mathf.Clamp01(1f - OffsetTo(position).magnitude / range), 1.5f);
        }

        // カメラから見た左右だけを使う。遠さは、音の大きさで表す
        private float SideOf(Vector3 offset)
        {
            float side = transform.InverseTransformDirection(offset).x / (offset.magnitude + NearDistance);
            return Mathf.Clamp(side, -MaxSide, MaxSide);
        }

        private static void Place(AudioSource source, float side)
        {
            source.transform.localPosition = new Vector3(side, 0f, Mathf.Sqrt(1f - side * side));
        }

        /// <summary>positionの地面を踏んだときの足音。</summary>
        public static SoundKind StepAt(Vector3 position)
        {
            Vector2 point = new Vector2(position.x, position.z);
            if (current == null) return SoundKind.StepGrass;
            if (Contains(current.woodFloors, point)) return SoundKind.StepWood;
            return Contains(current.hardGrounds, point) ? SoundKind.StepHard : SoundKind.StepGrass;
        }

        private static bool Contains(Rect[] areas, Vector2 point)
        {
            foreach (Rect area in areas)
            {
                if (area.Contains(point)) return true;
            }

            return false;
        }

        private void Play(SoundKind kind, Vector3 offset, float volume, float pitch)
        {
            int index = (int)kind;
            Sound sound = table[index];
            volume *= sound.volume;
            if (volume < Faintest || GameOptions.Volume == 0) return;
            if (Time.time - lastTimes[index] < SameTime && volume <= lastVolumes[index]) return;
            Voice voice = FindVoice(volume);
            if (voice == null) return;

            lastTimes[index] = Time.time;
            lastVolumes[index] = volume;
            // 同じ録音が2回続くと機械のように聞こえるので、必ず別のものにする
            if (sound.clips.Length > 1)
                lastClips[index] = (lastClips[index] + Random.Range(1, sound.clips.Length)) % sound.clips.Length;
            AudioClip clip = sound.clips[lastClips[index]];

            AudioSource source = voice.Source;
            Place(source, SideOf(offset));
            source.clip = clip;
            source.volume = volume * GameOptions.Loudness;
            source.pitch = pitch;
            source.Play();
            voice.Volume = volume;
            voice.EndTime = Time.time + clip.length / pitch;
        }

        // 空いているもの。なければ、これから鳴らす音より小さい中で、いちばん小さいもの
        private Voice FindVoice(float volume)
        {
            Voice quietest = null;
            foreach (Voice voice in voices)
            {
                if (Time.time >= voice.EndTime) return voice;
                if (voice.Volume < volume && (quietest == null || voice.Volume < quietest.Volume)) quietest = voice;
            }

            return quietest;
        }

        private AudioSource CreateSource()
        {
            GameObject child = new GameObject("Voice");
            child.transform.SetParent(transform, false);
            child.transform.localPosition = Vector3.forward;
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            // ブラウザでは、左右に寄せるのに3Dの位置を使うしかない。距離による変化はここで計算するので、Unityには何もさせない
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 100f;
            source.maxDistance = 200f;
            return source;
        }
    }
}
