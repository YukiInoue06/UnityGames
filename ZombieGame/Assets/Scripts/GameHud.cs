using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZombieGame
{
    /// <summary>
    /// 体力と経験値のバー、残りの敵ゾンビの数、敵ゾンビと人間の居場所の目印、吸い取れる体の印、攻撃を受けたときの赤い画面。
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
        private const float MarkerHeight = 2.4f;
        // だれかが倒れて人数が減ったことに気づけるように、数字を大きく光らせておく時間
        private const float CountFlashTime = 0.8f;
        // この距離 (m) まで近づくと、吸い取り方を教える
        private const float HintDistance = 2.5f;
        private const float GainTextTime = 1.2f;
        private const float LevelUpTime = 2.6f;
        // 始まってから、目標を画面に出しておく時間
        private const float GoalTime = 4f;

        private static readonly Color HumanColor = new Color(1f, 0.8f, 0.1f);
        private static readonly Color RivalColor = new Color(1f, 0.25f, 0.15f);
        private static readonly Color LifeColor = new Color(0.45f, 0.95f, 0.3f);

        [SerializeField] private Health player;

        private Camera viewCamera;
        private Texture2D arrow;
        private Texture2D disc;
        private PlayerLevel level;
        private Absorber absorber;
        private LeapAttack leap;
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
            arrow = GuiShape.Create(64, ArrowShape);
            disc = GuiShape.Create(64, GuiShape.Disc);
            level = player.GetComponent<PlayerLevel>();
            absorber = player.GetComponent<Absorber>();
            leap = player.GetComponent<LeapAttack>();
        }

        private void Start()
        {
            startTime = Time.time;
            rivalsLeft = CountRivals();
            zombies = rivalsLeft + 1;
        }

        private void Update()
        {
            // 決着がついた後に残りが減っても、順位は変えない
            if (!IsOver) CheckResult();
            TouchControls.Hidden = IsOver;
            TouchControls.LeapCharge = leap.Charge;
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
            DrawMarkers();
            DrawEnemyBars();
            DrawStatus();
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
            Rect line = new Rect(left, top + Unit * 8.4f, Unit * 60f, Unit * 7f);
            float flash = 1f - Mathf.Clamp01((Time.time - lastFallTime) / CountFlashTime);
            GuiText.Draw($"RIVALS LEFT  {rivalsLeft}", line, TextAnchor.MiddleLeft, Unit * (5f + 1.5f * flash),
                Color.Lerp(Color.white, RivalColor, flash));
        }

        private void DrawGoal()
        {
            float time = Time.time - startTime;
            if (time >= GoalTime || level.LastLevelUpTime > startTime) return;
            float alpha = Mathf.Min(1f, GoalTime - time);
            DrawLine("ZOMBIE BATTLE ROYALE", LevelUpCenter, 6f, new Color(RivalColor.r, RivalColor.g, RivalColor.b, alpha));
            DrawLine("BE THE LAST ZOMBIE STANDING", LevelUpCenter + Vector2.up * (Unit * 6.5f), 3.6f,
                new Color(1f, 1f, 1f, alpha));
        }

        // キーボードとマウスで遊ぶときの操作を、画面の下に小さく書いておく
        private void DrawKeyGuide()
        {
            const float size = 2.4f;
            string wait = leap.IsReady ? "" : $" ({Mathf.CeilToInt(leap.Wait)})";
            DrawLine($"WASD  MOVE     SHIFT  RUN     SPACE / CLICK  ATTACK     E / RIGHT CLICK  LEAP{wait}     WHEEL  ZOOM",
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

                float size = Unit * (1.8f + 0.4f * Mathf.Sin(Time.time * 5f));
                Draw(disc, point, size + Unit, new Color(0f, 0f, 0f, 0.5f));
                Draw(disc, point, size, LifeColor);

                float distance = (remains.Center - player.transform.position).magnitude;
                if (distance >= nearestDistance) continue;
                nearest = remains;
                nearestDistance = distance;
            }

            // 一度吸い取ったら、やり方はもう分かっている
            if (nearest == null || absorber.Count > 0 || absorber.Target != null) return;
            Vector2 above = ToGui(player.transform.position + Vector3.up * MarkerHeight);
            DrawLine("STAND STILL TO ABSORB", above, 4f, LifeColor);
        }

        // もらった経験値を、プレイヤーの頭の上に浮かび上がらせる。レベルが上がったときは、その知らせの下に並べる
        private void DrawGain()
        {
            float t = (Time.time - level.LastGainTime) / GainTextTime;
            if (t >= 1f) return;
            Vector2 above = ToGui(player.transform.position + Vector3.up * MarkerHeight) + Vector2.down * (Unit * 6f * t);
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
            DrawLine($"LEVEL {level.Level}", LevelUpCenter, 10f * pop, new Color(HumanColor.r, HumanColor.g, HumanColor.b, alpha));
            DrawLine(level.GainText, LevelUpCenter + Vector2.up * (Unit * 9f), 3.6f, new Color(1f, 1f, 1f, alpha));
        }

        // 画面の座標は下が0、GUIの座標は上が0なので、上下を入れ替える
        private Vector2 ToGui(Vector3 position)
        {
            Vector3 screen = viewCamera.WorldToScreenPoint(position);
            return new Vector2(screen.x, Screen.height - screen.y);
        }

        // 敵のゾンビ (赤) と人間 (黄) の頭の上に目印を出す。木や家の陰にいても見える。
        // 画面の外にいれば、画面の端からその方向を指す
        private void DrawMarkers()
        {
            Rect safe = Screen.safeArea;
            float margin = Unit * 4f;
            float guide = TouchControls.Visible ? 0f : Unit * 4f; // 下に書いた操作の説明に重ねない
            Vector2 center = new Vector2(safe.center.x, Screen.height - safe.center.y - guide * 0.5f);
            Vector2 reach = new Vector2(safe.width * 0.5f - margin, (safe.height - guide) * 0.5f - margin);

            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other == player || other.IsDead) continue;

                Color color = other.Team == Team.Zombie ? RivalColor : HumanColor;
                Vector2 offset = ToGui(other.transform.position + Vector3.up * MarkerHeight) - center;
                // 1を超えた分だけ画面の外にいる
                float outside = Mathf.Max(Mathf.Abs(offset.x) / reach.x, Mathf.Abs(offset.y) / reach.y);
                if (outside <= 1f) DrawArrow(center + offset, 0f, Unit * 3f, color);
                else DrawArrow(center + offset / outside, Vector2.SignedAngle(Vector2.up, offset), Unit * 4f, color);
            }
        }

        // angleは、下向きから時計回りに測った角度
        private void DrawArrow(Vector2 center, float angle, float size, Color color)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, center);
            float border = size * 0.25f;
            Draw(arrow, center, size + border * 2f, new Color(0f, 0f, 0f, 0.6f));
            Draw(arrow, center, size, color);
            GUI.matrix = matrix;
        }

        // 下向きの三角
        private static float ArrowShape(float x, float y)
        {
            return Mathf.Min(0.8f - y, (y + 0.9f) * 0.45f - Mathf.Abs(x) * 0.9f);
        }

        private void DrawEnemyBars()
        {
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health enemy = Health.All[i];
                if (enemy == player || enemy.IsDead || Time.time - enemy.LastHitTime > EnemyBarTime) continue;

                Vector2 head = ToGui(enemy.transform.position + Vector3.up * EnemyBarHeight);
                Rect bar = new Rect(head.x - Unit * 5f, head.y - Unit, Unit * 10f, Unit * 1.4f);
                DrawBar(bar, Unit * 0.3f, enemy.Ratio, new Color(0.95f, 0.75f, 0.2f));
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

        private static void Draw(Texture texture, Vector2 center, float size, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), texture);
        }

        private static void Draw(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}
