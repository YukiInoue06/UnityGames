using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZombieGame
{
    /// <summary>
    /// 体力と経験値のバー、残りの敵ゾンビの数、拾った物で強くなっている残り時間、小さい地図、ガスが動くまでの時間、見えない相手の音の方向、吸い取れる体の印、攻撃を受けたときの赤い画面。
    /// 最後の1体のゾンビになると勝ち、プレイヤーが倒れると負けになり、順位の表示と、ロビーに戻ることも受け持つ。
    /// オンラインの試合では、倒れた後も、決着がつくまで残りのゾンビを見て回れる。
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        // 決着がついた直後の連打で、すぐにロビーに戻ってしまわないようにする
        private const float LeaveDelay = 1f;
        private const float HitFlashTime = 0.4f;
        // 殴られた相手の頭の上に、体力を出しておく時間
        private const float EnemyBarTime = 3f;
        private const float EnemyBarHeight = 2.1f;
        // プレイヤーの頭の上に文字を出す高さ
        private const float TextHeight = 2.4f;
        // だれかが倒れて人数が減ったことに気づけるように、数字を大きく光らせておく時間
        private const float CountFlashTime = 0.8f;
        // この距離 (m) まで近づくと、落ちている物で何が手に入るかを出す
        private const float ItemLabelDistance = 4f;
        // この距離 (m) まで近づくと、吸い取り方を教える
        private const float HintDistance = 2.5f;
        private const float GainTextTime = 1.2f;
        // 強くなっているのがもうすぐ終わると気づけるように、残りがこれより短くなったら点滅させる (秒)
        private const float PowerWarnTime = 5f;
        private const float LevelUpTime = 2.6f;
        // 始まってから、目標を画面に出しておく時間
        private const float GoalTime = 4f;
        // 初めてガスが動き出したときに、逃げ方を教える時間
        private const float GasTextTime = 5f;
        // ガスの中にいるときに、安全な方を指す矢印の、プレイヤーからの距離
        private const float GasArrowDistance = 17f;

        private static readonly Color LevelColor = new Color(1f, 0.8f, 0.1f);
        private static readonly Color RivalColor = new Color(1f, 0.25f, 0.15f);
        private static readonly Color LifeColor = new Color(0.45f, 0.95f, 0.3f);
        private static readonly Color HealthColor = new Color(1f, 0.5f, 0.42f);
        private static readonly Color AttackColor = new Color(1f, 0.38f, 0.12f);
        private static readonly Color DefenseColor = new Color(0.4f, 0.72f, 1f);
        private static readonly Color GasColor = new Color(1f, 0.82f, 0.2f);

        [SerializeField] private Health player;
        [Tooltip("右上に出す地図の画像")]
        [SerializeField] private Texture2D map;
        [Tooltip("地図の画像の一辺の長さ (m)")]
        [SerializeField] private float mapSize = 240f;
        [Tooltip("地図に、ガスの範囲を重ねて描く素材")]
        [SerializeField] private Material gasMap;

        private Camera viewCamera;
        private Texture2D disc;
        private Texture2D zombieIcon;
        private Texture2D gasIcon;
        private Texture2D attackIcon;
        private Texture2D defenseIcon;
        private Texture2D arrow;
        private Texture2D rim; // 画面の縁だけを塗る
        private ZombieLevel level;
        private ZombieBody character;
        private PowerUp power;
        private Absorber absorber;
        private LeapAttack leap;
        private SoundRadar radar;
        private MiniMap miniMap;
        private int zombies; // 最初にいたゾンビの数。プレイヤーも含む
        private int rivalsLeft;
        private float lastFallTime = float.NegativeInfinity;
        private float startTime;
        private int place; // 順位。まだ決まっていなければ0
        private float endTime = float.PositiveInfinity; // 結果を出した時刻。出していなければ無限大
        private OnlineMatch match;   // 1人で遊んでいるときはnull
        private Spectator spectator; // 見て回っていなければnull

        private bool IsOver => Time.time >= endTime;
        private bool CanLeave => Time.time - endTime >= LeaveDelay;

        // 自分は倒れたが、まだ決着がついていない
        private bool IsContinuing => match != null && !match.IsOver;

        // 画面の短い辺を基準にすると、縦持ちでも横持ちでも同じ大きさになる
        private static float Unit => Mathf.Min(Screen.width, Screen.height) * 0.01f;

        private void Awake()
        {
            useGUILayout = false; // 描くだけなので、配置の計算は省く
            viewCamera = Camera.main;
            disc = GuiShape.Create(64, GuiShape.Disc);
            zombieIcon = GuiShape.Create(128, ZombieShape);
            gasIcon = GuiShape.Create(64, GasShape);
            attackIcon = GuiShape.Create(64, TouchControls.ClawShape);
            defenseIcon = GuiShape.Create(64, ShieldShape);
            arrow = GuiShape.Create(64, MiniMap.ArrowShape);
            rim = GuiShape.Create(64, (x, y) => new Vector2(x, y).magnitude - 0.55f, 0.85f);
            level = player.GetComponent<ZombieLevel>();
            character = player.GetComponent<ZombieBody>();
            power = player.GetComponent<PowerUp>();
            absorber = player.GetComponent<Absorber>();
            leap = player.GetComponent<LeapAttack>();
            radar = new SoundRadar(player.transform, viewCamera);
            miniMap = new MiniMap(player.transform, map, mapSize, gasMap);
        }

        private void Start()
        {
            startTime = Time.time;
            match = OnlineMatch.Current;
            rivalsLeft = CountRivals();
            zombies = rivalsLeft + 1;
        }

        private void Update()
        {
            CheckResult();
            TouchControls.Hidden = place > 0;
            TouchControls.LeapCharge = leap.Charge;
            Skill skill = character.Skill;
            TouchControls.ShowSkill(skill.Kind, skill.Charge, skill.Count, skill.Stock);
            if (spectator != null) Watch();
            else if (CanLeave && GameInput.Confirm) Leave();
        }

        private void CheckResult()
        {
            int count = CountRivals();
            if (count < rivalsLeft) lastFallTime = Time.time;
            rivalsLeft = count;
            // 決着がついた後に残りが減っても、順位は変えない
            if (place > 0 || (!player.IsDead && rivalsLeft > 0)) return;

            place = player.IsDead ? rivalsLeft + 1 : 1;
            endTime = Time.time;
            SoundPlayer.Play(place == 1 ? SoundKind.Win : SoundKind.GameOver);
        }

        private void Leave()
        {
            if (IsContinuing)
            {
                endTime = float.PositiveInfinity;
                spectator = new Spectator(match, viewCamera.GetComponent<IsometricCamera>(),
                    player.GetComponent<PlayerSight>(), radar, miniMap);
                spectator.Next();
                return;
            }

            // シーンを読み込み直すと、ロビーから始まる
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // 残っているゾンビを見て回る。決着がついたら、もう1度結果を出す
        private void Watch()
        {
            if (match.IsOver)
            {
                spectator = null;
                endTime = Time.time;
                return;
            }

            spectator.Update();
            if (CanQuit && (GameInput.Cancel || (GameInput.PointerPressed && QuitPlace.Contains(PointerPlace))))
            {
                Room.Leave();
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            else if (GameInput.Confirm) spectator.Next();
        }

        // 部屋の主がいなくなると試合が続けられないので、抜けられるのはほかの人だけにする
        private bool CanQuit => !match.IsHost;

        // 右上の地図の下に置く、部屋を出るボタン
        private static Rect QuitPlace
        {
            get
            {
                Rect safe = Screen.safeArea;
                float width = Unit * MiniMap.Size;
                return new Rect(safe.xMax - Unit * MiniMap.Margin - width,
                    Screen.height - safe.yMax + Unit * (MiniMap.Margin * 2f + MiniMap.Size), width, Unit * 8f);
            }
        }

        // 画面の座標は下が0、GUIの座標は上が0なので、上下を入れ替える
        private static Vector2 PointerPlace =>
            new Vector2(GameInput.PointerPosition.x, Screen.height - GameInput.PointerPosition.y);

        private int CountRivals()
        {
            int count = 0;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other != player && other.Team == Team.Zombie && !other.IsDead) count++;
            }

            return count;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            if (IsOver)
            {
                DrawResult();
                return;
            }

            if (spectator != null)
            {
                DrawWatching();
                return;
            }

            DrawInGas();
            DrawRemains();
            DrawItemLabel();
            radar.Draw(Unit);
            DrawEnemyBars();
            DrawStatus();
            miniMap.Draw(Unit);
            DrawGasTimer();
            DrawGains();
            DrawLevelUp();
            DrawGoal();
            if (!TouchControls.Visible) DrawKeyGuide();
            float sinceHit = Time.time - player.LastHitTime;
            if (sinceHit < HitFlashTime) DrawScreen(new Color(0.8f, 0f, 0f, 0.4f * (1f - sinceHit / HitFlashTime)));
        }

        private void DrawStatus()
        {
            Rect safe = Screen.safeArea;
            float left = safe.xMin + Unit * 4f;
            float top = Screen.height - safe.yMax + Unit * 4f;
            DrawBar(new Rect(left, top, Unit * 45f, Unit * 4f), Unit * 0.6f, player.Ratio, new Color(0.8f, 0.15f, 0.12f));
            DrawBar(new Rect(left, top + Unit * 5.2f, Unit * 45f, Unit * 1.6f), Unit * 0.6f,
                level.Progress, LifeColor);

            // WebGLでは標準のフォントに日本語が入っていないため、英語で表示する
            Rect beside = new Rect(left + Unit * 47.5f, top, Unit * 20f, level.IsMax ? Unit * 4f : Unit * 6.8f);
            GuiText.Draw($"LV {level.Level}", beside, TextAnchor.MiddleLeft, Unit * 5f, LifeColor);
            // 最大レベルなら、いっぱいになった経験値のバーの横に、そう書く
            Rect below = new Rect(beside.x, top + Unit * 4.6f, beside.width, Unit * 2.8f);
            if (level.IsMax) GuiText.Draw("MAX", below, TextAnchor.MiddleLeft, Unit * 2.6f, LifeColor);
            DrawRivalCount(new Vector2(left, top + Unit * 12f));
            DrawPowers(new Vector2(left + Unit * 22f, top + Unit * 12f));
        }

        // 拾った物で強くなっている間の、印と残りの秒数。placeは左の端のまん中
        private void DrawPowers(Vector2 place)
        {
            if (DrawPower(place, attackIcon, power.AttackLeft, AttackColor)) place.x += Unit * 14f;
            DrawPower(place, defenseIcon, power.DefenseLeft, DefenseColor);
        }

        private static bool DrawPower(Vector2 place, Texture2D icon, float left, Color color)
        {
            if (left <= 0f) return false;
            if (left < PowerWarnTime) color.a = 0.65f + 0.35f * Mathf.Cos(left * 2f * Mathf.PI);
            Vector2 center = place + new Vector2(Unit * 2.5f, 0f);
            GuiShape.Draw(icon, center + Vector2.one * (Unit * 0.3f), Unit * 6f, new Color(0f, 0f, 0f, 0.7f * color.a));
            GuiShape.Draw(icon, center, Unit * 6f, color);
            Rect number = new Rect(place.x + Unit * 6.4f, place.y - Unit * 4f, Unit * 20f, Unit * 8f);
            GuiText.Draw(Mathf.CeilToInt(left).ToString(), number, TextAnchor.MiddleLeft, Unit * 4.5f, new Color(1f, 1f, 1f, color.a));
            return true;
        }

        private void DrawWatching()
        {
            Rect safe = Screen.safeArea;
            radar.Draw(Unit);
            DrawRivalCount(new Vector2(safe.xMin + Unit * 4f, Screen.height - safe.yMax + Unit * 8f));
            miniMap.Draw(Unit);
            DrawGasTimer();

            Vector2 bottom = new Vector2(Screen.width * 0.5f, Screen.height - Unit * 14f);
            DrawLine($"WATCHING {spectator.Name}", bottom, 5f, Color.white);
            DrawLine(TouchControls.Visible ? "Tap to watch another zombie" : "Click or press Enter to watch another zombie",
                bottom + Vector2.up * (Unit * 5.5f), 3.2f, new Color(1f, 1f, 1f, 0.75f));
            if (!CanQuit)
            {
                DrawLine("Keep this page open. Your device runs the match for everyone.",
                    bottom + Vector2.up * (Unit * 10f), 3.2f, LevelColor);
                return;
            }

            Draw(QuitPlace, new Color(0f, 0f, 0f, 0.6f));
            GuiText.Draw("LEAVE", QuitPlace, TextAnchor.MiddleCenter, Unit * 4f, Color.white);
        }

        // ゾンビのアイコンと、残りの数。placeは左の端のまん中
        private void DrawRivalCount(Vector2 place)
        {
            float flash = 1f - Mathf.Clamp01((Time.time - lastFallTime) / CountFlashTime);
            Vector2 icon = place + new Vector2(Unit * 3.2f, 0f);
            float size = Unit * (8f + 1.5f * flash);
            GuiShape.Draw(zombieIcon, icon + Vector2.one * (Unit * 0.3f), size, new Color(0f, 0f, 0f, 0.7f));
            GuiShape.Draw(zombieIcon, icon, size, RivalColor);
            Rect number = new Rect(place.x + Unit * 8.4f, place.y - Unit * 4f, Unit * 30f, Unit * 8f);
            GuiText.Draw(rivalsLeft.ToString(), number, TextAnchor.MiddleLeft, Unit * (6.5f + 1.5f * flash),
                Color.Lerp(Color.white, RivalColor, flash));
        }

        // ガスが動き出すまでと、止まるまでの時間。画面の上のまん中に出す
        private void DrawGasTimer()
        {
            GasZone gas = GasZone.Current;
            if (gas == null) return;

            GasState state = gas.State;
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height - Screen.safeArea.yMax + Unit * 6.5f);
            bool isLast = state.Stage >= gas.StageCount;
            Color color = state.IsShrinking || isLast
                ? Color.Lerp(GasColor, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.time * 6f)) : Color.white;
            Vector2 icon = center - new Vector2(Unit * (isLast ? 0f : 6f), 0f);
            GuiShape.Draw(gasIcon, icon + Vector2.one * (Unit * 0.3f), Unit * 7f, new Color(0f, 0f, 0f, 0.7f));
            GuiShape.Draw(gasIcon, icon, Unit * 7f, GasColor);
            DrawLine(isLast ? "NOWHERE IS SAFE" : state.IsShrinking ? "GAS IS CLOSING IN" : "GAS MOVES IN",
                center + Vector2.up * (Unit * 4.8f), 2.4f, new Color(color.r, color.g, color.b, 0.9f));
            if (isLast) return;

            int seconds = Mathf.CeilToInt(state.Remaining);
            Rect clock = new Rect(center.x - Unit * 1.5f, center.y - Unit * 4f, Unit * 30f, Unit * 8f);
            GuiText.Draw($"{seconds / 60}:{seconds % 60:00}", clock, TextAnchor.MiddleLeft, Unit * 5f, color);
        }

        // ガスの中では、画面の縁を黄色くして、安全な方を矢印で指す
        private void DrawInGas()
        {
            GasZone gas = GasZone.Current;
            if (gas == null) return;

            GasState state = gas.State;
            if (state.IsShrinking && state.Stage == 0)
            {
                float alpha = Mathf.Clamp01(GasTextTime - (gas.StageLength - state.Remaining));
                DrawLine("POISON GAS IS CLOSING IN", LevelUpCenter, 5f, new Color(GasColor.r, GasColor.g, GasColor.b, alpha));
                bool isDoomed = GasZone.IsDoomed(player.transform.position);
                DrawLine(isDoomed ? "FOLLOW THE LINE ON THE MAP TO SAFETY" : "YOU ARE SAFE HERE FOR NOW", LevelUpCenter + Vector2.up * (Unit * 6f), 3f,
                    new Color(1f, 1f, 1f, alpha));
            }

            if (state.Circle.DepthAt(player.transform.position) >= 0f) return;
            GUI.color = new Color(0.85f, 0.68f, 0.05f, 0.5f + 0.15f * Mathf.Sin(Time.time * 5f));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), rim);
            if (state.Next.Radius <= 0f) return;

            Vector2 middle = ToGui(player.transform.position + Vector3.up);
            Vector2 way = (ToGui(state.Next.Center + Vector3.up) - middle).normalized;
            Vector2 point = middle + way * (Unit * GasArrowDistance);
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(way.x, -way.y) * Mathf.Rad2Deg, point);
            GuiShape.Draw(arrow, point, Unit * 7.5f, new Color(0f, 0f, 0f, 0.7f));
            GuiShape.Draw(arrow, point, Unit * 5.5f, GasColor);
            GUI.matrix = matrix;
        }

        // もくもくした雲の下に、流れるもやを2本引いた形
        private static float GasShape(float x, float y)
        {
            Vector2 point = new Vector2(x, y);
            float left = 0.33f - (point - new Vector2(-0.48f, 0.12f)).magnitude;
            float middle = 0.46f - (point - new Vector2(-0.02f, 0.34f)).magnitude;
            float right = 0.36f - (point - new Vector2(0.48f, 0.14f)).magnitude;
            float bottom = GuiShape.Line(point, new Vector2(-0.48f, -0.02f), new Vector2(0.5f, -0.02f), 0.2f);
            float mist = Mathf.Max(
                GuiShape.Line(point, new Vector2(-0.62f, -0.45f), new Vector2(0.38f, -0.45f), 0.09f),
                GuiShape.Line(point, new Vector2(-0.3f, -0.74f), new Vector2(0.66f, -0.74f), 0.09f));
            return Mathf.Max(Mathf.Max(left, middle), Mathf.Max(Mathf.Max(right, bottom), mist));
        }

        // 上が平らで、下がとがった盾の形
        private static float ShieldShape(float x, float y)
        {
            float half = 0.68f * (1f - Mathf.Pow(Mathf.Clamp01(0.15f - y), 2.2f));
            return Mathf.Min(half - Mathf.Abs(x), 0.78f - y);
        }

        // 両腕を前に出して歩くゾンビを、横から見た形
        private static float ZombieShape(float x, float y)
        {
            Vector2 point = new Vector2(x, y);
            float head = 0.27f - (point - new Vector2(-0.06f, 0.65f)).magnitude;
            float body = GuiShape.Line(point, new Vector2(-0.2f, 0.2f), new Vector2(-0.22f, -0.15f), 0.2f);
            float arms = Mathf.Max(
                GuiShape.Line(point, new Vector2(-0.18f, 0.26f), new Vector2(0.72f, 0.34f), 0.1f),
                GuiShape.Line(point, new Vector2(-0.14f, 0.1f), new Vector2(0.6f, 0.06f), 0.1f));
            float hands = Mathf.Max(
                GuiShape.Line(point, new Vector2(0.72f, 0.34f), new Vector2(0.84f, 0.22f), 0.08f),
                GuiShape.Line(point, new Vector2(0.6f, 0.06f), new Vector2(0.72f, -0.06f), 0.08f));
            float backLeg = GuiShape.Line(point, new Vector2(-0.24f, -0.2f), new Vector2(-0.5f, -0.84f), 0.13f);
            float frontLeg = Mathf.Max(
                GuiShape.Line(point, new Vector2(-0.18f, -0.2f), new Vector2(0.2f, -0.48f), 0.13f),
                GuiShape.Line(point, new Vector2(0.2f, -0.48f), new Vector2(0.16f, -0.84f), 0.13f));
            return Mathf.Max(Mathf.Max(head, body), Mathf.Max(Mathf.Max(arms, hands), Mathf.Max(backLeg, frontLeg)));
        }

        private void DrawGoal()
        {
            float time = Time.time - startTime;
            if (time >= GoalTime || level.LastLevelUpTime > startTime) return;
            float alpha = Mathf.Min(1f, GoalTime - time);
            DrawLine("ZOMBIE BATTLE ROYALE", LevelUpCenter, 6f, new Color(RivalColor.r, RivalColor.g, RivalColor.b, alpha));
            DrawLine("BE THE LAST ZOMBIE STANDING", LevelUpCenter + Vector2.up * (Unit * 6.5f), 3.6f,
                new Color(1f, 1f, 1f, alpha));
            DrawLine("FOLLOW THE SOUND WAVES TO FIND OTHERS", LevelUpCenter + Vector2.up * (Unit * 11.5f), 2.8f,
                new Color(1f, 1f, 1f, 0.8f * alpha));
        }

        // キーボードとマウスで遊ぶときの操作を、画面の下に小さく書いておく
        private void DrawKeyGuide()
        {
            const float size = 2.4f;
            string leapWait = leap.IsReady ? "" : $" ({Mathf.CeilToInt(leap.Wait)})";
            Skill skill = character.Skill;
            string skillWait = skill.Stock > 1 && skill.IsReady ? $" x{skill.Count}"
                : skill.IsReady ? "" : $" ({Mathf.CeilToInt(skill.Wait)})";
            DrawLine($"WASD  MOVE     SHIFT  RUN     SPACE / CLICK  ATTACK     E / RIGHT CLICK  LEAP{leapWait}     Q  {SkillLook.LabelOf(skill.Kind)}{skillWait}     WHEEL  ZOOM",
                new Vector2(Screen.width * 0.5f, Screen.height - Unit * 3f), size, new Color(1f, 1f, 1f, 0.75f));
        }

        // 吸い取れる体の上に、緑の丸を出す。吸い取っている間は、進み具合のバーに変わる
        private void DrawRemains()
        {
            HumanRemains nearest = null;
            float nearestDistance = HintDistance;
            for (int i = 0; i < HumanRemains.All.Count; i++)
            {
                HumanRemains remains = HumanRemains.All[i];
                if (!remains.IsReady) continue;

                Vector2 point = ToGui(remains.Center + Vector3.up * 0.7f);
                if (remains == absorber.Target && absorber.IsDraining)
                {
                    DrawBar(new Rect(point.x - Unit * 6f, point.y - Unit, Unit * 12f, Unit * 1.6f), Unit * 0.3f,
                        remains.Drained, LifeColor);
                    continue;
                }

                if (remains.IsHidden) continue;
                float size = Unit * (1.8f + 0.4f * Mathf.Sin(Time.time * 5f));
                GuiShape.Draw(disc, point, size + Unit, new Color(0f, 0f, 0f, 0.5f));
                GuiShape.Draw(disc, point, size, LifeColor);

                float distance = (remains.Center - player.transform.position).magnitude;
                if (distance >= nearestDistance) continue;
                nearest = remains;
                nearestDistance = distance;
            }

            // 一度吸い取ったら、やり方はもう分かっている
            if (nearest == null || absorber.Count > 0 || absorber.Target != null) return;
            Vector2 above = ToGui(player.transform.position + Vector3.up * TextHeight);
            DrawLine("STAND STILL TO ABSORB", above, 4f, LifeColor);
        }

        // いちばん近くに落ちている物の上に、何が手に入るかを出す。今は拾えない物なら、そのわけを出す
        private void DrawItemLabel()
        {
            if (ItemField.Current == null) return;

            Item nearest = null;
            float nearestDistance = ItemLabelDistance;
            for (int i = 0; i < ItemField.Current.All.Count; i++)
            {
                Item item = ItemField.Current.All[i];
                if (item.IsTaken) continue;
                float distance = (item.Position - player.transform.position).magnitude;
                if (distance >= nearestDistance) continue;
                nearest = item;
                nearestDistance = distance;
            }

            if (nearest == null) return;
            bool useful = nearest.IsUseful(player);
            string label = useful ? nearest.Label : nearest.Kind == ItemKind.Tonic ? "HP IS FULL" : "LEVEL IS MAX";
            Color color = useful ? ColorOf(nearest.Kind) : Color.white;
            color.a = 0.9f;
            DrawLine(label, ToGui(nearest.Position + Vector3.up * 1.1f), 2.8f, color);
        }

        private static Color ColorOf(ItemKind kind)
        {
            return kind switch
            {
                ItemKind.Tonic => HealthColor,
                ItemKind.Brain => LifeColor,
                ItemKind.Syringe => AttackColor,
                _ => DefenseColor
            };
        }

        // もらった経験値、戻った体力、強くなったことを、プレイヤーの頭の上に浮かび上がらせる。続けて起きたときは、下に並べる
        private void DrawGains()
        {
            float gained = level.LastGainTime;
            float healed = player.LastHealTime;
            float powered = power.LastTime;
            DrawGain($"+{level.LastGain} EXP", gained, 0, LifeColor);
            int line = IsJustAfter(gained, healed) ? 1 : 0;
            if (player.LastHeal > 0) DrawGain($"+{player.LastHeal} HP", healed, line, HealthColor);
            line = (IsJustAfter(gained, powered) ? 1 : 0) + (IsJustAfter(healed, powered) ? 1 : 0);
            DrawGain(Item.NameOf(power.LastKind), powered, line, ColorOf(power.LastKind));
        }

        private static bool IsJustAfter(float one, float other)
        {
            return Mathf.Abs(one - other) < GainTextTime;
        }

        // lineは、上から何番目に並べるか。レベルが上がったときの経験値は、その知らせの下に並べる
        private void DrawGain(string text, float time, int line, Color color)
        {
            float t = (Time.time - time) / GainTextTime;
            if (t >= 1f) return;
            Vector2 above = ToGui(player.transform.position + Vector3.up * TextHeight) + Vector2.down * (Unit * (6f * t - 5.5f * line));
            if (line == 0 && time == level.LastLevelUpTime) above = LevelUpCenter + Vector2.up * (Unit * 15.5f);
            color.a = Mathf.Min(1f, (1f - t) * 3f);
            DrawLine(text, above, 5f, color);
        }

        private static Vector2 LevelUpCenter => new Vector2(Screen.width * 0.5f, Screen.height * 0.5f - Unit * 33f);

        private void DrawLevelUp()
        {
            float time = Time.time - level.LastLevelUpTime;
            if (time >= LevelUpTime) return;
            float alpha = Mathf.Min(1f, (LevelUpTime - time) * 2f);
            // 出た瞬間だけ大きくして、すぐに落ち着かせる
            float pop = 1f + 0.5f * Mathf.Clamp01(1f - time / 0.2f);
            string evolved = character.LastEvolveTime >= level.LastLevelUpTime ? "   EVOLVED!" : "";
            DrawLine($"LEVEL {level.Level}{evolved}", LevelUpCenter, 10f * pop, new Color(LevelColor.r, LevelColor.g, LevelColor.b, alpha));
            DrawLine(level.GainText, LevelUpCenter + Vector2.up * (Unit * 9f), 3.6f, new Color(1f, 1f, 1f, alpha));
        }

        // 画面の座標は下が0、GUIの座標は上が0なので、上下を入れ替える
        private Vector2 ToGui(Vector3 position)
        {
            Vector3 screen = viewCamera.WorldToScreenPoint(position);
            return new Vector2(screen.x, Screen.height - screen.y);
        }

        // 体力が見えるのは、プレイヤーが攻撃した相手だけ。ほかの者どうしの戦いは、音で知らせる
        private void DrawEnemyBars()
        {
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health enemy = Health.All[i];
                if (enemy.LastAttacker != player || enemy.IsDead || enemy.IsHidden) continue;
                if (Time.time - enemy.LastHitTime > EnemyBarTime) continue;

                Vector2 head = ToGui(enemy.transform.position + Vector3.up * EnemyBarHeight);
                Rect bar = new Rect(head.x - Unit * 5f, head.y - Unit, Unit * 10f, Unit * 1.4f);
                DrawBar(bar, Unit * 0.3f, enemy.Ratio, new Color(0.95f, 0.75f, 0.2f));
            }
        }

        private void DrawResult()
        {
            bool won = place == 1;
            float fade = Mathf.Clamp01((Time.time - endTime) / LeaveDelay);
            DrawScreen(won ? new Color(0.02f, 0.06f, 0.01f, 0.7f * fade) : new Color(0.12f, 0f, 0f, 0.75f * fade));

            Color titleColor = won ? new Color(0.55f, 0.85f, 0.25f, fade) : new Color(0.9f, 0.2f, 0.15f, fade);
            DrawCentered(won ? "YOU WIN" : "GAME OVER", -10f, 13f, titleColor);
            DrawCentered($"#{place} OF {zombies} ZOMBIES", 3f, 7f, new Color(1f, 1f, 1f, fade));
            if (match != null && !won && !IsContinuing) DrawWinner(fade);
            if (!CanLeave) return;
            string next = match == null ? "return to the lobby" : IsContinuing ? "watch the others" : "return to the room";
            DrawCentered($"Tap or press Enter to {next}", match == null ? 14f : 18f, 4.5f, Color.white);
        }

        // 遊ぶ人が全員倒れて終わったときは、勝ったゾンビはまだ決まっていない
        private void DrawWinner(float fade)
        {
            if (rivalsLeft != 1) return;
            foreach (OnlineBody body in match.Bodies)
            {
                if (body.Health.IsDead || body.Health.Team != Team.Zombie) continue;
                DrawCentered($"WINNER: {match.NameOf(body)}", 10.5f, 4.5f, new Color(LevelColor.r, LevelColor.g, LevelColor.b, fade));
            }
        }

        private void DrawCentered(string text, float offset, float size, Color color)
        {
            DrawLine(text, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f + Unit * offset), size, color);
        }

        // centerをまん中にして、1行の文字を描く
        private void DrawLine(string text, Vector2 center, float size, Color color)
        {
            Rect line = new Rect(center.x - Screen.width * 0.5f, center.y - Unit * size, Screen.width, Unit * size * 2f);
            GuiText.Draw(text, line, TextAnchor.MiddleCenter, Unit * size, color);
        }

        private static void DrawBar(Rect bar, float border, float ratio, Color color)
        {
            Draw(new Rect(bar.x - border, bar.y - border, bar.width + border * 2f, bar.height + border * 2f),
                new Color(0f, 0f, 0f, 0.6f));
            Draw(new Rect(bar.x, bar.y, bar.width * ratio, bar.height), color);
        }

        private static void DrawScreen(Color color)
        {
            Draw(new Rect(0f, 0f, Screen.width, Screen.height), color);
        }

        private static void Draw(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}
