using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>画面に描くボタンや目印の形を、計算で作る。</summary>
    public static class GuiShape
    {
        /// <summary>白い形の画像を作る。shapeには中心を0とした-1〜1の位置 (yは上が正) を渡し、塗るなら正、塗らないなら負の値を返してもらう。</summary>
        public static Texture2D Create(int size, Func<float, float, float> shape)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            float radius = size * 0.5f;
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % size + 0.5f) / radius - 1f;
                float y = (i / size + 0.5f) / radius - 1f;
                float edge = Mathf.Clamp01(shape(x, y) * radius);
                pixels[i] = new Color32(255, 255, 255, (byte)(edge * 255f));
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        public static float Disc(float x, float y)
        {
            return 1f - Mathf.Sqrt(x * x + y * y);
        }
    }
}
