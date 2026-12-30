using UnityEngine;

namespace ZombieGame
{
    /// <summary>タイトルとロビーの、メニューを置く場所。画面の左に、縦に並べる。</summary>
    public static class LobbyLayout
    {
        /// <summary>メニューの幅。画面の短い辺の何%か。</summary>
        public const float Width = 62f;

        /// <summary>見出しの色。</summary>
        public static readonly Color Heading = new Color(0.9f, 0.2f, 0.15f);

        /// <summary>画面の短い辺の1%の長さ。これを基準にすると、どの画面でも同じ大きさに見える。</summary>
        public static float Unit => Mathf.Min(Screen.width, Screen.height) * 0.01f;

        /// <summary>ノッチを避けた、左の端。</summary>
        public static float Left => Mathf.Max(Screen.safeArea.xMin, Unit * 5f);

        /// <summary>上からtop%の高さに置く。縦に長い画面では、上下のまん中に寄せる。</summary>
        public static Rect PlaceAt(float top, float height)
        {
            float margin = (Screen.height - Unit * 100f) * 0.5f;
            return new Rect(Left, margin + Unit * top, Unit * Width, Unit * height);
        }

        /// <summary>PlaceAtの場所を左右の2つに分けた、どちらか。</summary>
        public static Rect HalfAt(float top, float height, bool right)
        {
            const float gap = 2.4f;
            Rect rect = PlaceAt(top, height);
            rect.width = Unit * (Width - gap) * 0.5f;
            if (right) rect.x += rect.width + Unit * gap;
            return rect;
        }
    }
}
