using UnityEngine;

namespace ZombieGame
{
    /// <summary>ロビーのメニューに並ぶもの1つ。押されたときにすることと、見た目を決める。</summary>
    public abstract class LobbyItem
    {
        /// <summary>目立たせないボタンの色。</summary>
        public static readonly Color Stone = new Color(0.04f, 0.045f, 0.033f, 0.95f);

        /// <summary>文字の色。ロゴの、骨のような白に合わせる。</summary>
        protected static readonly Color Bone = new Color(0.9f, 0.92f, 0.8f);

        /// <summary>置く場所。上の端が0の、GUIの座標。</summary>
        public Rect Place { get; set; }

        /// <summary>指やマウスで押した瞬間。</summary>
        public virtual void Press(Vector2 point) { }

        /// <summary>押したまま動かしている間。</summary>
        public virtual void Drag(Vector2 point) { }

        /// <summary>押した所の上で離したか、選んでいるときにEnterを押した。</summary>
        public virtual void Choose() { }

        /// <summary>選んでいるときに、左右のキーを押した。右なら1、左なら-1。</summary>
        public virtual void Adjust(int step) { }

        /// <summary>OnGUIの中で呼ぶ。unitは、画面の短い辺の1%の長さ。</summary>
        public abstract void Draw(float unit, bool selected, bool held, float alpha);

        protected static Color Fade(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, color.a * alpha);
        }

        protected static void DrawTexture(Rect rect, Texture texture, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, texture);
        }

        /// <summary>rectを、どの辺もamountだけ外へ広げる。</summary>
        protected static Rect Grow(Rect rect, float amount)
        {
            return new Rect(rect.x - amount, rect.y - amount, rect.width + amount * 2f, rect.height + amount * 2f);
        }
    }
}
