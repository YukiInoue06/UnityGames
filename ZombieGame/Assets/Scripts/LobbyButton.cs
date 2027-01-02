using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>ロビーの、押すと何かが起きるボタン。</summary>
    public class LobbyButton : LobbyItem
    {
        private readonly Phrase label;
        private readonly Color color;
        private readonly Texture2D slab;
        private readonly Action chosen;

        public LobbyButton(Phrase label, Color color, Texture2D slab, Action chosen)
        {
            this.label = label;
            this.color = color;
            this.slab = slab;
            this.chosen = chosen;
        }

        /// <summary>今押せるかどうか。いつも押せるボタンならnull。</summary>
        public Func<bool> CanChoose { get; set; }

        /// <summary>押せない間に、名前の代わりに出す文字。名前のままでよければnull。</summary>
        public Func<Phrase> Reason { get; set; }

        private bool IsReady => CanChoose == null || CanChoose();

        public override void Choose()
        {
            if (IsReady) chosen();
        }

        public override void Draw(float unit, bool selected, bool held, float alpha)
        {
            bool ready = IsReady;
            Rect rect = held && ready ? Grow(Place, -unit * 0.5f) : Place;
            DrawTexture(Grow(rect, unit * 0.6f), slab, Fade(selected ? Bone : new Color(0f, 0f, 0f, 0.6f), alpha));
            float shade = !ready ? 0.7f : held ? 0.35f : 0f;
            DrawTexture(rect, slab, Fade(Color.Lerp(color, Color.black, shade), alpha));
            if (ready || Reason == null)
                GuiText.Draw(label, rect, TextAnchor.MiddleCenter, Place.height * 0.48f, Fade(Bone, ready ? alpha : alpha * 0.35f));
            else GuiText.Draw(Reason(), rect, TextAnchor.MiddleCenter, Place.height * 0.39f, Fade(Bone, alpha * 0.8f));
        }

        /// <summary>ボタンの板の絵を作る。</summary>
        public static Texture2D CreateSlab()
        {
            const float aspect = LobbyLayout.Width / 11f;
            return GuiShape.Create(620, 110, (x, y) => SlabShape(x, y, aspect), 0.03f);
        }

        // 縁が、ロゴの文字のように少し欠けている。xは-aspect〜aspect
        private static float SlabShape(float x, float y, float aspect)
        {
            float edge = Mathf.Min(aspect - Mathf.Abs(x), 1f - Mathf.Abs(y));
            float rough = Mathf.PerlinNoise(x * 2.3f + 31.7f, y * 2.3f + 12.3f) * 0.1f;
            float chip = Mathf.Max(0f, Mathf.PerlinNoise(x * 6.1f + 71.3f, y * 6.1f + 43.9f) - 0.62f) * 0.9f;
            return edge - rough - chip;
        }
    }
}
