using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 試合の前の画面。町に立つプレイヤーのゾンビに寄って映し、その横にロゴとメニューを出す。
    /// ロビーでキャラクターを選ぶと、映っているゾンビがすぐに変わる。
    /// 起動して最初の1度だけはタイトルから始まり、画面に触れるとロビーになる。試合が終わると、ロビーに戻ってくる。
    /// START GAMEを選ぶとカメラが引き、そのまま試合が始まる。
    /// </summary>
    public class LobbyScreen : MonoBehaviour
    {
        private enum Page { Title, Lobby, Options }

        private const float FadeInTime = 0.8f;
        // ページが切り替わる時間。この間は押せないので、続けてタップしても、次のページのボタンを押してしまわない
        private const float PageTime = 0.35f;
        // 始めてから、カメラが引き終わって動けるようになるまでの時間。押した指が、そのまま最初の攻撃になるのも防ぐ
        private const float BeginTime = 1.2f;
        private const float LeaveTime = 0.45f;
        // ブラウザが音を出せるようになるのは、画面に触れた指を離した少し後。その前に鳴らすと、途中で切れる
        private const float SoundDelay = 0.25f;
        // カメラの正面から、ロゴの側へ少しだけ振り向かせる角度 (度)
        private const float PlayerTurn = 15f;
        // メニューの幅。画面の短い辺の何%か
        private const float MenuWidth = 62f;
        private const float LogoWidth = 44f;

        // ロゴの血の赤に合わせる。色は明るさに比例した値で扱われるので、見た目よりずっと小さい値にする
        private static readonly Color StartColor = new Color(0.36f, 0.008f, 0.005f);

        private static bool isTitleSeen;

        [SerializeField] private PlayerController player;
        [SerializeField] private IsometricCamera view;
        [SerializeField] private GameHud hud;
        [SerializeField] private Texture2D logo;

        private Npc[] npcs;
        private ZombieBody hero;
        private PlayerSight sight;
        private Texture2D shade;
        private LobbyPicker character;
        private LobbyButton start;
        private LobbyButton options;
        private LobbyGauge volume;
        private LobbyButton back;
        private LobbyMenu lobbyMenu;
        private LobbyMenu optionsMenu;

        private Page page;
        private float openTime;
        private float pageTime;
        private float lobbyTime = float.PositiveInfinity; // タイトルからロビーに移った時刻
        private float beginTime = float.PositiveInfinity;
        private bool pressed;
        private bool sounded;

        // 画面の短い辺を基準にすると、どの画面でも同じ大きさに見える
        private static float Unit => Mathf.Min(Screen.width, Screen.height) * 0.01f;

        // ノッチを避けた、左の端
        private static float Left => Mathf.Max(Screen.safeArea.xMin, Unit * 5f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            isTitleSeen = false;
        }

        private void Awake()
        {
            useGUILayout = false; // 描くだけなので、配置の計算は省く

            // 始まるまで、だれも動かない。町の全員が、立ったまま待つ
            npcs = FindObjectsByType<Npc>();
            sight = player.GetComponent<PlayerSight>();
            hero = player.GetComponent<ZombieBody>();
            SetPlaying(false);
            ComeClose(1f);
            shade = GuiShape.Create(128, Shade, 1f);

            const float startAspect = MenuWidth / 13f;
            const float plainAspect = MenuWidth / 11f;
            Texture2D startSlab = GuiShape.Create(620, 130, (x, y) => LobbyButton.SlabShape(x, y, startAspect), 0.03f);
            Texture2D plainSlab = GuiShape.Create(620, 110, (x, y) => LobbyButton.SlabShape(x, y, plainAspect), 0.03f);
            character = new LobbyPicker(hero.Roster, plainSlab, () => hero.Index, SetCharacter);
            start = new LobbyButton("START GAME", StartColor, startSlab, () => beginTime = Time.time);
            options = new LobbyButton("OPTIONS", LobbyItem.Stone, plainSlab, () => Show(Page.Options));
            volume = new LobbyGauge("SOUND", GameOptions.MaxVolume, () => GameOptions.Volume, SetVolume);
            back = new LobbyButton("BACK", LobbyItem.Stone, plainSlab, () => Show(Page.Lobby));
            lobbyMenu = new LobbyMenu(character, start, options);
            optionsMenu = new LobbyMenu(null, volume, back);
        }

        private void Start()
        {
            openTime = Time.time;
            player.transform.rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y + 180f + PlayerTurn, 0f);
            if (!isTitleSeen) return;
            lobbyTime = float.NegativeInfinity;
            Show(Page.Lobby);
        }

        private void Update()
        {
            TouchControls.Hidden = true;
            if (beginTime > Time.time)
            {
                if (page == Page.Title) WaitForPress();
                else if (Time.time - pageTime >= PageTime) Operate();
                return;
            }

            float time = Time.time - beginTime;
            ComeClose(1f - Mathf.SmoothStep(0f, 1f, time / BeginTime));
            if (!sounded && time >= SoundDelay)
            {
                sounded = true;
                SoundPlayer.Play(SoundKind.Begin);
            }

            if (time < BeginTime) return;
            SetPlaying(true);
            enabled = false;
        }

        // 普通のボタンと同じように、指を離した時に進む
        private void WaitForPress()
        {
            pressed |= GameInput.Confirm;
            if (!pressed || (TouchControls.Touched && !TouchControls.Lifted)) return;
            isTitleSeen = true;
            lobbyTime = Time.time;
            Show(Page.Lobby);
        }

        private void Operate()
        {
            Arrange();
            if (page == Page.Lobby) lobbyMenu.Update();
            else if (GameInput.Cancel) Show(Page.Lobby);
            else optionsMenu.Update();
        }

        private void Show(Page next)
        {
            page = next;
            pageTime = Time.time;
            (page == Page.Lobby ? lobbyMenu : optionsMenu).Open();
        }

        private void SetCharacter(int index)
        {
            GameOptions.Character = index;
            hero.Become(index, 0);
            SoundPlayer.Play(SoundKind.ZombieHurt, 1f, hero.Character.VoicePitch);
        }

        // 変えた後の大きさが、すぐに分かるようにする
        private static void SetVolume(int value)
        {
            GameOptions.Volume = value;
            SoundPlayer.Play(SoundKind.ZombieHurt);
        }

        // カメラをプレイヤーに寄せる。寄っている間は、見えない所も暗くしない
        private void ComeClose(float closeness)
        {
            view.Closeness = closeness;
            sight.Darkness = 1f - closeness;
        }

        private void SetPlaying(bool playing)
        {
            foreach (Npc npc in npcs) npc.enabled = playing;
            player.enabled = playing;
            hud.enabled = playing;
        }

        // 画面の大きさが変わってもよいように、毎回並べ直す
        private void Arrange()
        {
            character.Place = PlaceAt(28f, 11f);
            start.Place = PlaceAt(63f, 13f);
            options.Place = PlaceAt(81f, 11f);
            volume.Place = PlaceAt(61f, 9f);
            back.Place = PlaceAt(78f, 11f);
        }

        // 画面の左に、上からtop%の高さに置く。縦に長い画面では、上下のまん中に寄せる
        private static Rect PlaceAt(float top, float height)
        {
            float margin = (Screen.height - Unit * 100f) * 0.5f;
            return new Rect(Left, margin + Unit * top, Unit * MenuWidth, Unit * height);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            float visible = 1f - Mathf.Clamp01((Time.time - beginTime) / LeaveTime);
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            GUI.color = new Color(0f, 0f, 0f, 0.99f * visible);
            GUI.DrawTexture(screen, shade);

            float moved = Mathf.SmoothStep(0f, 1f, (Time.time - lobbyTime) / PageTime);
            Rect large = TitlePlace();
            Rect small = PlaceAt(4f, LogoWidth * logo.height / logo.width);
            small.width = Unit * LogoWidth;
            GUI.color = new Color(1f, 1f, 1f, visible);
            GUI.DrawTexture(Mix(large, small, moved), logo);
            if (moved < 1f) DrawGuide(large, visible * (1f - moved));
            if (page != Page.Title) DrawPage(visible * Mathf.Clamp01((Time.time - pageTime) / PageTime));

            float cover = 1f - (Time.time - openTime) / FadeInTime;
            if (cover <= 0f) return;
            GUI.color = new Color(0f, 0f, 0f, cover);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
        }

        // タイトルのロゴは、画面の左半分に大きく出す
        private Rect TitlePlace()
        {
            float width = Mathf.Min(Screen.width * 0.56f - Left, Unit * 108f);
            float height = width * logo.height / logo.width;
            return new Rect(Left, Screen.height * 0.46f - height * 0.5f, width, height);
        }

        private static Rect Mix(Rect from, Rect to, float t)
        {
            return new Rect(
                Mathf.Lerp(from.x, to.x, t), Mathf.Lerp(from.y, to.y, t),
                Mathf.Lerp(from.width, to.width, t), Mathf.Lerp(from.height, to.height, t));
        }

        // 押すところを探さなくてよいように、ゆっくり明滅させる
        private void DrawGuide(Rect above, float alpha)
        {
            float glow = 0.72f + 0.28f * Mathf.Cos((Time.time - openTime) * 3f);
            string guide = TouchControls.Visible ? "TAP TO START" : "CLICK OR PRESS ENTER TO START";
            Rect line = new Rect(above.x, above.yMax + Unit * 5f, above.width, Unit * 8f);
            GuiText.Draw(guide, line, TextAnchor.MiddleCenter, Mathf.Min(Unit * 5f, above.width * 0.05f),
                new Color(1f, 1f, 1f, glow * alpha));
        }

        private void DrawPage(float alpha)
        {
            Arrange();
            if (page == Page.Lobby)
            {
                lobbyMenu.Draw(Unit, alpha);
                return;
            }

            GuiText.Draw("OPTIONS", PlaceAt(42.5f, 8f), TextAnchor.MiddleLeft, Unit * 6f, new Color(0.9f, 0.2f, 0.15f, alpha));
            optionsMenu.Draw(Unit, alpha);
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
