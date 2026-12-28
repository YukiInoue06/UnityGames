using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// タイトル画面。町に立つプレイヤーのゾンビに寄って映し、その横にロゴを出す。
    /// タップするとカメラが引き、そのままゲームが始まる。最初に1度だけ出し、やり直すときは出さない。
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        private const float FadeInTime = 0.8f;
        // 始めてから、カメラが引き終わって動けるようになるまでの時間。押した指が、そのまま最初の攻撃になるのも防ぐ
        private const float BeginTime = 1.2f;
        private const float LogoFadeTime = 0.45f;
        // ブラウザが音を出せるようになるのは、画面に触れた指を離した少し後。その前に鳴らすと、途中で切れる
        private const float SoundDelay = 0.25f;
        // カメラの正面から、ロゴの側へ少しだけ振り向かせる角度 (度)
        private const float PlayerTurn = 15f;

        private static bool isSeen;

        [SerializeField] private PlayerController player;
        [SerializeField] private IsometricCamera view;
        [SerializeField] private GameHud hud;
        [SerializeField] private Texture2D logo;

        private Npc[] npcs;
        private Texture2D shade;
        private float openTime;
        private float beginTime = float.PositiveInfinity;
        private bool pressed;
        private bool sounded;

        // 画面の短い辺を基準にすると、どの画面でも同じ大きさに見える
        private static float Unit => Mathf.Min(Screen.width, Screen.height) * 0.01f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            isSeen = false;
        }

        private void Awake()
        {
            useGUILayout = false; // 描くだけなので、配置の計算は省く
            if (isSeen)
            {
                enabled = false;
                return;
            }

            // 始まるまで、だれも動かない。町の全員が、立ったまま待つ
            npcs = FindObjectsByType<Npc>();
            SetPlaying(false);
            view.Closeness = 1f;
            shade = GuiShape.Create(128, Shade, 1f);
        }

        private void Start()
        {
            openTime = Time.time;
            player.transform.rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y + 180f + PlayerTurn, 0f);
        }

        private void Update()
        {
            TouchControls.Hidden = true;
            if (beginTime > Time.time)
            {
                // 普通のボタンと同じように、指を離した時に始める
                pressed |= GameInput.Confirm;
                if (pressed && (TouchControls.Lifted || !TouchControls.Touched)) beginTime = Time.time;
                return;
            }

            float time = Time.time - beginTime;
            view.Closeness = 1f - Mathf.SmoothStep(0f, 1f, time / BeginTime);
            if (!sounded && time >= SoundDelay)
            {
                sounded = true;
                SoundPlayer.Play(SoundKind.Begin);
            }

            if (time < BeginTime) return;
            isSeen = true;
            SetPlaying(true);
            enabled = false;
        }

        private void SetPlaying(bool playing)
        {
            foreach (Npc npc in npcs) npc.enabled = playing;
            player.enabled = playing;
            hud.enabled = playing;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            float left = 1f - Mathf.Clamp01((Time.time - beginTime) / LogoFadeTime);
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            GUI.color = new Color(0f, 0f, 0f, 0.99f * left);
            GUI.DrawTexture(screen, shade);

            // ロゴは画面の左半分に収め、ノッチを避ける
            Rect safe = Screen.safeArea;
            float edge = Mathf.Max(safe.xMin, Unit * 5f);
            float width = Mathf.Min(Screen.width * 0.56f - edge, Unit * 108f);
            float height = width * logo.height / logo.width;
            Rect place = new Rect(edge, Screen.height * 0.46f - height * 0.5f, width, height);
            GUI.color = new Color(1f, 1f, 1f, left);
            GUI.DrawTexture(place, logo);

            // 押すところを探さなくてよいように、ゆっくり明滅させる
            float glow = 0.72f + 0.28f * Mathf.Cos((Time.time - openTime) * 3f);
            string guide = TouchControls.Visible ? "TAP TO START" : "CLICK OR PRESS ENTER TO START";
            Rect line = new Rect(place.x, place.yMax + Unit * 5f, place.width, Unit * 8f);
            GuiText.Draw(guide, line, TextAnchor.MiddleCenter, Mathf.Min(Unit * 5f, place.width * 0.05f), new Color(1f, 1f, 1f, glow * left));

            float cover = 1f - (Time.time - openTime) / FadeInTime;
            if (cover <= 0f) return;
            GUI.color = new Color(0f, 0f, 0f, cover);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
        }

        // 左ほど濃い影。右のゾンビのまわりだけ、明るく残す。
        // 色は明るさに比例した値で混ざるので、そのままでは影が薄く見える。残す光を2乗して、見た目どおりに暗くする
        private static float Shade(float x, float y)
        {
            Vector2 fromPlayer = new Vector2((x - 0.45f) * 1.15f, y * 0.75f);
            float light = 1f - Mathf.Clamp01(fromPlayer.magnitude - 0.25f);
            return 1f - light * light;
        }
    }
}
