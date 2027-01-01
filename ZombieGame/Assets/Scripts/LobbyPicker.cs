using System;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// ロビーの、キャラクターを選ぶもの。左半分を押すと前の1人に、右半分を押すと次の1人に変わる。
    /// 名前の下に、ほかのキャラクターと比べた強さを棒で出し、その下にスキルの名前を書く。
    /// </summary>
    public class LobbyPicker : LobbyItem
    {
        private static readonly Color Blood = new Color(0.5f, 0.012f, 0.008f);

        // いちばん低いキャラクターの棒の長さ。0にすると、少しの違いが、とても大きな違いに見える
        private const float ShortestBar = 0.6f;

        private readonly CharacterRoster roster;
        private readonly Func<int> read;
        private readonly Action<int> write;
        private readonly Texture2D slab;
        private readonly Texture2D left;
        private readonly Texture2D right;
        private readonly Texture2D dot;
        private readonly Stat[] stats;
        private int pressedStep;

        public LobbyPicker(CharacterRoster roster, Texture2D slab, Func<int> read, Action<int> write)
        {
            this.roster = roster;
            this.slab = slab;
            this.read = read;
            this.write = write;
            left = GuiShape.Create(64, (x, y) => Arrow(-x, y), 0.08f);
            right = GuiShape.Create(64, Arrow, 0.08f);
            dot = GuiShape.Create(32, GuiShape.Disc, 0.2f);
            stats = new[]
            {
                new Stat(roster, Words.Health, "", c => c.Health),
                new Stat(roster, Words.AttackPower, "", c => c.Attack),
                new Stat(roster, Words.Speed, "%", c => c.Speed)
            };
        }

        /// <summary>名前の下に、強さの棒とスキルの名前を出す。</summary>
        public bool ShowsStats { get; set; } = true;

        public string NameOf(int index)
        {
            return roster[index].Name;
        }

        public override void Press(Vector2 point)
        {
            pressedStep = point.x < Place.center.x ? -1 : 1;
            Adjust(pressedStep);
        }

        // 端まで行ったら、反対の端に戻る
        public override void Adjust(int step)
        {
            write((read() + step + roster.Count) % roster.Count);
        }

        public override void Draw(float unit, bool selected, bool held, float alpha)
        {
            DrawTexture(Grow(Place, unit * 0.6f), slab, Fade(new Color(0f, 0f, 0f, 0.6f), alpha));
            DrawTexture(Place, slab, Fade(Stone, alpha));
            float inset = Place.height * 0.55f;
            DrawArrow(left, Place.x + inset, held && pressedStep < 0, alpha);
            DrawArrow(right, Place.xMax - inset, held && pressedStep > 0, alpha);

            int index = read();
            Rect name = new Rect(Place.x, Place.y, Place.width, Place.height * 0.8f);
            GuiText.Draw(roster[index].Name, name, TextAnchor.MiddleCenter, unit * 4.2f, Fade(Bone, alpha));
            for (int i = 0; i < roster.Count; i++)
            {
                float side = i - (roster.Count - 1) * 0.5f;
                Vector2 center = new Vector2(Place.center.x + side * unit * 2.6f, Place.y + Place.height * 0.82f);
                GuiShape.Draw(dot, center, unit * 1.4f, Fade(Bone, i == index ? alpha : alpha * 0.25f));
            }

            if (!ShowsStats) return;
            for (int i = 0; i < stats.Length; i++) stats[i].Draw(LineAt(i, unit), unit, roster[index], alpha);
            Rect skill = LineAt(stats.Length, unit);
            GuiText.Draw(Words.Skill, skill, TextAnchor.MiddleLeft, unit * 3.2f, Fade(Bone, alpha));
            skill.xMin += unit * 22f; // 棒の左の端にそろえる
            GuiText.Draw(SkillLook.NameOf(roster[index].Skill), skill, TextAnchor.MiddleLeft, unit * 3.2f, Fade(Bone, alpha));
        }

        // 名前の下の、index行目
        private Rect LineAt(int index, float unit)
        {
            return new Rect(Place.x, Place.yMax + unit * (1.4f + 4.2f * index), Place.width, unit * 4.2f);
        }

        private void DrawArrow(Texture texture, float x, bool pressed, float alpha)
        {
            float size = Place.height * (pressed ? 0.42f : 0.52f);
            GuiShape.Draw(texture, new Vector2(x, Place.center.y), size, Fade(Bone, alpha));
        }

        // 右向きの三角
        private static float Arrow(float x, float y)
        {
            return Mathf.Min(x + 0.6f, (0.8f - x) * 0.55f - Mathf.Abs(y) * 0.85f);
        }

        // 強さの1種類。棒の長さは、いちばん低い人と高い人の間のどこかで決まる
        private class Stat
        {
            private readonly Phrase label;
            private readonly string suffix;
            private readonly Func<ZombieCharacter, int> value;
            private readonly int lowest = int.MaxValue;
            private readonly int highest = int.MinValue;

            public Stat(CharacterRoster roster, Phrase label, string suffix, Func<ZombieCharacter, int> value)
            {
                this.label = label;
                this.suffix = suffix;
                this.value = value;
                for (int i = 0; i < roster.Count; i++)
                {
                    lowest = Mathf.Min(lowest, value(roster[i]));
                    highest = Mathf.Max(highest, value(roster[i]));
                }
            }

            public void Draw(Rect line, float unit, ZombieCharacter character, float alpha)
            {
                int amount = value(character);
                float ratio = Mathf.Lerp(ShortestBar, 1f, Mathf.InverseLerp(lowest, highest, amount));
                Rect bar = new Rect(line.x + unit * 22f, line.y + unit * 1.1f, line.width - unit * 33f, unit * 2f);
                DrawTexture(Grow(bar, unit * 0.3f), Texture2D.whiteTexture, Fade(Stone, alpha));
                bar.width *= ratio;
                DrawTexture(bar, Texture2D.whiteTexture, Fade(Blood, alpha));
                GuiText.Draw(label, line, TextAnchor.MiddleLeft, unit * 3.2f, Fade(Bone, alpha));
                GuiText.Draw(amount + suffix, line, TextAnchor.MiddleRight, unit * 3.2f, Fade(Bone, alpha));
            }
        }
    }
}
