using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZombieGame
{
    /// <summary>体力バーと、攻撃を受けたときの赤い画面、ゲームオーバーの表示とやり直し。</summary>
    public class GameHud : MonoBehaviour
    {
        // 倒れた直後の連打で、すぐにやり直してしまわないようにする
        private const float RetryDelay = 1f;
        private const float HitFlashTime = 0.4f;

        [SerializeField] private PlayerHealth player;

        private GUIStyle textStyle;

        private float TimeSinceHit => Time.time - player.LastHitTime;
        private bool CanRetry => player.IsDead && TimeSinceHit >= RetryDelay;

        private void Awake()
        {
            useGUILayout = false; // 描くだけなので、配置の計算は省く
        }

        private void Update()
        {
            TouchControls.Hidden = player.IsDead;
            if (CanRetry && GameInput.Confirm) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            if (player.IsDead)
            {
                DrawGameOver();
                return;
            }

            DrawHealthBar();
            if (TimeSinceHit < HitFlashTime)
                DrawScreen(new Color(0.8f, 0f, 0f, 0.4f * (1f - TimeSinceHit / HitFlashTime)));
        }

        private void DrawHealthBar()
        {
            // 画面の短い辺を基準にすると、縦持ちでも横持ちでも同じ大きさになる
            float unit = Mathf.Min(Screen.width, Screen.height) * 0.01f;
            Rect safe = Screen.safeArea;
            Rect bar = new Rect(safe.xMin + unit * 4f, Screen.height - safe.yMax + unit * 4f, unit * 45f, unit * 4f);

            Draw(new Rect(bar.x - unit * 0.6f, bar.y - unit * 0.6f, bar.width + unit * 1.2f, bar.height + unit * 1.2f),
                new Color(0f, 0f, 0f, 0.6f));
            Draw(new Rect(bar.x, bar.y, bar.width * player.Ratio, bar.height), new Color(0.8f, 0.15f, 0.12f));
        }

        private void DrawGameOver()
        {
            float fade = Mathf.Clamp01(TimeSinceHit / RetryDelay);
            DrawScreen(new Color(0.12f, 0f, 0f, 0.75f * fade));

            // WebGLでは標準のフォントに日本語が入っていないため、英語で表示する
            float unit = Mathf.Min(Screen.width, Screen.height) * 0.01f;
            float middle = Screen.height * 0.5f;
            DrawText("GAME OVER", middle - unit * 8f, unit * 13f, new Color(0.9f, 0.2f, 0.15f, fade));
            if (CanRetry) DrawText("Tap or press Enter to retry", middle + unit * 8f, unit * 5f, Color.white);
        }

        private void DrawText(string text, float centerY, float size, Color color)
        {
            textStyle ??= new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            textStyle.fontSize = Mathf.RoundToInt(size);
            textStyle.normal.textColor = color;
            GUI.color = Color.white;
            GUI.Label(new Rect(0f, centerY - size, Screen.width, size * 2f), text, textStyle);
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
