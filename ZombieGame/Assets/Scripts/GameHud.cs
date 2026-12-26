using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZombieGame
{
    /// <summary>
    /// 体力バー、残りの人間の数と居場所の目印、攻撃を受けたときの赤い画面。
    /// 人間を全員倒すと勝ち、プレイヤーが倒れると負けになり、結果の表示とやり直しも受け持つ。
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

        [SerializeField] private Health player;

        private GUIStyle textStyle;
        private Camera viewCamera;
        private Texture2D arrow;
        private int humansLeft;
        private float lastFallTime = float.NegativeInfinity;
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
        }

        private void Update()
        {
            int count = CountHumans();
            if (count < humansLeft) lastFallTime = Time.time;
            humansLeft = count;

            // 先についた決着を、後から変えない
            if (!IsOver && (player.IsDead || humansLeft == 0))
            {
                won = !player.IsDead;
                endTime = Time.time;
            }

            TouchControls.Hidden = IsOver;
            if (CanRetry && GameInput.Confirm) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private static int CountHumans()
        {
            int count = 0;
            for (int i = 0; i < Health.All.Count; i++)
            {
                if (Health.All[i].Team == Team.Human && !Health.All[i].IsDead) count++;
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

            DrawHumanMarkers();
            DrawEnemyBars();
            DrawStatus();
            float sinceHit = Time.time - player.LastHitTime;
            if (sinceHit < HitFlashTime) DrawScreen(new Color(0.8f, 0f, 0f, 0.4f * (1f - sinceHit / HitFlashTime)));
        }

        private void DrawStatus()
        {
            Rect safe = Screen.safeArea;
            float left = safe.xMin + Unit * 4f;
            float top = Screen.height - safe.yMax + Unit * 4f;
            DrawBar(new Rect(left, top, Unit * 45f, Unit * 4f), Unit * 0.6f, player.Ratio, new Color(0.8f, 0.15f, 0.12f));

            // WebGLでは標準のフォントに日本語が入っていないため、英語で表示する
            Rect line = new Rect(left, top + Unit * 6f, Unit * 60f, Unit * 7f);
            float flash = 1f - Mathf.Clamp01((Time.time - lastFallTime) / CountFlashTime);
            DrawText($"HUMANS LEFT  {humansLeft}", line, TextAnchor.MiddleLeft, Unit * (5f + 1.5f * flash),
                Color.Lerp(Color.white, new Color(1f, 0.8f, 0.1f), flash));
        }

        // 生きている人間の頭の上に目印を出す。木や家の陰にいても見える。画面の外にいれば、画面の端からその方向を指す
        private void DrawHumanMarkers()
        {
            Rect safe = Screen.safeArea;
            float margin = Unit * 4f;
            Vector2 center = new Vector2(safe.center.x, Screen.height - safe.center.y);
            Vector2 reach = new Vector2(safe.width * 0.5f - margin, safe.height * 0.5f - margin);

            for (int i = 0; i < Health.All.Count; i++)
            {
                Health human = Health.All[i];
                if (human.Team != Team.Human || human.IsDead) continue;

                Vector3 head = viewCamera.WorldToScreenPoint(human.transform.position + Vector3.up * MarkerHeight);
                Vector2 offset = new Vector2(head.x, Screen.height - head.y) - center;
                // 1を超えた分だけ画面の外にいる
                float outside = Mathf.Max(Mathf.Abs(offset.x) / reach.x, Mathf.Abs(offset.y) / reach.y);
                if (outside <= 1f) DrawArrow(center + offset, 0f, Unit * 3f);
                else DrawArrow(center + offset / outside, Vector2.SignedAngle(Vector2.up, offset), Unit * 5f);
            }
        }

        // angleは、下向きから時計回りに測った角度
        private void DrawArrow(Vector2 center, float angle, float size)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, center);
            float border = size * 0.25f;
            Draw(arrow, center, size + border * 2f, new Color(0f, 0f, 0f, 0.6f));
            Draw(arrow, center, size, new Color(1f, 0.8f, 0.1f));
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

                Vector3 head = viewCamera.WorldToScreenPoint(enemy.transform.position + Vector3.up * EnemyBarHeight);
                Rect bar = new Rect(head.x - Unit * 5f, Screen.height - head.y - Unit, Unit * 10f, Unit * 1.4f);
                DrawBar(bar, Unit * 0.3f, enemy.Ratio, new Color(0.95f, 0.75f, 0.2f));
            }
        }

        private void DrawResult()
        {
            float fade = Mathf.Clamp01((Time.time - endTime) / RetryDelay);
            DrawScreen(won ? new Color(0.02f, 0.06f, 0.01f, 0.7f * fade) : new Color(0.12f, 0f, 0f, 0.75f * fade));

            Color titleColor = won ? new Color(0.55f, 0.85f, 0.25f, fade) : new Color(0.9f, 0.2f, 0.15f, fade);
            DrawCentered(won ? "YOU WIN" : "GAME OVER", -8f, 13f, titleColor);
            if (CanRetry) DrawCentered(won ? "Tap or press Enter to play again" : "Tap or press Enter to retry", 8f, 5f, Color.white);
        }

        private void DrawCentered(string text, float offset, float size, Color color)
        {
            float centerY = Screen.height * 0.5f + Unit * offset;
            Rect line = new Rect(0f, centerY - Unit * size, Screen.width, Unit * size * 2f);
            DrawText(text, line, TextAnchor.MiddleCenter, Unit * size, color);
        }

        private void DrawText(string text, Rect rect, TextAnchor anchor, float size, Color color)
        {
            textStyle ??= new GUIStyle { fontStyle = FontStyle.Bold };
            textStyle.alignment = anchor;
            textStyle.fontSize = Mathf.RoundToInt(size);
            GUI.color = Color.white;

            // 明るい地面の上でも読めるように、影を付ける
            float shadow = Mathf.Max(size * 0.06f, 1f);
            textStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f * color.a);
            GUI.Label(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), text, textStyle);
            textStyle.normal.textColor = color;
            GUI.Label(rect, text, textStyle);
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
