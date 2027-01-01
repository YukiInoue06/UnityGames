using UnityEngine;

namespace ZombieGame
{
    /// <summary>画面に描く文字。明るい地面の上でも読めるように、影を付ける。</summary>
    public static class GuiText
    {
        private static GUIStyle style;

        /// <summary>日本語の書体。WebGLでは標準の書体に日本語が入っていないため、別に用意する。</summary>
        public static Font Japanese { get; set; }

        public static void Draw(string text, Rect rect, TextAnchor anchor, float size, Color color)
        {
            style ??= new GUIStyle();
            // 日本語の画面では、数字や英字も、同じ書体にそろえる。この書体は、初めから太い
            bool japanese = GameOptions.Language == Language.Japanese || HasJapanese(text);
            style.font = japanese ? Japanese : null;
            style.fontStyle = japanese ? FontStyle.Normal : FontStyle.Bold;
            style.alignment = anchor;
            style.fontSize = Mathf.RoundToInt(size);
            GUI.color = Color.white;

            float shadow = Mathf.Max(size * 0.06f, 1f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.7f * color.a);
            GUI.Label(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        // 英語の画面にも、言語を選ぶ所にだけは「日本語」と書いてある
        private static bool HasJapanese(string text)
        {
            foreach (char letter in text)
            {
                if (letter >= '\u3000') return true;
            }

            return false;
        }
    }
}
