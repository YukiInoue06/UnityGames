using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>画面に描くボタンやアイコンの形を、計算で作る。</summary>
    public static class GuiShape
    {
        /// <summary>
        /// 白い形の画像を作る。shapeには中心を0とした-1〜1の位置 (yは上が正) を渡し、塗るなら正、塗らないなら負の値を返してもらう。
        /// softnessは、縁をぼかす幅。0なら、くっきりした形になる。
        /// </summary>
        public static Texture2D Create(int size, Func<float, float, float> shape, float softness = 0f)
        {
            return Create(size, size, shape, softness);
        }

        /// <summary>横長の形の画像を作る。shapeに渡すyは-1〜1、xは縦横の比だけ左右に広い。</summary>
        public static Texture2D Create(int width, int height, Func<float, float, float> shape, float softness = 0f)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[width * height];
            float radius = height * 0.5f;
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % width + 0.5f - width * 0.5f) / radius;
                float y = (i / width + 0.5f) / radius - 1f;
                float edge = Mathf.Clamp01(shape(x, y) / Mathf.Max(softness, 1f / radius));
                pixels[i] = new Color32(255, 255, 255, (byte)(edge * 255f));
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        /// <summary>centerをまん中にして、縦横sizeの大きさで描く。</summary>
        public static void Draw(Texture texture, Vector2 center, float size, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), texture);
        }

        public static float Disc(float x, float y)
        {
            return 1f - Mathf.Sqrt(x * x + y * y);
        }

        /// <summary>fromからtoまでの、端の丸い線。radiusは太さの半分。</summary>
        public static float Line(Vector2 point, Vector2 from, Vector2 to, float radius)
        {
            Vector2 along = to - from;
            float t = Mathf.Clamp01(Vector2.Dot(point - from, along) / along.sqrMagnitude);
            return radius - (point - from - along * t).magnitude;
        }
    }
}
