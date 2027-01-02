using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 試合の前の画面。町に立つプレイヤーのゾンビに寄って映し、その横にロゴとメニューを出す。
    /// ロビーでキャラクターを選ぶと、映っているゾンビがすぐに変わる。スキルの行を押すと、その説明のページになる。
    /// 起動して最初の1度だけはタイトルから始まり、画面に触れるとロビーになる。試合が終わると、ロビーに戻ってくる。
    /// SINGLE PLAYERを選ぶとカメラが引き、そのまま試合が始まる。MULTIPLAYERを選ぶと、オンラインで集まるページになる。
    /// </summary>
    public class LobbyScreen : MonoBehaviour
    {
        private enum Page { Title, Lobby, Skill, Options, Online }

        private const float FadeInTime = 0.8f;
        // ページが切り替わる時間。この間は押せないので、続けてタップしても、次のページのボタンを押してしまわない
        private const float PageTime = 0.35f;
        // 始めてから、カメラが引き終わって動けるようになるまでの時間。押した指が、そのまま最初の攻撃になるのも防ぐ
        public const float BeginTime = 1.2f;
        private const float LeaveTime = 0.45f;
        // ブラウザが音を出せるようになるのは、画面に触れた指を離した少し後。その前に鳴らすと、途中で切れる
        private const float SoundDelay = 0.25f;
        // カメラの正面から、ロゴの側へ少しだけ振り向かせる角度 (度)
        private const float PlayerTurn = 15f;
        // ロビーでのロゴの幅。画面の短い辺の何%か
        private const float LogoWidth = 38f;

        // ロゴの血の赤に合わせる。色は明るさに比例した値で扱われるので、見た目よりずっと小さい値にする
        private static readonly Color StartColor = new Color(0.36f, 0.008f, 0.005f);

        private static bool isTitleSeen;

        [SerializeField] private PlayerController player;
        [SerializeField] private IsometricCamera view;
        [SerializeField] private GameHud hud;
        [SerializeField] private MatchPace pace;
        [SerializeField] private GasZone gas;
        [SerializeField] private ItemField items;
        [SerializeField] private LobbyMusic music;
        [SerializeField] private Texture2D logo;
        [Tooltip("日本語の書体。使う字だけが入っている")]
        [SerializeField] private Font japanese;

        private Npc[] npcs;
        private ZombieBody hero;
        private PlayerSight sight;
        private Texture2D shade;
        private LobbyPicker character;
        private LobbySkill skill;
        private LobbyButton start;
        private LobbyButton multiplayer;
        private LobbyButton options;
        private LobbyGauge volume;
        private LobbySwitch language;
        private LobbyButton back;
        private LobbyMenu lobbyMenu;
        private LobbyMenu skillMenu;
        private LobbyMenu optionsMenu;
        private OnlineLobby online;

        private Page page;
        private float openTime;
        private float pageTime;
        private float lobbyTime = float.PositiveInfinity; // タイトルからロビーに移った時刻
        private float beginTime = float.PositiveInfinity;
        private bool pressed;
        private bool sounded;

        private static float Unit => LobbyLayout.Unit;
        private static float Left => LobbyLayout.Left;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            isTitleSeen = false;
            Room.Forget();
        }

        private void Awake()
        {
            useGUILayout = false; // 描くだけなので、配置の計算は省く
            GuiText.Japanese = japanese;

            // 始まるまで、だれも動かない。町の全員が、立ったまま待つ
            npcs = FindObjectsByType<Npc>();
            sight = player.GetComponent<PlayerSight>();
            hero = player.GetComponent<ZombieBody>();
            SetPlaying(false);
            ComeClose(1f);
            shade = GuiShape.Create(128, Shade, 1f);

            Texture2D slab = LobbyButton.CreateSlab();
            character = new LobbyPicker(hero.Roster, slab, () => hero.Index, SetCharacter);
            skill = new LobbySkill(() => hero.Skill, slab, () => Show(Page.Skill));
            start = new LobbyButton(Words.SinglePlayer, StartColor, slab, Begin);
            multiplayer = new LobbyButton(Words.Multiplayer, StartColor, slab, () => online.Open());
            options = new LobbyButton(Words.Options, LobbyItem.Stone, slab, () => Show(Page.Options));
            volume = new LobbyGauge(Words.Sound, GameOptions.MaxVolume, () => GameOptions.Volume, SetVolume);
            language = new LobbySwitch(Words.Language, new[] { Words.English, Words.Japanese }, slab,
                () => (int)GameOptions.Language, value => GameOptions.Language = (Language)value);
            back = new LobbyButton(Words.Back, LobbyItem.Stone, slab, () => Show(Page.Lobby));
            // スキルは、いちばん上から上のキーを押すと選べる。はじめに選ばれているのは、いつもstart
            lobbyMenu = new LobbyMenu(character, start, multiplayer, options, skill);
            skillMenu = new LobbyMenu(character, back);
            optionsMenu = new LobbyMenu(null, volume, language, back);
            online = new OnlineLobby(character, slab, StartColor,
                () => Turn(Page.Online), () => Show(Page.Lobby),
                room => MatchPlan.Make(room.Members, player.GetComponent<Health>()), BeginOnline);
        }

        private void Start()
        {
            openTime = Time.time;
            player.transform.rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y + 180f + PlayerTurn, 0f);
            if (!isTitleSeen) return;
            music.Play(0f);
            lobbyTime = float.NegativeInfinity;
            // オンラインの試合から戻ってきたか、部屋がなくなったときは、オンラインのページから始める
            if (Room.Current != null || Room.Notice != null) online.Open();
            else Show(Page.Lobby);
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
            music.Play(SoundDelay);
            Show(Page.Lobby);
        }

        private void Operate()
        {
            Arrange();
            if (page == Page.Lobby) lobbyMenu.Update();
            else if (page == Page.Online) online.Update();
            else if (GameInput.Cancel) Show(Page.Lobby);
            else MenuOf(page).Update();
        }

        private void Show(Page next)
        {
            Turn(next);
            MenuOf(page).Open();
        }

        private LobbyMenu MenuOf(Page shown)
        {
            return shown == Page.Lobby ? lobbyMenu : shown == Page.Skill ? skillMenu : optionsMenu;
        }

        private void Turn(Page next)
        {
            page = next;
            pageTime = Time.time;
        }

        // 部屋の全員で決めた場所に移り、そこから始める
        private void BeginOnline(MatchPlan plan)
        {
            OnlineMatch.Begin(Room.Current, plan, player.GetComponent<Health>());
            view.Watch(player.transform);
            openTime = Time.time; // 場所が急に変わるのを、暗くして隠す
            Begin();
        }

        private void Begin()
        {
            beginTime = Time.time;
            music.Stop();
            items.enabled = true; // カメラが引いたときには、もう置いてあるようにする
        }

        private void SetCharacter(int index)
        {
            GameOptions.Character = index;
            hero.Become(index, 0);
            Room.Current?.Choose(index);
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
            foreach (Npc npc in npcs)
            {
                // オンラインの試合で、ほかの端末が動かしている者は、自分では動き出さない
                OnlineBody body = npc.GetComponent<OnlineBody>();
                npc.enabled = playing && (body == null || !body.IsRemote);
            }

            player.enabled = playing;
            hud.enabled = playing;
            pace.enabled = playing;
            gas.enabled = playing;
            items.enabled = playing;
        }

        // 画面の大きさが変わってもよいように、毎回並べ直す
        private void Arrange()
        {
            if (page == Page.Online)
            {
                online.Arrange();
                return;
            }

            character.ShowsStats = page == Page.Lobby;
            character.Place = LobbyLayout.PlaceAt(24f, 10.5f);
            skill.Place = LobbyLayout.PlaceAt(49.4f, 6.6f);
            start.Place = LobbyLayout.PlaceAt(57.8f, 10.5f);
            multiplayer.Place = LobbyLayout.PlaceAt(70.2f, 10.5f);
            options.Place = LobbyLayout.PlaceAt(82.5f, 10f);
            volume.Place = LobbyLayout.PlaceAt(44f, 9f);
            language.Place = LobbyLayout.PlaceAt(63.5f, 9f);
            back.Place = LobbyLayout.PlaceAt(80f, 11f);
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
            Rect small = LobbyLayout.PlaceAt(3f, LogoWidth * logo.height / logo.width);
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
            Phrase guide = TouchControls.Visible ? Words.TapToStart : Words.ClickToStart;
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

            if (page == Page.Skill)
            {
                skill.DrawDetail(37.5f, Unit, alpha);
                skillMenu.Draw(Unit, alpha);
                return;
            }

            if (page == Page.Online)
            {
                online.Draw(Unit, alpha);
                return;
            }

            Color heading = LobbyLayout.Heading;
            heading.a = alpha;
            GuiText.Draw(Words.Options, LobbyLayout.PlaceAt(26f, 8f), TextAnchor.MiddleLeft, Unit * 6f, heading);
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
