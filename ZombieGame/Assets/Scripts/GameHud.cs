using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZombieGame
{
    /// <summary>
    /// 体力と経験値のバー、残りの敵ゾンビの数、小さい地図、見えない相手の音の方向、吸い取れる体の印、強くなった敵のレベル、攻撃を受けたときの赤い画面。
    /// 最後の1体のゾンビになると勝ち、プレイヤーが倒れると負けになり、順位の表示とやり直しも受け持つ。
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        // 決着がついた直後の連打で、すぐにやり直してしまわないようにする
        private const float RetryDelay = 1f;
        private const float HitFlashTime = 0.4f;
        // 殴られた相手の頭の上に、体力を出しておく時間
        private const float EnemyBarTime = 3f;
        private const float EnemyBarHeight = 2.1f;
        // プレイヤーの頭の上に文字を出す高さ
        private const float TextHeight = 2.4f;
        // だれかが倒れて人数が減ったことに気づけるように、数字を大きく光らせておく時間
        private const float CountFlashTime = 0.8f;
        // この距離 (m) まで近づくと、吸い取り方を教える
        private const float HintDistance = 2.5f;
        private const float GainTextTime = 1.2f;
        private const float LevelUpTime = 2.6f;
        // 始まってから、目標を画面に出しておく時間
        private const float GoalTime = 4f;

        private static readonly Color LevelColor = new Color(1f, 0.8f, 0.1f);
        private static readonly Color RivalColor = new Color(1f, 0.25f, 0.15f);
        private static readonly Color LifeColor = new Color(0.45f, 0.95f, 0.3f);

        [SerializeField] private Health player;
        [Tooltip("右上に出す地図の画像")]
        [SerializeField] private Texture2D map;
        [Tooltip("地図の画像の一辺の長さ (m)")]
        [SerializeField] private float mapSize = 120f;

        private Camera viewCamera;
        private Texture2D disc;
        private Texture2D zombieIcon;
        private ZombieLevel level;
        private Absorber absorber;
        private LeapAttack leap;
        private SpitAttack spit;
        private SoundRadar radar;
        private MiniMap miniMap;
        private readonly List<(Health Health, ZombieLevel Level)> rivals = new List<(Health, ZombieLevel)>();
        private int zombies; // 最初にいたゾンビの数。プレイヤーも含む
        private int rivalsLeft;
        private float lastFallTime = float.NegativeInfinity;
        private float startTime;
        private bool won;
        private float endTime = float.PositiveInfinity;

        private bool IsOver => Time.time >= endTime;
        private bool CanRetry => Time.time - endTime >= RetryDelay;

        // 画面の短い辺を基準にすると、縦持ちでも横持ちでも同じ大きさになる
        private static float Unit => Mathf.Min(Screen.width, Screen.height) * 0.01f;

        private void Awake()
        {
            useGUILayout = false; // 描くだけなので、配置の計算は省く
            viewCamera = Camera.main;
            disc = GuiShape.Create(64, GuiShape.Disc);
            zombieIcon = GuiShape.Create(128, ZombieShape);
            level = player.GetComponent<ZombieLevel>();
            absorber = player.GetComponent<Absorber>();
            leap = player.GetComponent<LeapAttack>();
            spit = player.GetComponent<SpitAttack>();
            radar = new SoundRadar(player.transform, viewCamera);
            miniMap = new MiniMap(player.transform, map, mapSize);
        }

        private void Start()
        {
            startTime = Time.time;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other != player && other.TryGetComponent(out ZombieLevel rivalLevel)) rivals.Add((other, rivalLevel));
            }

            rivalsLeft = CountRivals();
            zombies = rivalsLeft + 1;
        }

        private void Update()
        {
            // 決着がついた後に残りが減っても、順位は変えない
            if (!IsOver) CheckResult();
            TouchControls.Hidden = IsOver;
            TouchControls.LeapCharge = leap.Charge;
            TouchControls.SpitCharge = spit.Charge;
            if (CanRetry && GameInput.Confirm) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void CheckResult()
        {
            int count = CountRivals();
            if (count < rivalsLeft) lastFallTime = Time.time;
            rivalsLeft = count;
            if (!player.IsDead && rivalsLeft > 0) return;

            won = rivalsLeft == 0;
            endTime = Time.time;
            SoundPlayer.Play(won ? SoundKind.Win : SoundKind.GameOver);
        }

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

            DrawRemains();
            radar.Draw(Unit);
            DrawEnemyBars();
            DrawRivalLevels();
            DrawStatus();
            miniMap.Draw(Unit);
            DrawGain();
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
                (float)level.Experience / level.Goal, LifeColor);

            // WebGLでは標準のフォントに日本語が入っていないため、英語で表示する
            Rect beside = new Rect(left + Unit * 47.5f, top, Unit * 20f, Unit * 6.8f);
            GuiText.Draw($"LV {level.Level}", beside, TextAnchor.MiddleLeft, Unit * 5f, LifeColor);
            DrawRivalCount(new Vector2(left, top + Unit * 12f));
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
            string spitWait = spit.IsReady ? "" : $" ({Mathf.CeilToInt(spit.Wait)})";
            DrawLine($"WASD  MOVE     SHIFT  RUN     SPACE / CLICK  ATTACK     E / RIGHT CLICK  LEAP{leapWait}     Q  SPIT{spitWait}     WHEEL  ZOOM",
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

        // もらった経験値を、プレイヤーの頭の上に浮かび上がらせる。レベルが上がったときは、その知らせの下に並べる
        private void DrawGain()
        {
            float t = (Time.time - level.LastGainTime) / GainTextTime;
            if (t >= 1f) return;
            Vector2 above = ToGui(player.transform.position + Vector3.up * TextHeight) + Vector2.down * (Unit * 6f * t);
            if (level.LastLevelUpTime == level.LastGainTime) above = LevelUpCenter + Vector2.up * (Unit * 15.5f);
            DrawLine($"+{level.LastGain} EXP", above, 5f,
                new Color(LifeColor.r, LifeColor.g, LifeColor.b, Mathf.Min(1f, (1f - t) * 3f)));
        }

        private static Vector2 LevelUpCenter => new Vector2(Screen.width * 0.5f, Screen.height * 0.5f - Unit * 33f);

        private void DrawLevelUp()
        {
            float time = Time.time - level.LastLevelUpTime;
            if (time >= LevelUpTime) return;
            float alpha = Mathf.Min(1f, (LevelUpTime - time) * 2f);
            // 出た瞬間だけ大きくして、すぐに落ち着かせる
            float pop = 1f + 0.5f * Mathf.Clamp01(1f - time / 0.2f);
            DrawLine($"LEVEL {level.Level}", LevelUpCenter, 10f * pop, new Color(LevelColor.r, LevelColor.g, LevelColor.b, alpha));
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

        // レベルが上がって手ごわくなったゾンビは、見れば分かるようにする
        private void DrawRivalLevels()
        {
            for (int i = 0; i < rivals.Count; i++)
            {
                Health rival = rivals[i].Health;
                if (rivals[i].Level.Level < 2 || rival.IsDead || rival.IsHidden) continue;

                Vector2 head = ToGui(rival.transform.position + Vector3.up * EnemyBarHeight);
                DrawLine($"LV {rivals[i].Level.Level}", head + Vector2.down * (Unit * 2.4f), 2.6f, RivalColor);
            }
        }

        private void DrawResult()
        {
            float fade = Mathf.Clamp01((Time.time - endTime) / RetryDelay);
            DrawScreen(won ? new Color(0.02f, 0.06f, 0.01f, 0.7f * fade) : new Color(0.12f, 0f, 0f, 0.75f * fade));

            Color titleColor = won ? new Color(0.55f, 0.85f, 0.25f, fade) : new Color(0.9f, 0.2f, 0.15f, fade);
            DrawCentered(won ? "YOU WIN" : "GAME OVER", -10f, 13f, titleColor);
            DrawCentered($"#{rivalsLeft + 1} OF {zombies} ZOMBIES", 3f, 7f, new Color(1f, 1f, 1f, fade));
            if (CanRetry) DrawCentered(won ? "Tap or press Enter to play again" : "Tap or press Enter to retry", 14f, 4.5f, Color.white);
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
