using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>ロビーの、目盛りで大きさを選ぶもの。両端の－と＋を押すか、目盛りに直接触れるか、なぞって変える。</summary>
    public class LobbyGauge : LobbyItem
    {
        private static readonly Color Blood = new Color(0.5f, 0.012f, 0.008f);

        private readonly string label;
        private readonly int max;
        private readonly Func<int> read;
        private readonly Action<int> write;
        private bool sliding;

        public LobbyGauge(string label, int max, Func<int> read, Action<int> write)
        {
            this.label = label;
            this.max = max;
            this.read = read;
            this.write = write;
        }

        // 両端の正方形が、－と＋のボタン
        private Rect Minus => new Rect(Place.x, Place.y, Place.height, Place.height);
        private Rect Plus => new Rect(Place.xMax - Place.height, Place.y, Place.height, Place.height);
        private Rect Bar => new Rect(
            Place.x + Place.height * 1.2f, Place.y, Place.width - Place.height * 2.4f, Place.height);

        public override void Press(Vector2 point)
        {
            sliding = false;
            if (Minus.Contains(point)) Adjust(-1);
            else if (Plus.Contains(point)) Adjust(1);
            else
            {
                sliding = true;
                Drag(point);
            }
        }

        public override void Drag(Vector2 point)
        {
            if (sliding) Set(Mathf.CeilToInt((point.x - Bar.x) / Bar.width * max));
        }

        public override void Adjust(int step)
        {
            Set(read() + step);
        }

        private void Set(int value)
        {
            value = Mathf.Clamp(value, 0, max);
            if (value != read()) write(value);
        }

        public override void Draw(float unit, bool selected, bool held, float alpha)
        {
            int value = read();
            Rect line = new Rect(Place.x, Place.y - unit * 8f, Place.width, unit * 7f);
            GuiText.Draw(label, line, TextAnchor.MiddleLeft, unit * 4.4f, Fade(Bone, alpha));
            GuiText.Draw($"{value * 100 / max}%", line, TextAnchor.MiddleRight, unit * 4.4f, Fade(Bone, alpha));

            if (selected) DrawTexture(Grow(Place, unit * 1.2f), Texture2D.whiteTexture, Fade(Bone, 0.16f * alpha));
            DrawEnd(Minus, unit, false, value > 0 ? alpha : alpha * 0.35f);
            DrawEnd(Plus, unit, true, value < max ? alpha : alpha * 0.35f);

            Rect bar = Bar;
            float step = bar.width / max;
            for (int i = 0; i < max; i++)
            {
                Rect block = new Rect(bar.x + step * (i + 0.12f), bar.y + bar.height * 0.14f, step * 0.76f, bar.height * 0.72f);
                DrawTexture(block, Texture2D.whiteTexture, Fade(i < value ? Blood : Stone, alpha));
            }
        }

        private static void DrawEnd(Rect rect, float unit, bool plus, float alpha)
        {
            DrawTexture(rect, Texture2D.whiteTexture, Fade(Stone, alpha));
            float length = rect.height * 0.5f;
            float thickness = unit * 1.1f;
            Vector2 center = rect.center;
            DrawTexture(new Rect(center.x - length * 0.5f, center.y - thickness * 0.5f, length, thickness),
                Texture2D.whiteTexture, Fade(Bone, alpha));
            if (!plus) return;
            DrawTexture(new Rect(center.x - thickness * 0.5f, center.y - length * 0.5f, thickness, length),
                Texture2D.whiteTexture, Fade(Bone, alpha));
        }
    }
}
