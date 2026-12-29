using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>ロビーの、押すと何かが起きるボタン。</summary>
    public class LobbyButton : LobbyItem
    {
        private readonly string label;
        private readonly Color color;
        private readonly Texture2D slab;
        private readonly Action chosen;

        public LobbyButton(string label, Color color, Texture2D slab, Action chosen)
        {
            this.label = label;
            this.color = color;
            this.slab = slab;
            this.chosen = chosen;
        }

        public override void Choose()
        {
            chosen();
        }

        public override void Draw(float unit, bool selected, bool held, float alpha)
        {
            Rect rect = held ? Grow(Place, -unit * 0.5f) : Place;
            DrawTexture(Grow(rect, unit * 0.6f), slab, Fade(selected ? Bone : new Color(0f, 0f, 0f, 0.6f), alpha));
            DrawTexture(rect, slab, Fade(held ? Color.Lerp(color, Color.black, 0.35f) : color, alpha));
            GuiText.Draw(label, rect, TextAnchor.MiddleCenter, Place.height * 0.48f, Fade(Bone, alpha));
        }

        /// <summary>ボタンの板の形。縁が、ロゴの文字のように少し欠けている。xは-aspect〜aspect。</summary>
        public static float SlabShape(float x, float y, float aspect)
        {
            float edge = Mathf.Min(aspect - Mathf.Abs(x), 1f - Mathf.Abs(y));
            float rough = Mathf.PerlinNoise(x * 2.3f + 31.7f, y * 2.3f + 12.3f) * 0.1f;
            float chip = Mathf.Max(0f, Mathf.PerlinNoise(x * 6.1f + 71.3f, y * 6.1f + 43.9f) - 0.62f) * 0.9f;
            return edge - rough - chip;
        }
    }
}
