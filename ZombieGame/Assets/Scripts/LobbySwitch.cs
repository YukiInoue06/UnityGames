using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>ロビーの、左右に並んだものから1つを選ぶもの。選びたいほうを押すか、左右のキーで変える。</summary>
    public class LobbySwitch : LobbyItem
    {
        private static readonly Color Blood = new Color(0.36f, 0.008f, 0.005f);

        private readonly Phrase label;
        private readonly Phrase[] choices;
        private readonly Texture2D slab;
        private readonly Func<int> read;
        private readonly Action<int> write;

        public LobbySwitch(Phrase label, Phrase[] choices, Texture2D slab, Func<int> read, Action<int> write)
        {
            this.label = label;
            this.choices = choices;
            this.slab = slab;
            this.read = read;
            this.write = write;
        }

        public override void Press(Vector2 point)
        {
            Set(Mathf.FloorToInt((point.x - Place.x) / Place.width * choices.Length));
        }

        public override void Adjust(int step)
        {
            Set(read() + step);
        }

        private void Set(int value)
        {
            value = Mathf.Clamp(value, 0, choices.Length - 1);
            if (value != read()) write(value);
        }

        public override void Draw(float unit, bool selected, bool held, float alpha)
        {
            Rect line = new Rect(Place.x, Place.y - unit * 8f, Place.width, unit * 7f);
            GuiText.Draw(label, line, TextAnchor.MiddleLeft, unit * 4.4f, Fade(Bone, alpha));
            if (selected) DrawTexture(Grow(Place, unit * 1.2f), Texture2D.whiteTexture, Fade(Bone, 0.16f * alpha));

            float width = Place.width / choices.Length;
            for (int i = 0; i < choices.Length; i++)
            {
                bool chosen = i == read();
                Rect rect = Grow(new Rect(Place.x + width * i, Place.y, width, Place.height), -unit * 0.4f);
                DrawTexture(rect, slab, Fade(chosen ? Blood : Stone, alpha));
                GuiText.Draw(choices[i], rect, TextAnchor.MiddleCenter, unit * 4.4f, Fade(Bone, chosen ? alpha : alpha * 0.45f));
            }
        }
    }
}
