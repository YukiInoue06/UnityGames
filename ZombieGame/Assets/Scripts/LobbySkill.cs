using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>ロビーの、選んでいるキャラクターのスキルの行と、押すと開く詳しい説明。</summary>
    public class LobbySkill : LobbyItem
    {
        private const float TextSize = 3.2f;
        // 棒や名前の左の端。強さの棒にそろえる
        private const float ValueLeft = 22f;

        private readonly Func<Skill> read;
        private readonly Texture2D slab;
        private readonly Action chosen;
        private readonly Texture2D info = GuiShape.Create(64, InfoShape, 0.08f);
        private readonly Texture2D[] icons; // SkillKindの順

        public LobbySkill(Func<Skill> read, Texture2D slab, Action chosen)
        {
            this.read = read;
            this.slab = slab;
            this.chosen = chosen;
            icons = SkillLook.CreateIcons();
        }

        public override void Choose()
        {
            chosen();
        }

        public override void Draw(float unit, bool selected, bool held, float alpha)
        {
            Rect rect = held ? Grow(Place, -unit * 0.4f) : Place;
            DrawTexture(Grow(rect, unit * 0.5f), slab, Fade(selected ? Bone : new Color(0f, 0f, 0f, 0.6f), alpha));
            DrawTexture(rect, slab, Fade(held ? Color.black : Stone, alpha));

            Rect line = new Rect(Place.x + unit * 2f, Place.y, Place.width - unit * 4f, Place.height);
            GuiText.Draw(Words.Skill, line, TextAnchor.MiddleLeft, unit * TextSize, Fade(Bone, alpha));
            line.xMin = Place.x + unit * ValueLeft;
            GuiText.Draw(SkillLook.NameOf(read().Kind), line, TextAnchor.MiddleLeft, unit * TextSize, Fade(Bone, alpha));
            GuiShape.Draw(info, new Vector2(Place.xMax - unit * 4f, Place.center.y), unit * 4.4f, Fade(Bone, alpha * 0.85f));
        }

        /// <summary>詳しい説明を、上からtop%の所から描く。</summary>
        public void DrawDetail(float top, float unit, float alpha)
        {
            Skill skill = read();
            Rect title = LobbyLayout.PlaceAt(top, 8f);
            GuiShape.Draw(icons[(int)skill.Kind], new Vector2(title.x + unit * 4f, title.center.y), unit * 7.5f, Fade(Bone, alpha));
            title.xMin += unit * 10f;
            GuiText.Draw(SkillLook.NameOf(skill.Kind), title, TextAnchor.MiddleLeft, unit * 5f, Fade(LobbyLayout.Heading, alpha));

            string[] lines = SkillLook.DetailOf(skill).Split('\n');
            for (int i = 0; i < lines.Length; i++)
                GuiText.Draw(lines[i], LineAt(top + 9f, i), TextAnchor.MiddleLeft, unit * TextSize, Fade(Bone, alpha));

            DrawValue(0, Words.Damage, SkillLook.DamageOf(skill), top, unit, alpha);
            DrawValue(1, Words.Range, Words.Meters.With(skill.Reach), top, unit, alpha);
            DrawValue(2, Words.Cooldown, Words.Seconds.With(skill.Cooldown), top, unit, alpha);
        }

        private static void DrawValue(int index, Phrase label, string value, float top, float unit, float alpha)
        {
            Rect line = LineAt(top + 27.5f, index);
            GuiText.Draw(label, line, TextAnchor.MiddleLeft, unit * TextSize, Fade(Bone, alpha * 0.7f));
            line.xMin += unit * ValueLeft;
            GuiText.Draw(value, line, TextAnchor.MiddleLeft, unit * TextSize, Fade(Bone, alpha));
        }

        private static Rect LineAt(float top, int index)
        {
            return LobbyLayout.PlaceAt(top + 4.3f * index, 4.3f);
        }

        // 丸の中の「i」。押すと説明が出る印
        private static float InfoShape(float x, float y)
        {
            Vector2 point = new Vector2(x, y);
            float ring = 0.09f - Mathf.Abs(point.magnitude - 0.84f);
            float dot = 0.14f - (point - new Vector2(0f, 0.42f)).magnitude;
            float stem = GuiShape.Line(point, new Vector2(0f, 0.08f), new Vector2(0f, -0.42f), 0.11f);
            return Mathf.Max(ring, Mathf.Max(dot, stem));
        }
    }
}
