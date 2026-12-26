using UnityEngine;

namespace ZombieGame
{
    /// <summary>画面に描く文字。明るい地面の上でも読めるように、影を付ける。</summary>
    public static class GuiText
    {
        private static GUIStyle style;

        public static void Draw(string text, Rect rect, TextAnchor anchor, float size, Color color)
        {
            style ??= new GUIStyle { fontStyle = FontStyle.Bold };
            style.alignment = anchor;
            style.fontSize = Mathf.RoundToInt(size);
            GUI.color = Color.white;

            float shadow = Mathf.Max(size * 0.06f, 1f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.7f * color.a);
            GUI.Label(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }
    }
}
