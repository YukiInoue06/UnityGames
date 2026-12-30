using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// ロビーの、部屋の文字を入れるもの。上に入れた文字、下に押す文字を並べる。
    /// スマホのキーボードは、ブラウザの中のゲームからは出せないので、使う文字だけを画面に並べておく。
    /// </summary>
    public class LobbyKeypad : LobbyItem
    {
        // 部屋の文字に使われるのは、読みまちがえやすいものを除いた、この20字だけ
        private const string Letters = "6789BCDFGHJKLMNPQRTW";
        // 部屋の文字は、ふつうは6字。それより長いこともある
        private const int UsualLength = 6;
        private const int MaxLength = 12;
        private const int Columns = 7;
        private const int Rows = 3; // 最後の1つは、消すボタン

        private readonly Texture2D erase = GuiShape.Create(64, EraseShape, 0.08f);
        private int pressed = -1;
        private float pressedTime;

        /// <summary>入れた文字。</summary>
        public string Text { get; private set; } = "";

        /// <summary>部屋の文字として、足りているか。</summary>
        public bool IsComplete => Text.Length >= UsualLength;

        public void Clear()
        {
            Text = "";
        }

        public override void Press(Vector2 point)
        {
            Rect keys = Keys;
            if (!keys.Contains(point)) return;
            int column = Mathf.Min((int)((point.x - keys.x) / keys.width * Columns), Columns - 1);
            int row = Mathf.Min((int)((point.y - keys.y) / keys.height * Rows), Rows - 1);
            Push(row * Columns + column);
        }

        /// <summary>キーボードで押された文字を入れる。何か入れるか消したらtrue。</summary>
        public bool Type()
        {
            if (GameInput.Erase) Push(Letters.Length);
            else
            {
                int index = GameInput.TypedLetter(Letters);
                if (index < 0) return false;
                Push(index);
            }

            return true;
        }

        private void Push(int index)
        {
            pressed = index;
            pressedTime = Time.time;
            if (index < Letters.Length)
            {
                if (Text.Length < MaxLength) Text += Letters[index];
            }
            else if (Text.Length > 0) Text = Text.Substring(0, Text.Length - 1);
        }

        private Rect Keys => new Rect(Place.x, Place.y + Place.height * 0.28f, Place.width, Place.height * 0.72f);

        public override void Draw(float unit, bool selected, bool held, float alpha)
        {
            DrawText(unit, alpha);

            Rect keys = Keys;
            float width = keys.width / Columns;
            float height = keys.height / Rows;
            for (int i = 0; i <= Letters.Length; i++)
            {
                Rect key = Grow(new Rect(keys.x + width * (i % Columns), keys.y + height * (i / Columns), width, height),
                    -unit * 0.4f);
                bool down = i == pressed && Time.time - pressedTime < 0.15f;
                DrawTexture(key, Texture2D.whiteTexture, Fade(down ? Color.Lerp(Stone, Bone, 0.4f) : Stone, alpha));
                if (i < Letters.Length)
                    GuiText.Draw(Letters[i].ToString(), key, TextAnchor.MiddleCenter, unit * 5.6f, Fade(Bone, alpha));
                else GuiShape.Draw(erase, key.center, unit * 5.6f, Fade(Bone, alpha));
            }
        }

        // まだ入れていない所には、下線だけを引いておく
        private void DrawText(float unit, float alpha)
        {
            int count = Mathf.Max(UsualLength, Text.Length);
            float width = Place.width / count;
            float height = Place.height * 0.24f;
            for (int i = 0; i < count; i++)
            {
                Rect slot = new Rect(Place.x + width * i, Place.y, width, height);
                Rect line = new Rect(slot.x + width * 0.12f, slot.yMax - unit * 0.7f, width * 0.76f, unit * 0.7f);
                DrawTexture(line, Texture2D.whiteTexture, Fade(Bone, i == Text.Length ? alpha : alpha * 0.35f));
                if (i < Text.Length)
                    GuiText.Draw(Text[i].ToString(), slot, TextAnchor.MiddleCenter, Mathf.Min(unit * 8f, width), Fade(Bone, alpha));
            }
        }

        // 左を向いた札に、×を抜いた形
        private static float EraseShape(float x, float y)
        {
            float tag = Mathf.Min(0.9f - x, Mathf.Min(0.55f - Mathf.Abs(y), (x + 0.95f - Mathf.Abs(y) * 0.8f) * 0.8f));
            Vector2 point = new Vector2(x - 0.18f, y);
            float cross = Mathf.Max(
                GuiShape.Line(point, new Vector2(-0.24f, -0.24f), new Vector2(0.24f, 0.24f), 0.1f),
                GuiShape.Line(point, new Vector2(-0.24f, 0.24f), new Vector2(0.24f, -0.24f), 0.1f));
            return Mathf.Min(tag, -cross);
        }
    }
}
